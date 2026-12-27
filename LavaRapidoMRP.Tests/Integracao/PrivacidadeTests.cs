using System.Net;
using System.Text.Json;
using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.Privacidade;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Comum;

namespace LavaRapidoMRP.Tests.Integracao;

[Collection("api")]
public sealed class PrivacidadeTests(ApiFixture api)
{
    private static readonly HttpMethod Post = HttpMethod.Post;
    private static int _dia = 200;
    private HttpClient Http => api.Admin;

    private static string Celular() => $"189{Random.Shared.NextInt64(10_000_000, 99_999_999)}";
    private static string Placa() => $"PRV{Random.Shared.Next(10)}{(char)('A' + Random.Shared.Next(10))}{Random.Shared.Next(100):00}";
    private async Task<long> PessoaAsync(string nome, string celular, Papel papel = Papel.CLIENTE) => await Http.EnviarAsync<long>(Post, papel == Papel.CLIENTE ? "clientes" : "entregadores",
        new SalvarParceiro(papel, null, new PessoaDados { Nome = nome, Celular = celular, Email = $"{celular}@exemplo.com.br", Endereco = $"Rua Secreta {celular}", Numero = "10" }, $"Portão azul {celular}"));

    /// <summary>Cliente com carro e uma busca marcada: os lugares onde os dados pessoais ficam.</summary>
    private async Task<(long Agendamento, string Placa)> AgendarAsync(long cliente)
    {
        var placa = Placa();
        var carro = await Http.EnviarAsync<long>(Post, "veiculos", new SalvarVeiculo(null, new() { Placa = placa, Modelo = "Argo", CategoriaId = await api.SqlAsync<long>("select min(id) from categoria_veiculo") }, cliente));
        var servico = await api.SqlAsync<long>("select id from produto where codigo_referencia = 'S001'");
        var id = await Http.EnviarAsync<long>(Post, "agenda/agendamentos", new CriarAgendamento(new(cliente, carro), DiaUtil().ToDateTime(new(9, 0)), [new ItemPedido(servico)], new LevaTrazPedido(ModoLevaTraz.BUSCAR, 3), $"Chave no {placa}"));
        return (id, placa);
    }

    private static DateOnly DiaUtil()
    {
        while (true)
        {
            var dia = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _dia));
            if (dia.DayOfWeek is not (DayOfWeek.Sunday or DayOfWeek.Saturday)) return dia;
        }
    }

    [Fact]
    public async Task Titular_recebe_os_dados_e_depois_a_eliminacao_alcanca_agenda_corridas_e_carro()
    {
        var (celular, nome) = (Celular(), $"Titular {Guid.NewGuid():N}"[..20]);
        var id = await PessoaAsync(nome, celular);
        var (agendamento, placa) = await AgendarAsync(id);

        var dados = await Http.EnviarAsync<DadosTitular>(Post, $"privacidade/pessoas/{id}/exportacao");
        Assert.Equal(nome, JsonDocument.Parse(dados.Json).RootElement.GetProperty("cadastro").GetProperty("nome").GetString());
        Assert.All([celular, placa, "Rua Secreta", "Portão azul"], v => Assert.Contains(v, dados.Json));

        Assert.EndsWith("em_atendimento", await Http.FalharAsync(Post, $"privacidade/pessoas/{id}/eliminacao"));
        await Http.EnviarAsync<Nada>(Post, $"agenda/agendamentos/{agendamento}/cancelar", new CancelarAgendamento(agendamento, "Teste"));
        await Http.EnviarAsync<Nada>(Post, $"privacidade/pessoas/{id}/eliminacao");

        // Nada que identifique sobra em nenhuma tabela ligada à pessoa, nem a placa.
        var marcas = $"{nome}|{celular}|{placa}";
        foreach (var tabela in new[] { "pessoa", "cliente", "veiculo", "agendamento", "corrida", "venda", "venda_item", "checkin" })
            Assert.True(0 == await api.SqlAsync<long>($"select count(*) from {tabela} t where to_jsonb(t)::text ~ '{marcas}'"), $"Sobrou dado pessoal em {tabela}.");
        Assert.Empty((await Http.ObterAsync<Pagina<PessoaResumo>>($"clientes?inativos=true&busca={celular}")).Itens);
        Assert.EndsWith("nao_encontrado", await Http.FalharAsync(Post, $"privacidade/pessoas/{id}/exportacao"));

        var registros = (await Http.ObterAsync<PainelPrivacidade>("privacidade")).Registros.Where(r => r.PessoaId == id).Select(r => r.Operacao);
        Assert.Equal([OperacaoPrivacidade.ELIMINACAO, OperacaoPrivacidade.EXPORTACAO], registros);
    }

    [Fact]
    public async Task Corrida_perde_o_endereco_quando_o_prazo_vence()
    {
        var (velha, _) = await AgendarAsync(await PessoaAsync("Cliente Antigo", Celular()));
        var (nova, _) = await AgendarAsync(await PessoaAsync("Cliente Recente", Celular()));
        foreach (var id in new[] { velha, nova }) await Http.EnviarAsync<Nada>(Post, $"agenda/agendamentos/{id}/cancelar", new CancelarAgendamento(id, "Teste"));
        await api.SqlAsync<long>($"with x as (update corrida set concluida_em = now() - interval '181 days' where agendamento_id = {velha} returning 1) select count(*) from x");
        await using var escopo = api.Servicos.CreateAsyncScope();
        Assert.True(await escopo.ServiceProvider.GetRequiredService<IPrivacidadeRepository>().AnonimizarCorridasAntigasAsync(default) >= 1);
        Assert.Equal(0, await api.SqlAsync<long>($"select count(*) from corrida where agendamento_id = {velha} and endereco like '%Secreta%'"));
        Assert.Equal(1, await api.SqlAsync<long>($"select count(*) from corrida where agendamento_id = {nova} and endereco like '%Secreta%'"));
    }

    [Fact]
    public async Task Cliente_sem_compra_ha_dois_anos_sai_e_quem_presta_servico_fica()
    {
        var (antigo, recente) = (await PessoaAsync("Cliente Sumido", Celular()), await PessoaAsync("Cliente Novo", Celular()));
        var motorista = await PessoaAsync("Motorista Contratado", Celular(), Papel.ENTREGADOR);
        await api.SqlAsync<long>($"with x as (update pessoa set criado_em = now() - interval '3 years' where id in ({antigo}, {motorista}) returning 1) select count(*) from x");
        Assert.True(await Http.EnviarAsync<int>(Post, "privacidade/clientes-inativos/eliminacao") >= 1);
        Assert.Equal("Cliente anonimizado|Cliente Novo|Motorista Contratado", await api.SqlAsync<string>($"select string_agg(nome, '|' order by id) from pessoa where id in ({antigo}, {recente}, {motorista})"));
        Assert.EndsWith("guarda_obrigatoria", await Http.FalharAsync(Post, $"privacidade/pessoas/{motorista}/eliminacao"));
    }

    [Fact]
    public async Task Aviso_e_publico_e_o_resto_so_do_administrador()
    {
        using var anonimo = api.Anonimo();
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/api/v1/privacidade/aviso")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/v1/privacidade")).StatusCode);
        using var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
        Assert.Equal(HttpStatusCode.Forbidden, (await atendente.GetAsync("/api/v1/privacidade")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await atendente.PostAsync("/api/v1/privacidade/pessoas/1/eliminacao", null)).StatusCode);
    }
}
