extern alias web;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Caixas;
using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Notas;
using LavaRapidoMRP.Application.Seguranca;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Tests.Dados;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Http;

namespace LavaRapidoMRP.Tests.Integracao;

/// <summary>
/// Abre todas as telas do Web, com a API e o banco reais. Erro de Razor só aparece quando a página é montada: a compilação não acusa.
/// Tela nova sem parâmetro entra sozinha; com parâmetro, precisa de um endereço de exemplo, ou o teste falha.
/// </summary>
[Collection("api")]
public sealed partial class TelasTests
{
    private static readonly HttpMethod Post = HttpMethod.Post, Put = HttpMethod.Put;
    private static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Sao_Paulo"));
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Todas_as_telas_abrem_com_a_casa_em_movimento()
    {
        await using var casa = await Casa.AbrirAsync(demo: true);
        var api = casa.Api;
        var http = api.Admin;

        if (await http.ObterAsync<CaixaDto?>("caixa/atual") is null) await http.EnviarAsync<long>(Post, "caixa/abrir", new AbrirCaixa(100));
        async Task<string> Id(string tabela, string filtro = "true", string coluna = "id") => (await api.SqlAsync<long>($"select {coluna} from {tabela} where {filtro} order by 1 limit 1")).ToString(CultureInfo.InvariantCulture);
        async Task<long> Numero(string tabela, string filtro) => long.Parse(await Id(tabela, filtro), CultureInfo.InvariantCulture);
        var produto = await Numero("produto", "codigo_referencia = 'M003'");
        var lavagem = await Numero("produto", "codigo_referencia = 'S001'");
        var dinheiro = await Numero("meio_pagamento", "tipo = 'DINHEIRO'");
        var categoria = await Numero("categoria_veiculo", "descricao = 'Moto'");

        // Garagem: um carro em cada etapa, um pago em parte, um cancelado e uma venda de balcão.
        var etapas = new Dictionary<EtapaServico, long>();
        async Task<long> Entrada(int n, params ItemPedido[] itens) => await http.EnviarAsync<long>(Post, "check-ins", new FazerCheckIn(new(OrigemCheckIn.CAMERA, $"TEL0A{n:00}", 91.5m, 1000, "Risco na porta"),
            new(NovoCliente: new($"Cliente das Telas {n}", $"119000010{n:00}"), NovoVeiculo: new() { Placa = $"TEL0A{n:00}", Modelo = "Teste", CategoriaId = categoria }), null, itens));
        var box = (await http.ObterAsync<GaragemDto>("garagem")).Boxes[0].Id;
        foreach (var etapa in new[] { EtapaServico.ENTREGUE, EtapaServico.PRONTO, EtapaServico.LAVANDO, EtapaServico.FILA })
        {
            var id = etapas[etapa] = await Entrada((int)etapa, new ItemPedido(lavagem, 1, "Capricha nas rodas"), new ItemPedido(produto, 2));
            if (etapa == EtapaServico.FILA) continue;
            var ocupado = (await http.ObterAsync<GaragemDto>("garagem")).Atendimentos.FirstOrDefault(a => a.BoxId == box && a.Etapa == EtapaServico.LAVANDO);
            if (ocupado is not null) await http.EnviarAsync<Nada>(Post, $"vendas/{ocupado.VendaId}/concluir");
            await http.EnviarAsync<Nada>(Post, $"vendas/{id}/iniciar", new IniciarServico(id, box));
            if (etapa == EtapaServico.LAVANDO) continue;
            await http.EnviarAsync<Nada>(Post, $"vendas/{id}/concluir");
            if (etapa == EtapaServico.ENTREGUE) await http.EnviarAsync<Nada>(Post, $"vendas/{id}/entregar");
        }
        await http.EnviarAsync<PagamentoRealizado>(Post, $"vendas/{etapas[EtapaServico.PRONTO]}/pagamentos", new RegistrarPagamento(etapas[EtapaServico.PRONTO], dinheiro, 1));
        var vazia = await Entrada(50);
        var cancelada = await Entrada(51, new ItemPedido(lavagem));
        await http.EnviarAsync<Nada>(Post, $"vendas/{cancelada}/cancelar", new CancelarVenda(cancelada, "Desistiu"));
        var balcao = await http.EnviarAsync<long>(Post, "vendas", new AbrirVendaBalcao(new(await Numero("pessoa", "exists (select 1 from cliente c where c.pessoa_id = pessoa.id)")), [new ItemPedido(produto)]));
        long[] vendas = [.. etapas.Values, vazia, cancelada, balcao, await Numero("venda", "status = 'FECHADA' and veiculo_id is not null")];

        // Agenda e corridas: um agendamento em cada situação e uma corrida em cada estado.
        var regras = await http.ObterAsync<ParametrosDto>("parametros");
        Assert.NotNull(regras.Latitude);
        var dia = Hoje.AddDays(30);
        while (dia.DayOfWeek is DayOfWeek.Sunday or DayOfWeek.Saturday) dia = dia.AddDays(1);
        var agendamentos = new List<long>();
        for (var n = 0; n < 5; n++)
        {
            var cliente = await http.EnviarAsync<long>(Post, "clientes", new SalvarParceiro(Papel.CLIENTE, null, new PessoaDados { Nome = $"Agenda {n}", Celular = $"119000020{n:00}", Endereco = "Rua de Teste", Numero = "1" }, null));
            var moto = await http.EnviarAsync<long>(Post, "veiculos", new Application.Veiculos.SalvarVeiculo(null, new() { Placa = $"AGE0A{n:00}", Modelo = "Teste", CategoriaId = categoria }, cliente));
            agendamentos.Add(await http.EnviarAsync<long>(Post, "agenda/agendamentos", new CriarAgendamento(new(cliente, moto), dia.ToDateTime(new(8, 0)), [new ItemPedido(lavagem)], n == 4 ? null : new LevaTrazPedido(ModoLevaTraz.BUSCAR_E_ENTREGAR, 3), "Teste", true)));
        }
        await http.EnviarAsync<Nada>(Post, $"agenda/agendamentos/{agendamentos[0]}/confirmar");
        await http.EnviarAsync<Nada>(Post, $"agenda/agendamentos/{agendamentos[1]}/cancelar", new CancelarAgendamento(agendamentos[1], "Viajou"));
        var motorista = await http.EnviarAsync<long>(Post, "entregadores", new SalvarParceiro(Papel.ENTREGADOR, null, new PessoaDados { Nome = "Motorista das Telas", Celular = "11900003000" }, null, 10));
        foreach (var (n, fim) in new[] { (0, "rota"), (2, "falhou"), (3, "concluida") })
        {
            var corrida = await Numero("corrida", $"agendamento_id = {agendamentos[n]} and tipo = 'BUSCA'");
            await http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{corrida}/sair", new SairCorrida(corrida, motorista));
            if (fim == "falhou") await http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{corrida}/falhar", new FalharCorrida(corrida, "Portão fechado"));
            if (fim == "concluida") await http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{corrida}/concluir");
        }

        // Notas: uma em conferência e uma lançada.
        using var importada = await http.EnviarXmlAsync(NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("A1", "Aromatizante", "UN", 10, 3)).Xml);
        var conferencia = await importada.Content.ReadFromJsonAsync<Guid>(Ct);
        using var outra = await http.EnviarXmlAsync(NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("C1", "Água", "UN", 10, 3)).Xml);
        var nota = await LancarNotaAsync(http, await outra.Content.ReadFromJsonAsync<Guid>(Ct), produto, dinheiro);

        var ficha = await Id("ficha_tecnica", "ativo", "produto_id");
        var veiculo = await Id("veiculo");
        var exemplos = new Dictionary<string, string[]>
        {
            ["/Index"] = ["/", "/?periodo=SETE_DIAS", "/?periodo=QUATRO_SEMANAS"],
            ["/Bsc/Index"] = ["/Bsc", $"/Bsc?mes={DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-1):yyyy-MM-dd}"],
            ["/Apoio"] = ["/Apoio?handler=Cidades&uf=SP", $"/Apoio?handler=Catalogo&categoria={categoria}", "/Apoio?handler=Clientes&busca=Agenda", "/Apoio?handler=Cep&cep=19010000"],
            ["/Caixa/Index"] = ["/Caixa", $"/Caixa/{await Id("caixa", "status <> 'ABERTO'")}"],
            ["/Garagem/Entrada"] = ["/Garagem/Entrada", "/Garagem/Entrada?placa=NOV1A23", "/Garagem/Entrada?placa=NOV1A23&lida=NOV1A23&confianca=70", "/Garagem/Entrada?placa=TEL0A50", "/Garagem/Entrada?semPlaca=true",
                $"/Garagem/Entrada?agendamento={agendamentos[4]}", $"/Garagem/Entrada?placa={await api.SqlAsync<string>("select placa from veiculo v where placa is not null and not exists (select 1 from venda x where x.veiculo_id = v.id and x.status = 'ABERTA') order by id limit 1")}"],
            ["/Garagem/Atendimento"] = [.. vendas.Select(v => $"/Garagem/Atendimento/{v}"), $"/Garagem/Atendimento/{balcao}?handler=Pix&valor=1.00", $"/Garagem/Atendimento/{balcao}?handler=Pix&valor=99999"],
            ["/Garagem/Recibo"] = [.. vendas.Select(v => $"/Garagem/Recibo/{v}")],
            ["/Agenda/Index"] = ["/Agenda", $"/Agenda?dia={dia:yyyy-MM-dd}"],
            ["/Agenda/Novo"] = ["/Agenda/Novo", $"/Agenda/Novo?dia={dia:yyyy-MM-dd}"],
            ["/Agenda/Ver"] = [.. agendamentos.Select(a => $"/Agenda/Ver/{a}")],
            ["/Veiculos/Ver"] = [$"/Veiculos/{veiculo}"],
            ["/Veiculos/Editar"] = ["/Veiculos/Editar", $"/Veiculos/Editar/{veiculo}", $"/Veiculos/Editar?cliente={await Id("cliente", coluna: "pessoa_id")}"],
            ["/Pessoas/Lista"] = ["/Pessoas/clientes", "/Pessoas/fornecedores", "/Pessoas/entregadores", "/Pessoas/clientes?busca=naoexiste"],
            ["/Pessoas/Editar"] = ["/Pessoas/clientes/Editar", "/Pessoas/fornecedores/Editar", "/Pessoas/entregadores/Editar",
                $"/Pessoas/clientes/Editar/{await Id("cliente", coluna: "pessoa_id")}", $"/Pessoas/fornecedores/Editar/{await Id("fornecedor", coluna: "pessoa_id")}", $"/Pessoas/entregadores/Editar/{motorista}"],
            ["/Produtos/Editar"] = ["/Produtos/Editar", "/Produtos/Editar?tipo=COMBO", "/Produtos/Editar?tipo=SERVICO", $"/Produtos/Editar/{produto}", $"/Produtos/Editar/{lavagem}"],
            ["/Servicos/Ficha"] = [$"/Servicos/Ficha/{ficha}", $"/Servicos/Ficha/{await Id("produto", "tipo = 'PRE_PREPARO'")}", $"/Servicos/Ficha/{lavagem}", $"/Servicos/Ficha/{await Id("produto", "tipo = 'FICHA'")}"],
            ["/Servicos/Combo"] = [$"/Servicos/Combo/{await Id("produto", "tipo = 'COMBO'")}"],
            ["/Notas/Importar"] = [$"/Notas/Importar/{conferencia}"],
            ["/Notas/Ver"] = [$"/Notas/Ver/{nota}"],
            ["/Financeiro/Titulos"] = ["/Financeiro/Pagar", "/Financeiro/Receber", "/Financeiro/Pagar?busca=naoexiste"]
        };

        var telas = casa.Telas();
        var semExemplo = telas.Where(t => t.Rota.Contains('{') && !exemplos.ContainsKey(t.Nome)).Select(t => $"{t.Nome} ({t.Rota})");
        Assert.True(!semExemplo.Any(), $"Inclua em 'exemplos' um endereço para: {string.Join(", ", semExemplo)}");
        Assert.Empty(exemplos.Keys.Except(telas.Select(t => t.Nome)));

        using var admin = await casa.EntrarAsync("admin", ApiFixture.SenhaAdmin);
        await AbrirAsync(admin, telas.Where(t => DaEquipe(t)).SelectMany(t => exemplos.GetValueOrDefault(t.Nome) ?? [$"/{t.Rota}"]));

        // O menu e alguns botões mudam com o nível de acesso.
        await http.EnviarAsync<long>(Post, "usuarios", new SalvarUsuario(null, "atende.telas", "senha-do-atende", NivelAcesso.ATENDENTE));
        using var atendente = await casa.EntrarAsync("atende.telas", "senha-do-atende");
        await AbrirAsync(atendente, ["/Garagem", "/Garagem/Balcao", "/Garagem/Historico", "/Corridas", "/Caixa", "/Veiculos", "/Pessoas/clientes", "/Celular", .. new[] { "/Garagem/Entrada", "/Garagem/Atendimento", "/Garagem/Recibo", "/Agenda/Index", "/Agenda/Novo", "/Agenda/Ver", "/Veiculos/Ver", "/Veiculos/Editar" }.SelectMany(t => exemplos[t])]);

        using var visitante = casa.Visitante();
        await AbrirAsync(visitante, ["/Entrar", "/Privacidade", "/Erro"]);
        using var semEntrar = await visitante.GetAsync("/Garagem", Ct);
        Assert.Equal(HttpStatusCode.Redirect, semEntrar.StatusCode);
    }

    [Fact]
    public async Task Todas_as_telas_abrem_em_uma_casa_nova()
    {
        await using var casa = await Casa.AbrirAsync(demo: false);
        using var admin = await casa.EntrarAsync("admin", ApiFixture.SenhaAdmin);
        await AbrirAsync(admin, [.. casa.Telas().Where(t => !t.Rota.Contains('{') && DaEquipe(t)).Select(t => $"/{t.Rota}"),
            "/Caixa", "/Produtos/Editar", "/Veiculos/Editar", "/Garagem/Entrada?placa=NOV1A23", "/Financeiro/Pagar", "/Financeiro/Receber", "/Pessoas/clientes", "/Pessoas/fornecedores", "/Pessoas/entregadores", "/Pessoas/clientes/Editar"]);
    }

    // ------------------------------------------------------------ apoio
    /// <summary>Percorre todos os endereços antes de falhar, para mostrar de uma vez tudo o que quebrou.</summary>
    private static async Task AbrirAsync(HttpClient http, IEnumerable<string> enderecos)
    {
        var falhas = new List<string>();
        foreach (var endereco in enderecos.Distinct())
        {
            using var r = await http.GetAsync(endereco, Ct);
            if (r.StatusCode != HttpStatusCode.OK) falhas.Add($"{endereco}: {(int)r.StatusCode} {r.Headers.Location}");
        }
        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }

    private static async Task<long> LancarNotaAsync(HttpClient http, Guid importacao, long produto, long meio)
    {
        var previa = await http.ObterAsync<PreviaImportacao>($"notas/importacoes/{importacao}");
        return await http.EnviarAsync<long>(Post, $"notas/importacoes/{importacao}/confirmar",
            new ConfirmarImportacao(importacao, Hoje, meio, previa.Nota.Duplicatas, null, [new VinculoItem(1, produto, null, 1, 10)]));
    }

    /// <summary>Quem já entrou não vê a tela de login: ela é aberta à parte.</summary>
    private static bool DaEquipe(Tela t) => t.Nome is not "/Entrar";

    private sealed record Tela(string Nome, string Rota);

    /// <summary>API e Web ligados em memória, sobre um banco só deste teste.</summary>
    private sealed partial class Casa(ApiFixture api, WebApplicationFactory<web::Program> site) : IAsyncDisposable
    {
        public ApiFixture Api => api;

        public static async Task<Casa> AbrirAsync(bool demo)
        {
            var api = new ApiFixture { Demo = demo };
            await api.InitializeAsync();
            return new(api, new WebApplicationFactory<web::Program>().WithWebHostBuilder(b => b
                .UseEnvironment("Production")
                .UseSetting("Serilog:MinimumLevel:Default", "Error")
                .ConfigureTestServices(s =>
                {
                    s.AddDataProtection().UseEphemeralDataProtectionProvider();
                    s.ConfigureAll<HttpClientFactoryOptions>(o => o.HttpMessageHandlerBuilderActions.Add(h => h.PrimaryHandler = api.Canal()));
                })));
        }

        public List<Tela> Telas() => [.. site.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<PageActionDescriptor>() is not null)
            .Select(e => new Tela(e.Metadata.GetMetadata<PageActionDescriptor>()!.ViewEnginePath, e.RoutePattern.RawText!.TrimStart('/'))).DistinctBy(t => t.Nome)];

        public HttpClient Visitante() => site.CreateClient(new() { AllowAutoRedirect = false });

        public async Task<HttpClient> EntrarAsync(string login, string senha)
        {
            var http = Visitante();
            var pagina = await http.GetStringAsync("/Entrar", Ct);
            using var corpo = new FormUrlEncodedContent(new Dictionary<string, string> { ["Login"] = login, ["Senha"] = senha, ["__RequestVerificationToken"] = Antifalsificacao().Match(pagina).Groups[1].Value });
            using var r = await http.PostAsync("/Entrar", corpo, Ct);
            Assert.True(r.StatusCode == HttpStatusCode.Redirect, $"{login} não entrou: {(int)r.StatusCode}");
            return http;
        }

        public async ValueTask DisposeAsync()
        {
            await site.DisposeAsync();
            await api.DisposeAsync();
        }

        [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)")] private static partial Regex Antifalsificacao();
    }
}
