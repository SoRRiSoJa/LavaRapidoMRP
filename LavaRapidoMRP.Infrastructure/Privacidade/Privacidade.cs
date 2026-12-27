using System.ComponentModel.DataAnnotations;
using LavaRapidoMRP.Application.Privacidade;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LavaRapidoMRP.Infrastructure.Privacidade;

public sealed class PrivacidadeOpcoes
{
    public const string Secao = "Privacidade";
    /// <summary>Depois deste prazo, a corrida encerrada perde o endereço do cliente.</summary>
    [Range(1, 1825)] public int DiasDeEndereco { get; set; } = 180;
}

/// <summary>Remove de hora em hora o endereço das corridas com prazo vencido.</summary>
public sealed class LimpezaPrivacidade(IServiceScopeFactory escopos, ILogger<LimpezaPrivacidade> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var relogio = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                var privacidade = escopo.ServiceProvider.GetRequiredService<IPrivacidadeRepository>();
                var corridas = await privacidade.AnonimizarCorridasAntigasAsync(ct);
                if (corridas == 0) continue;
                await privacidade.RegistrarAsync(OperacaoPrivacidade.PRAZO_VENCIDO, null, corridas, ct);
                log.LogInformation("{Corridas} corridas antigas anonimizadas", corridas);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogError(e, "Falha na limpeza de dados pessoais");
            }
        } while (await relogio.WaitForNextTickAsync(ct));
    }
}
