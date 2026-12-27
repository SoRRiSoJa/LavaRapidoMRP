using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using LavaRapidoMRP.Application.LevaETraz;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Refit;

namespace LavaRapidoMRP.Infrastructure.Enderecos;

public sealed class CepOpcoes
{
    public const string Secao = "Cep";
    [Required] public string Url { get; set; } = "https://cep.awesomeapi.com.br";
}

/// <summary>AwesomeAPI: CEP com a coordenada da rua. Só o CEP é enviado, sem dado do cliente.</summary>
public interface ICepApi
{
    [Get("/json/{cep}")] Task<IApiResponse<CepResposta>> ObterAsync(string cep, CancellationToken ct);
}

public sealed record CepResposta(
    [property: JsonPropertyName("cep")] string? Cep, [property: JsonPropertyName("address")] string? Endereco, [property: JsonPropertyName("district")] string? Bairro,
    [property: JsonPropertyName("city")] string? Cidade, [property: JsonPropertyName("state")] string? Uf, [property: JsonPropertyName("lat")] string? Latitude,
    [property: JsonPropertyName("lng")] string? Longitude);

public sealed class ConsultaCep(ICepApi api, ILogger<ConsultaCep> log) : IConsultaCep
{
    public async Task<EnderecoCep?> BuscarAsync(string cep, CancellationToken ct)
    {
        try
        {
            using var r = await api.ObterAsync(cep, ct);
            if (r is { IsSuccessStatusCode: true, Content: { } c })
            {
                var (latitude, longitude) = (Numero(c.Latitude), Numero(c.Longitude));
                if (latitude is null || longitude is null) (latitude, longitude) = (null, null);
                return new EnderecoCep(cep, c.Endereco, c.Bairro, c.Cidade, c.Uf, latitude, longitude);
            }
            if (r.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.BadRequest)) log.LogWarning(r.Error, "Consulta de CEP respondeu {Status}", r.StatusCode);
        }
        // O cadastro não pode parar porque um serviço de terceiros caiu.
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Consulta de CEP indisponível: {Motivo}", e.Message);
        }
        return null;
    }

    private static decimal? Numero(string? texto) => decimal.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v != 0 ? Math.Round(v, 6) : null;
}

public static class EnderecosExtensoes
{
    public const string ClienteCep = "cep";

    public static IServiceCollection AddConsultaCep(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddOptions<CepOpcoes>().Bind(configuracao.GetSection(CepOpcoes.Secao)).ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped<IConsultaCep, ConsultaCep>();
        services.AddRefitGeneratedClient<ICepApi>(new RefitSettings(new SystemTextJsonContentSerializer(new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() })), ClienteCep)
            .ConfigureHttpClient((sp, c) => { c.BaseAddress = new Uri(sp.GetRequiredService<IOptions<CepOpcoes>>().Value.Url); c.Timeout = TimeSpan.FromSeconds(10); })
            .AddStandardResilienceHandler().Configure(o =>
            {
                o.Retry.MaxRetryAttempts = 1;
                o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
                o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(8);
            });
        return services;
    }
}
