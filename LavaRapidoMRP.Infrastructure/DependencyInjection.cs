using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Caixas;
using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.Financeiro;
using LavaRapidoMRP.Application.Notas;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Application.Seguranca;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Privacidade;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Infrastructure.Enderecos;
using LavaRapidoMRP.Infrastructure.Mensageria;
using LavaRapidoMRP.Infrastructure.Notas;
using LavaRapidoMRP.Infrastructure.Placas;
using LavaRapidoMRP.Infrastructure.Privacidade;
using LavaRapidoMRP.Infrastructure.Repositorios;
using LavaRapidoMRP.Infrastructure.Seguranca;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace LavaRapidoMRP.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuracao)
    {
        ConfiguracaoDapper.Iniciar();
        services.AddOptions<JwtOpcoes>().Bind(configuracao.GetSection(JwtOpcoes.Secao)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<EstabelecimentoOpcoes>().Bind(configuracao.GetSection(EstabelecimentoOpcoes.Secao)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<SeedOpcoes>().Bind(configuracao.GetSection(SeedOpcoes.Secao));

        services.AddOptions<PrivacidadeOpcoes>().Bind(configuracao.GetSection(PrivacidadeOpcoes.Secao)).ValidateDataAnnotations().ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(sp =>
        {
            var conexao = new NpgsqlConnectionStringBuilder(sp.GetRequiredService<IConfiguration>().GetConnectionString("LavaRapidoMRP")
                ?? throw new InvalidOperationException("Defina ConnectionStrings__LavaRapidoMRP."))
            {
                Timezone = sp.GetRequiredService<IOptions<EstabelecimentoOpcoes>>().Value.FusoHorario
            };
            return new NpgsqlDataSourceBuilder(conexao.ConnectionString).UseLoggerFactory(sp.GetRequiredService<ILoggerFactory>()).Build();
        });

        services.AddScoped<SessaoDb>();
        services.AddScoped<IUnidadeDeTrabalho>(sp => sp.GetRequiredService<SessaoDb>());
        services.AddScoped<IOutbox, Outbox>();
        services.AddScoped<IIdempotencia, Idempotencia>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IPessoaRepository, PessoaRepository>();
        services.AddScoped<ICadastroRepository, CadastroRepository>();
        services.AddScoped<IBscRepository, BscRepository>();
        services.AddScoped<IProdutoRepository, ProdutoRepository>();
        services.AddScoped<IFichaRepository, FichaRepository>();
        services.AddScoped<INotaRepository, NotaRepository>();
        services.AddScoped<ITituloRepository, TituloRepository>();
        services.AddScoped<IVeiculoRepository, VeiculoRepository>();
        services.AddScoped<ICheckInRepository, CheckInRepository>();
        services.AddScoped<IAgendaRepository, AgendaRepository>();
        services.AddScoped<ICorridaRepository, CorridaRepository>();
        services.AddScoped<IIndicadoresLevaTrazRepository, IndicadoresLevaTrazRepository>();
        services.AddScoped<IPrivacidadeRepository, PrivacidadeRepository>();
        services.AddScoped<ICaixaRepository, CaixaRepository>();
        services.AddScoped<IVendaRepository, VendaRepository>();
        services.AddScoped<IRelatorioRepository, RelatorioRepository>();
        services.AddScoped<IPainelRepository, PainelRepository>();

        services.AddSingleton<IRelogio, Relogio>();
        services.AddSingleton<ISenhaServico, SenhaServico>();
        services.AddSingleton<ITokenServico, TokenServico>();
        services.AddSingleton<INfeLeitor, NfeLeitor>();
        services.AddSingleton<ILeitorPlaca, LeitorPlaca>();
        services.AddConsultaCep(configuracao);
        services.AddTransient<Migrador>();
        services.AddHostedService<ProcessadorOutbox>();
        services.AddHostedService<LimpezaPrivacidade>();
        return services;
    }
}
