using System.Net;
using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.LevaETraz;

namespace LavaRapidoMRP.Tests.Integracao;

[Collection("api")]
public sealed class AgendaTests(ApiFixture api)
{
    private static readonly HttpMethod Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    private HttpClient Http => api.Admin;
    private static int _semana = 4;

    /// <summary>Uma terça-feira só deste teste, longe dos agendamentos da demonstração.</summary>
    private static DateOnly TercaLivre()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        return hoje.AddDays((9 - (int)hoje.DayOfWeek) % 7 + 7 * Interlocked.Increment(ref _semana));
    }

    private Task<long> IdAsync(string codigo) => api.SqlAsync<long>($"select id from produto where codigo_referencia = '{codigo}'");
    private Task<long> SedaAsync() => api.SqlAsync<long>("select id from categoria_veiculo where descricao = 'Carro sedã'");
    private static string Placa() => $"TST{Random.Shared.Next(10)}{(char)('A' + Random.Shared.Next(10))}{Random.Shared.Next(100):00}";

    /// <summary>Cliente a cerca de 1,6 km da loja, com um carro.</summary>
    private async Task<Atendido> ClienteAsync()
    {
        var loja = await Http.ObterAsync<ParametrosDto>("parametros");
        var id = await Http.EnviarAsync<long>(Post, "clientes", new SalvarParceiro(Papel.CLIENTE, null, new PessoaDados
        {
            Nome = "Cliente da Agenda", Celular = $"119{Random.Shared.NextInt64(10_000_000, 99_999_999)}", Endereco = "Rua da Agenda", Numero = "10", Latitude = loja.Latitude + 0.0144m, Longitude = loja.Longitude
        }, null));
        return new(id, await Http.EnviarAsync<long>(Post, "veiculos", new SalvarVeiculo(null, new() { Placa = Placa(), Modelo = "Virtus", CategoriaId = await SedaAsync() }, id)));
    }

    private async Task<HorariosLivres> HorariosAsync(DateOnly dia, string servico, long? cliente = null, LevaTrazPedido? leva = null) =>
        await Http.EnviarAsync<HorariosLivres>(Post, "agenda/horarios", new BuscarHorarios(dia, await SedaAsync(), [new(await IdAsync(servico))], cliente, leva));

    private async Task<AgendamentoDto> AgendarAsync(Atendido quem, DateTime inicio, string servico, LevaTrazPedido? leva = null) =>
        await Http.ObterAsync<AgendamentoDto>($"agenda/agendamentos/{await Http.EnviarAsync<long>(Post, "agenda/agendamentos", new CriarAgendamento(quem, inicio, [new(await IdAsync(servico))], leva))}");

    [Fact]
    public async Task Horario_marcado_sai_da_lista_e_a_chegada_vira_atendimento_com_o_preco_combinado()
    {
        var (dia, quem) = (TercaLivre(), await ClienteAsync());
        var livres = await HorariosAsync(dia, "S003");
        var ag = await AgendarAsync(quem, livres.Horarios[0], "S003");
        Assert.Equal(livres.TotalServicos, ag.Resumo.Total);
        Assert.DoesNotContain(livres.Horarios[0], (await HorariosAsync(dia, "S003")).Horarios);
        var repetido = new CriarAgendamento(await ClienteAsync(), livres.Horarios[0], [new(await IdAsync("S001"))]);
        Assert.Equal(HttpStatusCode.Conflict, (await Http.ChamarAsync(Post, "agenda/agendamentos", repetido)).StatusCode);
        await Http.EnviarAsync<long>(Post, "agenda/agendamentos", repetido with { Encaixe = true });

        // O preço da tabela muda entre marcar e chegar; vale o combinado.
        var servico = await IdAsync("S003");
        await api.SqlAsync<int>($"update produto set preco_venda = preco_venda + 50 where id = {servico} returning 1");
        try
        {
            var venda = await Http.EnviarAsync<long>(Post, "check-ins", new FazerCheckIn(new(OrigemCheckIn.BUSCA), null, ag.Resumo.Id));
            Assert.Equal(ag.Resumo.Total, (await Http.ObterAsync<VendaDto>($"vendas/{venda}")).Total);
            Assert.Equal((StatusAgendamento.CHEGOU, venda), ((await Http.ObterAsync<AgendamentoDto>($"agenda/agendamentos/{ag.Resumo.Id}")).Resumo.Status, (await Http.ObterAsync<AgendamentoDto>($"agenda/agendamentos/{ag.Resumo.Id}")).Resumo.VendaId));
            await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/cancelar", new CancelarVenda(venda, "Teste"));
        }
        finally { await api.SqlAsync<int>($"update produto set preco_venda = preco_venda - 50 where id = {servico} returning 1"); }
    }

    [Fact]
    public async Task Dois_pedidos_ao_mesmo_tempo_ocupam_o_horario_uma_vez()
    {
        var inicio = (await HorariosAsync(TercaLivre(), "S001")).Horarios[3];
        var pedidos = new List<CriarAgendamento>();
        for (var i = 0; i < 4; i++) pedidos.Add(new(await ClienteAsync(), inicio, [new(await IdAsync("S001"))]));
        var respostas = await Task.WhenAll(pedidos.Select(p => Http.ChamarAsync(Post, "agenda/agendamentos", p)));
        Assert.Single(respostas, r => r.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Dia_bloqueado_nao_tem_horario()
    {
        var dia = TercaLivre();
        await Http.EnviarAsync<Nada>(Put, $"agenda/bloqueios/{dia:yyyy-MM-dd}", new BloquearDia(dia, "Feriado"));
        Assert.Empty((await HorariosAsync(dia, "S001")).Horarios);
        await Http.EnviarAsync<Nada>(Delete, $"agenda/bloqueios/{dia:yyyy-MM-dd}");
        Assert.NotEmpty((await HorariosAsync(dia, "S001")).Horarios);
    }

    [Fact]
    public async Task Leva_e_traz_calcula_busca_o_carro_e_devolve()
    {
        var (dia, quem) = (TercaLivre(), await ClienteAsync());
        var leva = new LevaTrazPedido(ModoLevaTraz.BUSCAR_E_ENTREGAR);
        var livres = await HorariosAsync(dia, "S001", quem.ClienteId, leva);
        var orcamento = livres.LevaTraz!;
        Assert.Equal((2, orcamento.DistanciaKm * 4), (orcamento.Corridas, orcamento.KmRodados));
        Assert.True(orcamento.Taxa >= (await Http.ObterAsync<RegrasLevaTraz>("leva-e-traz/regras")).Minimo);
        var ag = await AgendarAsync(quem, livres.Horarios[1], "S001", leva);
        Assert.Equal(livres.TotalServicos + orcamento.Taxa, ag.Resumo.Total);

        async Task<CorridaResumo> CorridaAsync(TipoCorrida tipo) => (await Http.ObterAsync<PainelCorridas>("leva-e-traz/corridas")).EmAndamento.Single(c => c.Cliente == "Cliente da Agenda" && c.Tipo == tipo && c.Placa == ag.Resumo.Placa);
        var motorista = await Http.EnviarAsync<long>(Post, "entregadores", new SalvarParceiro(Papel.ENTREGADOR, null, new PessoaDados { Nome = "Motorista de Teste", Celular = $"119{Random.Shared.NextInt64(10_000_000, 99_999_999)}" }, null, 9));
        var busca = await CorridaAsync(TipoCorrida.BUSCA);
        await Http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{busca.Id}/sair", new SairCorrida(busca.Id, motorista));
        await Http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{busca.Id}/falhar", new FalharCorrida(busca.Id, "Ninguém em casa"));
        await Http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{busca.Id}/repetir");
        await Http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{busca.Id}/sair", new SairCorrida(busca.Id, motorista));
        await Http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{busca.Id}/concluir");

        // Buscar o carro já é a entrada dele.
        var devolucao = await CorridaAsync(TipoCorrida.DEVOLUCAO);
        var venda = devolucao.VendaId!.Value;
        await Http.FalharAsync(Post, $"leva-e-traz/corridas/{devolucao.Id}/sair", new SairCorrida(devolucao.Id, motorista)); // ainda não foi lavado
        var garagem = await Http.ObterAsync<GaragemDto>("garagem");
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/iniciar", new IniciarServico(venda, garagem.Boxes.First(b => b.Ativo && garagem.Atendimentos.All(a => a.BoxId != b.Id || a.Etapa != EtapaServico.LAVANDO)).Id));
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/concluir");
        await Http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{devolucao.Id}/sair", new SairCorrida(devolucao.Id, motorista));
        await Http.EnviarAsync<Nada>(Post, $"leva-e-traz/corridas/{devolucao.Id}/concluir");
        Assert.Equal(EtapaServico.ENTREGUE, (await Http.ObterAsync<VendaDto>($"vendas/{venda}")).Venda.Etapa);

        // Duas corridas concluídas a R$ 9,00; a tentativa perdida não paga em dobro. O segundo acerto não encontra nada.
        var pix = await api.SqlAsync<long>("select id from meio_pagamento where tipo = 'PIX' limit 1");
        Assert.Equal(18, await Http.EnviarAsync<decimal>(Post, $"leva-e-traz/entregadores/{motorista}/acerto", new AcertarEntregador(motorista, pix)));
        await Http.FalharAsync(Post, $"leva-e-traz/entregadores/{motorista}/acerto", new AcertarEntregador(motorista, pix));

        var hoje = DateTime.UtcNow;
        var linha = (await Http.ObterAsync<RelatorioLevaTrazDto>($"relatorios/leva-e-traz?de={hoje.AddDays(-1):yyyy-MM-dd}&ate={hoje.AddDays(1):yyyy-MM-dd}")).Entregadores.Single(e => e.Nome == "Motorista de Teste");
        Assert.Equal((2, 50m), (linha.Concluidas, linha.PctDePrimeira));
    }

    [Fact]
    public async Task Cep_preenche_o_endereco_e_a_falha_do_servico_nao_atrapalha()
    {
        var e = (await Http.ObterAsync<EnderecoCep?>("ceps/19010000"))!;
        Assert.Equal(("Rua de Teste", "Centro", "SP", -22.1256m), (e.Endereco, e.Bairro, e.Uf, e.Latitude));
        Assert.Equal("Presidente Prudente", await api.SqlAsync<string>($"select nome from cidade where id = {e.CidadeId}"));
        Assert.Equal(HttpStatusCode.NoContent, (await Http.ChamarAsync(HttpMethod.Get, "ceps/19020000")).StatusCode);
    }
}
