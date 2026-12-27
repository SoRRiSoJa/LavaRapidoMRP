using System.Globalization;
using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.Estoque;
using LavaRapidoMRP.Application.Notas;
using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Vendas;
using Microsoft.Extensions.DependencyInjection;

namespace LavaRapidoMRP.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR");
        services.AddMediatR(c =>
        {
            c.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            c.AddOpenBehavior(typeof(ValidacaoBehavior<,>));
            c.AddOpenBehavior(typeof(TransacaoBehavior<,>));
        });
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<EstoqueServico>();
        services.AddScoped<CustoServico>();
        services.AddScoped<RecebimentoServico>();
        services.AddScoped<PrecificacaoServico>();
        services.AddScoped<AtendimentoServico>();
        services.AddScoped<AgendaServico>();
        services.AddScoped<LevaTrazServico>();
        return services;
    }
}
