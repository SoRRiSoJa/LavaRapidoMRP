using LavaRapidoMRP.Domain.Indicadores;
using System.Net;
using System.Net.Http.Json;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Caixas;
using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.Estoque;
using LavaRapidoMRP.Application.Financeiro;
using LavaRapidoMRP.Application.Notas;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Seguranca;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Tests.Dados;

namespace LavaRapidoMRP.Tests.Integracao;

// Os testes dividem o banco, o caixa e os boxes: a coleção faz as classes rodarem em sequência.
[Collection("api")]
public sealed class ApiTests(ApiFixture api)
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    private static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Sao_Paulo"));
    private HttpClient Http => api.Admin;

    // ------------------------------------------------------------ apoio
    private async Task AbrirCaixaAsync() { if (await Http.ObterAsync<CaixaDto?>("caixa/atual") is null) await Http.EnviarAsync<long>(Post, "caixa/abrir", new AbrirCaixa(100)); }
    private Task<long> CategoriaAsync(string descricao) => api.SqlAsync<long>($"select id from categoria_veiculo where descricao = '{descricao}'");
    private Task<long> ClienteAsync() => api.SqlAsync<long>("select min(pessoa_id) from cliente");
    private async Task<long> ProdutoAsync(string codigo) => await api.SqlAsync<long>($"select id from produto where codigo_referencia = '{codigo}'");
    private async Task<decimal> SaldoAsync(long id) => (await Http.ObterAsync<ProdutoDados>($"produtos/{id}")).EstoqueAtual;
    private Task<VendaDto> VendaAsync(long id) => Http.ObterAsync<VendaDto>($"vendas/{id}");
    private async Task<long> DinheiroAsync() => (await Http.ObterAsync<List<MeioPagamentoDto>>("meios-pagamento")).First(m => m.Tipo == TipoMeioPagamento.DINHEIRO).Id;
    private async Task<PagamentoRealizado> PagarAsync(long venda, decimal? valor = null, decimal? entregue = null, bool entregar = false)
    {
        await AbrirCaixaAsync();
        return await Http.EnviarAsync<PagamentoRealizado>(Post, $"vendas/{venda}/pagamentos", new RegistrarPagamento(venda, await DinheiroAsync(), valor, 1, entregue, entregar));
    }

    private static string NovaPlaca() => new([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26))), .. $"{Random.Shared.Next(10)}{(char)('A' + Random.Shared.Next(10))}{Random.Shared.Next(100):00}"]);
    private static string Celular() => $"119{Random.Shared.NextInt64(10_000_000, 99_999_999)}";
    private async Task<FazerCheckIn> CarroNovoAsync(string placa, string categoria = "Carro sedã", params ItemPedido[] itens) => new(new DadosEntrada(OrigemCheckIn.DIGITADA),
        new Atendido(NovoCliente: new("Cliente de Teste", Celular()), NovoVeiculo: new VeiculoDados { Placa = placa, Modelo = "Teste", CategoriaId = await CategoriaAsync(categoria) }), null, itens);
    private async Task<long> EntradaAsync(params ItemPedido[] itens) => await Http.EnviarAsync<long>(Post, "check-ins", await CarroNovoAsync(NovaPlaca(), itens: itens));
    private async Task<long> BalcaoAsync(params ItemPedido[] itens) => await Http.EnviarAsync<long>(Post, "vendas", new AbrirVendaBalcao(new(await ClienteAsync()), itens));
    private async Task<long> BoxLivreAsync()
    {
        var g = await Http.ObterAsync<GaragemDto>("garagem");
        return g.Boxes.First(b => b.Ativo && g.Atendimentos.All(a => a.BoxId != b.Id || a.Etapa != EtapaServico.LAVANDO)).Id;
    }

    private async Task<long> NovoProdutoAsync(TipoProduto tipo, UnidadeMedida un, decimal preco = 0)
    {
        var grupo = (await Http.ObterAsync<List<GrupoDto>>("grupos"))[0].Id;
        return await Http.EnviarAsync<long>(Post, "produtos", new ProdutoDados { Descricao = $"Teste {Guid.NewGuid():N}"[..20], Tipo = tipo, UnidadeMedida = un, GrupoId = grupo, PrecoVenda = preco, DuracaoMin = tipo == TipoProduto.SERVICO ? 30 : 0 });
    }

    // ------------------------------------------------------------ segurança
    [Fact]
    public async Task Sem_token_nada_e_acessivel()
    {
        using var anonimo = api.Anonimo();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.ChamarAsync(Get, "produtos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.ChamarAsync(Post, "auth/login", new Entrar("admin", "errada"))).StatusCode);
    }

    [Fact]
    public async Task Atendente_fica_restrito_a_operacao()
    {
        using var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
        Assert.Equal(HttpStatusCode.OK, (await atendente.ChamarAsync(Get, "garagem")).StatusCode);
        foreach (var caminho in (string[])["relatorios/painel", "fornecedores", "titulos?tipo=PAGAR", "notas", "usuarios", "fichas-tecnicas"])
            Assert.Equal(HttpStatusCode.Forbidden, (await atendente.ChamarAsync(Get, caminho)).StatusCode);
    }

    [Fact]
    public async Task Atendente_quita_a_receber_mas_nao_a_pagar()
    {
        using var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
        var hoje = Hoje;
        foreach (var (tipo, permitido) in new[] { (TipoTitulo.RECEBER, true), (TipoTitulo.PAGAR, false) })
        {
            var nome = $"T{Guid.NewGuid():N}"[..14];
            await Http.EnviarAsync<int>(Post, "titulos", new LancarTitulo(tipo, await DinheiroAsync(), nome, "Teste", null, hoje, 30, 0, 0));
            var t = (await Http.ObterAsync<ListaTitulos>($"titulos?tipo={tipo}&busca={nome}")).Pagina.Itens[0];
            var r = await atendente.ChamarAsync(Post, $"titulos/{t.Id}/quitar", new QuitarTitulo(t.Id, hoje, 30, 0, 0, null));
            Assert.Equal(permitido, r.IsSuccessStatusCode);
        }
    }

    [Fact]
    public async Task Usuario_inativado_perde_o_acesso_com_token_ainda_valido()
    {
        using var gerente = await api.CriarUsuarioAsync(NivelAcesso.ADMINISTRADOR);
        await gerente.ObterAsync<Painel>("relatorios/painel");
        var u = (await Http.ObterAsync<List<UsuarioDto>>("usuarios")).MaxBy(x => x.Id)!;
        await Http.EnviarAsync<long>(Put, $"usuarios/{u.Id}", new SalvarUsuario(u.Id, u.Login, null, u.Nivel, Ativo: false));
        Assert.Equal(HttpStatusCode.Unauthorized, (await gerente.ChamarAsync(Get, "relatorios/painel")).StatusCode);
    }

    // ------------------------------------------------------------ entrada do carro
    [Fact]
    public async Task Nenhuma_venda_abre_sem_cliente_nem_servico_sem_carro()
    {
        var (lavagem, agua) = (await ProdutoAsync("S003"), await ProdutoAsync("M003"));
        Assert.EndsWith("cliente_obrigatorio", await Http.FalharAsync(Post, "vendas", new AbrirVendaBalcao(new(), [new(agua)])));
        Assert.EndsWith("cliente_obrigatorio", await Http.FalharAsync(Post, "check-ins", new FazerCheckIn(new(OrigemCheckIn.DIGITADA), new Atendido())));
        Assert.EndsWith("veiculo_obrigatorio", await Http.FalharAsync(Post, "vendas", new AbrirVendaBalcao(new(await ClienteAsync()), [new(lavagem)])));
    }

    [Fact]
    public async Task Entrada_cadastra_cliente_e_carro_e_a_placa_passa_a_ser_conhecida()
    {
        var placa = NovaPlaca();
        Assert.Null((await Http.ObterAsync<IdentificacaoPlaca>($"check-ins/placas/{placa}")).Veiculo);
        var venda = await Http.EnviarAsync<long>(Post, "check-ins", await CarroNovoAsync($"{placa[..3].ToLowerInvariant()}-{placa[3..]}", "SUV", new ItemPedido(await ProdutoAsync("S003"))));
        var id = await Http.ObterAsync<IdentificacaoPlaca>($"check-ins/placas/{placa}");
        Assert.Equal((venda, "SUV", 1), (id.VendaAberta, id.Veiculo!.Categoria, id.Clientes.Count));

        // SUV paga o fator da categoria; o catálogo e a venda concordam.
        var catalogo = await Http.ObterAsync<List<ItemCatalogo>>($"catalogo?categoriaVeiculoId={await CategoriaAsync("SUV")}");
        Assert.Equal(catalogo.Single(i => i.Codigo == "S003").Preco, (await VendaAsync(venda)).Total);
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/cancelar", new CancelarVenda(venda, "Teste"));
    }

    [Fact]
    public async Task Mesmo_carro_entra_uma_vez_so_mesmo_com_toques_simultaneos()
    {
        var corpo = await CarroNovoAsync(NovaPlaca());
        var respostas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Http.ChamarAsync(Post, "check-ins", corpo)));
        Assert.Single(respostas, r => r.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Foto_da_placa_e_lida_e_foto_sem_placa_e_recusada()
    {
        var foto = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Dados", "placa-mercosul.jpg"));
        using var r = await Http.EnviarArquivoAsync(Post, "check-ins/leitura", foto, "foto");
        var lida = (await r.Content.ReadFromJsonAsync<IdentificacaoPlaca>(ApiFixture.Json))!;
        Assert.Equal("BRA2E19", lida.Placa);
        Assert.True(lida.Leitura!.Confianca > 85);
        using var ruim = await Http.EnviarArquivoAsync(Post, "check-ins/leitura", "isto não é uma foto"u8.ToArray(), "foto");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ruim.StatusCode);
    }

    [Fact]
    public async Task Carro_pode_ser_de_varios_clientes_e_cliente_ter_varios_carros()
    {
        var categoria = await CategoriaAsync("Moto");
        async Task<long> Cliente() => await Http.EnviarAsync<long>(Post, "clientes", new SalvarParceiro(Papel.CLIENTE, null, new PessoaDados { Nome = "Dono de Teste", Celular = Celular() }, null));
        var (ana, bia) = (await Cliente(), await Cliente());
        var placa = NovaPlaca();
        var moto = await Http.EnviarAsync<long>(Post, "veiculos", new SalvarVeiculo(null, new() { Placa = placa, Modelo = "CG 160", CategoriaId = categoria }, ana));
        // Cadastrar a mesma placa para outra pessoa liga o veículo existente, sem duplicar.
        Assert.Equal(moto, await Http.EnviarAsync<long>(Post, "veiculos", new SalvarVeiculo(null, new() { Placa = placa, Modelo = "CG 160", CategoriaId = categoria }, bia)));
        await Http.EnviarAsync<long>(Post, "veiculos", new SalvarVeiculo(null, new() { Placa = NovaPlaca(), Modelo = "Biz", CategoriaId = categoria }, ana));
        Assert.Equal([ana, bia], (await Http.ObterAsync<VeiculoDto>($"veiculos/{moto}")).Clientes.Select(c => c.Id).Order());
        Assert.Equal(2, (await Http.ObterAsync<Pagina<VeiculoResumo>>($"veiculos?clienteId={ana}")).Total);
        await Http.EnviarAsync<Nada>(Delete, $"veiculos/{moto}/clientes/{bia}");
        Assert.Equal(ana, Assert.Single((await Http.ObterAsync<VeiculoDto>($"veiculos/{moto}")).Clientes).Id);
    }

    // ------------------------------------------------------------ atendimento e estoque
    [Fact]
    public async Task Lavagem_baixa_a_solucao_conforme_o_veiculo_e_cancelar_na_fila_devolve()
    {
        var lavagem = await ProdutoAsync("S003");
        var ficha = await Http.ObterAsync<FichaDto>($"fichas-tecnicas/{lavagem}");
        var solucao = ficha.Itens.First(i => i.Tipo == TipoProduto.PRE_PREPARO);
        var fator = (await Http.ObterAsync<List<CategoriaVeiculoDto>>("categorias-veiculo")).Single(c => c.Descricao == "SUV").FatorConsumo;
        var antes = await SaldoAsync(solucao.ProdutoId);

        var venda = await Http.EnviarAsync<long>(Post, "check-ins", await CarroNovoAsync(NovaPlaca(), "SUV", new ItemPedido(lavagem)));
        Assert.Equal(antes - solucao.Quantidade * solucao.FatorPerda * fator / ficha.Rendimento, await SaldoAsync(solucao.ProdutoId));

        // Mudar a ficha entre a entrada e o cancelamento não altera o que volta ao estoque.
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{lavagem}", new SalvarFicha(lavagem, ficha.Rendimento, ficha.TempoPreparo, ficha.ModoPreparo, [.. ficha.Itens.Select(i => new FichaItemEntrada(i.ProdutoId, i.Quantidade * 2, i.UnidadeMedida, i.FatorPerda))]));
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/cancelar", new CancelarVenda(venda, "Desistiu"));
        Assert.Equal(antes, await SaldoAsync(solucao.ProdutoId));
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{lavagem}", new SalvarFicha(lavagem, ficha.Rendimento, ficha.TempoPreparo, ficha.ModoPreparo, [.. ficha.Itens.Select(i => new FichaItemEntrada(i.ProdutoId, i.Quantidade, i.UnidadeMedida, i.FatorPerda))]));
    }

    [Fact]
    public async Task Carro_vai_da_fila_a_entrega_e_o_fiado_encerra_so_quando_paga()
    {
        var venda = await EntradaAsync(new ItemPedido(await ProdutoAsync("S001")));
        var box = await BoxLivreAsync();
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/iniciar", new IniciarServico(venda, box));
        var outro = await EntradaAsync(new ItemPedido(await ProdutoAsync("S001")));
        Assert.Equal(HttpStatusCode.Conflict, (await Http.ChamarAsync(Post, $"vendas/{outro}/iniciar", new IniciarServico(outro, box))).StatusCode);
        await Http.FalharAsync(Post, $"vendas/{venda}/entregar");
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/concluir");
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/entregar");
        Assert.Equal((StatusVenda.ABERTA, EtapaServico.ENTREGUE), ((await VendaAsync(venda)).Venda.Status, (await VendaAsync(venda)).Venda.Etapa));
        Assert.True((await PagarAsync(venda)).Encerrada);
        await Http.EnviarAsync<Nada>(Post, $"vendas/{outro}/cancelar", new CancelarVenda(outro, "Teste"));
    }

    [Fact]
    public async Task Saldo_inicial_do_cadastro_entra_no_estoque_com_movimento()
    {
        var grupo = (await Http.ObterAsync<List<GrupoDto>>("grupos"))[0].Id;
        ProdutoDados Dados(TipoProduto tipo) => new() { Descricao = $"Saldo {Guid.NewGuid():N}", Tipo = tipo, UnidadeMedida = UnidadeMedida.UN, GrupoId = grupo, PrecoCusto = 1.2m, EstoqueAtual = 50 };

        var id = await Http.EnviarAsync<long>(Post, "produtos", Dados(TipoProduto.INSUMO));
        Assert.Equal(50, await SaldoAsync(id));
        var movimento = Assert.Single((await Http.ObterAsync<Pagina<MovimentoDto>>($"estoque/movimentos?produtoId={id}")).Itens);
        Assert.Equal((OrigemMovimento.AJUSTE, 50m, "Saldo inicial"), (movimento.Origem, movimento.SaldoApos, movimento.Motivo));

        // Serviço não tem saldo próprio: recusa, em vez de ignorar o valor.
        Assert.False((await Http.ChamarAsync(Post, "produtos", Dados(TipoProduto.SERVICO))).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Ultima_unidade_disputada_por_dois_lancamentos_vende_uma_vez()
    {
        var id = await NovoProdutoAsync(TipoProduto.MERCADORIA, UnidadeMedida.UN, 5);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(id, 1, "Inventário"));
        var venda = await EntradaAsync();
        var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Http.ChamarAsync(Post, $"vendas/{venda}/itens", new LancarItens(venda, [new(id)], Guid.NewGuid()))));
        Assert.Single(respostas, r => r.IsSuccessStatusCode);
        Assert.Equal(0, await SaldoAsync(id));
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/cancelar", new CancelarVenda(venda, "Teste"));
        Assert.Equal(1, await SaldoAsync(id));
    }

    [Fact]
    public async Task Reenvio_com_a_mesma_chave_nao_lanca_duas_vezes()
    {
        var agua = await ProdutoAsync("M003");
        var venda = await EntradaAsync();
        var comando = new LancarItens(venda, [new(agua)], Guid.NewGuid());
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/itens", comando);
        await Http.ChamarAsync(Post, $"vendas/{venda}/itens", comando);
        Assert.Equal(1, (await VendaAsync(venda)).Itens.Sum(i => i.Quantidade));
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/cancelar", new CancelarVenda(venda, "Teste"));
    }

    [Fact]
    public async Task Pagamento_em_partes_da_troco_e_encerra_no_saldo_zero()
    {
        var venda = await BalcaoAsync(new ItemPedido(await ProdutoAsync("M003"), 4));
        var total = (await VendaAsync(venda)).Total;
        var parte = await PagarAsync(venda, 5, 20);
        Assert.Equal((5m, 15m, total - 5, false), (parte.ValorPago, parte.Troco, parte.Saldo, parte.Encerrada));
        await Http.FalharAsync(Post, $"vendas/{venda}/cancelar", new CancelarVenda(venda, "Teste"));
        await Http.FalharAsync(Post, $"vendas/{venda}/pagamentos", new RegistrarPagamento(venda, await DinheiroAsync(), total));
        var fim = await PagarAsync(venda);
        Assert.Equal((total - 5, true), (fim.ValorPago, fim.Encerrada));
    }

    [Fact]
    public async Task Combo_exige_uma_escolha_por_etapa_e_cobra_o_adicional()
    {
        var combo = await Http.ObterAsync<ComboDto>($"combos/{await ProdutoAsync("C001")}");
        var escolhas = combo.Itens.GroupBy(i => i.Etapa).Select(g => g.MaxBy(i => i.ValorAdicional)!).ToList();
        var corpo = await CarroNovoAsync(NovaPlaca(), itens: new ItemPedido(combo.ProdutoId));
        await Http.FalharAsync(Post, "check-ins", corpo);
        var venda = await Http.EnviarAsync<long>(Post, "check-ins", corpo with { Itens = [new(combo.ProdutoId, 1, null, [.. escolhas.Select(e => e.ProdutoId)])] });
        Assert.Equal(combo.PrecoVenda + escolhas.Sum(e => e.ValorAdicional), (await VendaAsync(venda)).Total);
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/cancelar", new CancelarVenda(venda, "Teste"));
    }

    // ------------------------------------------------------------ painel BSC
    [Fact]
    public async Task Bsc_mede_o_mes_guarda_metas_e_recusa_meta_impossivel()
    {
        Task<PainelBsc> Painel() => Http.ObterAsync<PainelBsc>("relatorios/bsc");
        decimal? De(PainelBsc p, Indicador i) => p.Itens.Single(x => x.Indicador == i).Valor;
        decimal? Meta(PainelBsc p, Indicador i) => p.Itens.Single(x => x.Indicador == i).Meta;
        Task<Nada> Salvar(params MetaIndicador[] m) => Http.EnviarAsync<Nada>(Put, "relatorios/bsc/metas", new SalvarMetas(m));

        var venda = await EntradaAsync(new ItemPedido(await ProdutoAsync("S001")));
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/iniciar", new IniciarServico(venda, await BoxLivreAsync()));
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/concluir");
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/entregar");
        var antes = await Painel();
        Assert.True((await PagarAsync(venda)).Encerrada);
        var depois = await Painel();
        Assert.Equal(12, depois.Itens.Count);
        Assert.Equal((De(antes, Indicador.FATURAMENTO) ?? 0) + (await VendaAsync(venda)).Total, De(depois, Indicador.FATURAMENTO));
        Assert.Equal((De(antes, Indicador.CLIENTES_NOVOS) ?? 0) + 1, De(depois, Indicador.CLIENTES_NOVOS));

        var gasto = Meta(antes, Indicador.GASTO_PRODUTOS);
        await Salvar(new(Indicador.TICKET, 90), new(Indicador.EXTRAS, null), new(Indicador.GASTO_PRODUTOS, 12));
        var p = await Painel();
        Assert.Equal((90m, null, 12m), (Meta(p, Indicador.TICKET), Meta(p, Indicador.EXTRAS), Meta(p, Indicador.GASTO_PRODUTOS)));
        // A meta de gasto é uma só no sistema.
        Assert.Equal(12, (await Http.ObterAsync<ParametrosDto>("parametros")).InsumosAlvo);
        await Http.FalharAsync(Put, "relatorios/bsc/metas", new SalvarMetas([new(Indicador.RETORNO, 120)]));
        await Http.FalharAsync(Put, "relatorios/bsc/metas", new SalvarMetas([new(Indicador.TICKET, -1)]));
        await Http.FalharAsync(Put, "relatorios/bsc/metas", new SalvarMetas([new(Indicador.GASTO_PRODUTOS, null)]));
        await Salvar(new(Indicador.TICKET, Meta(antes, Indicador.TICKET)), new(Indicador.EXTRAS, Meta(antes, Indicador.EXTRAS)), new(Indicador.GASTO_PRODUTOS, gasto));

        Assert.False((await Http.ChamarAsync(Get, $"relatorios/bsc?mes={Hoje.AddMonths(2):yyyy-MM-dd}")).IsSuccessStatusCode);
        using var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
        Assert.Equal(HttpStatusCode.Forbidden, (await atendente.ChamarAsync(Get, "relatorios/bsc")).StatusCode);
    }

    // ------------------------------------------------------------ Pix
    [Fact]
    public async Task Pix_cobra_o_que_falta_e_so_o_administrador_troca_a_chave()
    {
        const string casa = "update parametros_sistema set pix_tipo = {0}, pix_chave = {1}, pix_nome = {2} returning id::int";
        var agua = await ProdutoAsync("M003");
        var venda = await BalcaoAsync(new ItemPedido(agua, 2));
        var total = (await VendaAsync(venda)).Total;
        await api.SqlAsync<int>(string.Format(System.Globalization.CultureInfo.InvariantCulture, casa, "null", "null", "null"));
        try
        {
            Assert.EndsWith("pix_sem_chave", await Http.FalharAsync(Get, $"vendas/{venda}/pix"));

            var dados = System.Text.Json.Nodes.JsonNode.Parse(await (await Http.ChamarAsync(Get, "parametros")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
            async Task<HttpResponseMessage> Salvar(HttpClient quem, string? tipo, string? chave)
            {
                (dados["pixTipo"], dados["pixChave"], dados["pixNome"]) = (tipo, chave, "João da Lavagem");
                return await quem.ChamarAsync(Put, "parametros", dados);
            }
            Assert.False((await Salvar(Http, "CPF", "111.111.111-11")).IsSuccessStatusCode);
            Assert.False((await Salvar(Http, null, "loja@exemplo.com")).IsSuccessStatusCode);
            Assert.False((await Salvar(Http, "EMAIL", null)).IsSuccessStatusCode);
            using var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
            Assert.Equal(HttpStatusCode.Forbidden, (await Salvar(atendente, "CELULAR", "(18) 99999-1234")).StatusCode);
            Assert.True((await Salvar(Http, "CELULAR", "(18) 99999-1234")).IsSuccessStatusCode);

            var pix = await atendente.ObterAsync<PixCobranca>($"vendas/{venda}/pix");
            Assert.Equal((total, "+5518999991234", "Joao da Lavagem"), (pix.Valor, pix.Chave, pix.Recebedor));
            Assert.Contains("0114+5518999991234", pix.CopiaECola);
            Assert.Equal(1, (await Http.ObterAsync<PixCobranca>($"vendas/{venda}/pix?valor=1")).Valor);
            Assert.EndsWith("pix_valor", await Http.FalharAsync(Get, $"vendas/{venda}/pix?valor=99999"));
            Assert.EndsWith("pix_valor", await Http.FalharAsync(Get, $"vendas/{venda}/pix?valor=0"));

            // Mostrar o código não registra pagamento; o que já foi recebido sai da cobrança.
            Assert.Equal(0, (await VendaAsync(venda)).Recebido);
            await PagarAsync(venda, 1);
            Assert.Equal(total - 1, (await Http.ObterAsync<PixCobranca>($"vendas/{venda}/pix")).Valor);
            await PagarAsync(venda);
            Assert.EndsWith("pix_sem_saldo", await Http.FalharAsync(Get, $"vendas/{venda}/pix"));
        }
        finally { await api.SqlAsync<int>(string.Format(System.Globalization.CultureInfo.InvariantCulture, casa, "'ALEATORIA'", "'123e4567-e12b-12d1-a456-426655440000'", "null")); }
    }

    // ------------------------------------------------------------ pré-preparo e fichas
    [Fact]
    public async Task Ficha_com_nome_serve_a_varios_servicos_e_baixa_a_quantidade_exata_no_lancamento()
    {
        // LAVAGEM-HATCH-PEQUENO: 800 ml de pré-preparo, 1 sachê e 10 g de cera.
        var (solucao, sache, cera) = (await ProdutoAsync("P001"), await NovoProdutoAsync(TipoProduto.INSUMO, UnidadeMedida.UN), await NovoProdutoAsync(TipoProduto.INSUMO, UnidadeMedida.KG));
        await ComprarAsync(sache, 20, 2);
        await ComprarAsync(cera, 1, 90);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(solucao, await SaldoAsync(solucao) + 5000, "Contagem"));
        var nome = $"LAVAGEM-{Guid.NewGuid():N}"[..20];
        var ficha = await Http.EnviarAsync<long>(Post, "fichas-tecnicas", new CriarFicha(nome));
        Assert.EndsWith("nome_em_uso", await Http.FalharAsync(Post, "fichas-tecnicas", new CriarFicha(nome.ToLowerInvariant())));

        var hatch = await CategoriaAsync("Carro hatch");
        async Task<long> Servico(string n, long? f)
        {
            var grupo = (await Http.ObterAsync<List<GrupoDto>>("grupos"))[0].Id;
            return await Http.EnviarAsync<long>(Post, "produtos", new ProdutoDados { Descricao = $"{n} {nome}", Tipo = TipoProduto.SERVICO, UnidadeMedida = UnidadeMedida.UN, GrupoId = grupo, PrecoVenda = 40, DuracaoMin = 30, Excecoes = f is null ? [] : [new(hatch, null, null, f)] });
        }
        // Ficha ainda vazia não pode ser escolhida: a falha apareceria só com o carro na loja.
        Assert.EndsWith("ficha_vazia", await Http.FalharAsync(Post, "produtos", new ProdutoDados { Descricao = "X " + nome, Tipo = TipoProduto.SERVICO, UnidadeMedida = UnidadeMedida.UN, GrupoId = 1, PrecoVenda = 40, DuracaoMin = 30, Excecoes = [new(hatch, null, null, ficha)] }));
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{ficha}", new SalvarFicha(ficha, 1, null, null, [new(solucao, 800, UnidadeMedida.ML), new(sache, 1, UnidadeMedida.UN), new(cera, 10, UnidadeMedida.G)]));

        var ducha = await Servico("Ducha", ficha);
        var simples = await Servico("Simples", null);
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{simples}", new SalvarFicha(simples, 1, null, null, [new(ficha, 1, UnidadeMedida.UN)]));
        async Task<(decimal, decimal, decimal)> Saldos() => (await SaldoAsync(solucao), await SaldoAsync(sache), await SaldoAsync(cera));
        var (a, b, c) = await Saldos();

        // No hatch, a ducha baixa a ficha tal como escrita, sem o fator de consumo, assim que é lançada.
        var v1 = await Http.EnviarAsync<long>(Post, "check-ins", await CarroNovoAsync(NovaPlaca(), "Carro hatch", new ItemPedido(ducha)));
        Assert.Equal((a - 800, b - 1, c - 0.010m), await Saldos());
        // No SUV, a lavagem simples usa a mesma ficha como item da ficha dela, com o fator; o sachê continua um só.
        var suv = (await Http.ObterAsync<List<CategoriaVeiculoDto>>("categorias-veiculo")).Single(x => x.Descricao == "SUV").FatorConsumo;
        var v2 = await Http.EnviarAsync<long>(Post, "check-ins", await CarroNovoAsync(NovaPlaca(), "SUV", new ItemPedido(simples)));
        Assert.Equal((a - 800 - 800 * suv, b - 2, c - 0.010m - 0.010m * suv), await Saldos());
        // Ducha em outro tipo, sem ficha: vende e não baixa nada.
        var v3 = await Http.EnviarAsync<long>(Post, "check-ins", await CarroNovoAsync(NovaPlaca(), "SUV", new ItemPedido(ducha)));
        Assert.Equal(b - 2, await SaldoAsync(sache));

        // O custo é o que a ficha manda, e muda junto quando ela muda.
        var linha = (await Http.ObterAsync<List<CustoPorTipo>>($"produtos/{ducha}/custos")).Single(x => x.CategoriaId == hatch);
        var solucaoCusto = (await Http.ObterAsync<ProdutoDados>($"produtos/{solucao}")).PrecoCusto;
        Assert.Equal((nome, Math.Round(800 * solucaoCusto + 2 + 0.9m, 2)), (linha.Ficha, linha.Produtos));
        Assert.Equal(linha.Preco - linha.Produtos - linha.MaoDeObra, linha.Sobra);
        Assert.EndsWith("ficha_em_uso", await Http.FalharAsync(Delete, $"fichas-tecnicas/{ficha}"));
        Assert.EndsWith("produto_nao_vendavel", await Http.FalharAsync(Post, $"vendas/{v1}/itens", new LancarItens(v1, [new(ficha)])));

        foreach (var v in (long[])[v1, v2, v3]) await Http.EnviarAsync<Nada>(Post, $"vendas/{v}/cancelar", new CancelarVenda(v, "Teste"));
        Assert.Equal((a, b, c), await Saldos());

        // Copiar cria outra ficha igual, que pode ser excluída porque ninguém a usa.
        var copia = await Http.EnviarAsync<long>(Post, "fichas-tecnicas", new CriarFicha(nome + "-B", ficha));
        Assert.Equal(3, (await Http.ObterAsync<FichaDto>($"fichas-tecnicas/{copia}")).Itens.Count);
        await Http.EnviarAsync<Nada>(Delete, $"fichas-tecnicas/{copia}");
    }

    [Fact]
    public async Task Produto_inativado_sai_da_lista_de_venda()
    {
        var id = await NovoProdutoAsync(TipoProduto.MERCADORIA, UnidadeMedida.UN, 5);
        var dados = await Http.ObterAsync<ProdutoDados>($"produtos/{id}");
        await Http.EnviarAsync<long>(Put, $"produtos/{id}", new ProdutoDados { Id = id, Descricao = dados.Descricao, Tipo = dados.Tipo, UnidadeMedida = dados.UnidadeMedida, GrupoId = dados.GrupoId, PrecoVenda = 5, Ativo = false });
        Assert.DoesNotContain(await Http.ObterAsync<List<ItemCatalogo>>("catalogo"), i => i.ProdutoId == id);
    }

    [Fact]
    public async Task Producao_baixa_insumos_e_apura_o_custo_pelo_rendimento_real()
    {
        var insumo = await NovoProdutoAsync(TipoProduto.INSUMO, UnidadeMedida.KG);
        await ComprarAsync(insumo, 10, 30);
        var preparo = await NovoProdutoAsync(TipoProduto.PRE_PREPARO, UnidadeMedida.G);
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{preparo}", new SalvarFicha(preparo, 1000, null, null, [new FichaItemEntrada(insumo, 1000, UnidadeMedida.G, 1.5m)]));

        // Planejou 2 kg (consome 3 kg brutos, R$ 90), rendeu 1,8 kg.
        await Http.EnviarAsync<long>(Post, "producoes", new RegistrarProducao(preparo, 2000, 1800, Hoje, null, null));
        Assert.Equal(7, await SaldoAsync(insumo));
        var p = await Http.ObterAsync<ProdutoDados>($"produtos/{preparo}");
        Assert.Equal((1800m, 0.05m), (p.EstoqueAtual, p.PrecoCusto));
    }

    [Fact]
    public async Task Compra_mais_cara_recalcula_o_custo_dos_servicos_pelo_outbox()
    {
        var insumo = await NovoProdutoAsync(TipoProduto.INSUMO, UnidadeMedida.KG);
        await ComprarAsync(insumo, 1, 10);
        var servico = await NovoProdutoAsync(TipoProduto.SERVICO, UnidadeMedida.UN, 50);
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{servico}", new SalvarFicha(servico, 1, null, null, [new FichaItemEntrada(insumo, 500, UnidadeMedida.G)]));
        Assert.Equal(5, (await Http.ObterAsync<ProdutoDados>($"produtos/{servico}")).PrecoCusto);

        await ComprarAsync(insumo, 1, 30); // média: 20/kg
        for (var i = 0; i < 60 && (await Http.ObterAsync<ProdutoDados>($"produtos/{servico}")).PrecoCusto != 10; i++) await Task.Delay(250);
        Assert.Equal(10, (await Http.ObterAsync<ProdutoDados>($"produtos/{servico}")).PrecoCusto);
    }

    [Fact]
    public async Task Ficha_ciclica_e_recusada()
    {
        var (a, b) = (await NovoProdutoAsync(TipoProduto.PRE_PREPARO, UnidadeMedida.KG), await NovoProdutoAsync(TipoProduto.PRE_PREPARO, UnidadeMedida.KG));
        await Http.ChamarAsync(Put, $"fichas-tecnicas/{a}", new SalvarFicha(a, 1, null, null, [new FichaItemEntrada(b, 1, UnidadeMedida.KG)]));
        Assert.EndsWith("ficha_ciclica", await Http.FalharAsync(Put, $"fichas-tecnicas/{b}", new SalvarFicha(b, 1, null, null, [new FichaItemEntrada(a, 1, UnidadeMedida.KG)])));
    }

    // ------------------------------------------------------------ NF-e
    private async Task<(Guid Id, PreviaImportacao Previa)> ImportarAsync(string xml)
    {
        using var r = await Http.EnviarXmlAsync(xml);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var id = await r.Content.ReadFromJsonAsync<Guid>();
        return (id, await Http.ObterAsync<PreviaImportacao>($"notas/importacoes/{id}"));
    }

    private async Task ComprarAsync(long produto, decimal quantidade, decimal preco)
    {
        var (id, previa) = await ImportarAsync(NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("X", "Item", "KG", quantidade, preco)).Xml);
        await ConfirmarAsync(id, previa, new VinculoItem(1, produto, null, 1, quantidade));
    }

    private async Task<long> ConfirmarAsync(Guid id, PreviaImportacao previa, params VinculoItem[] itens) => await Http.EnviarAsync<long>(Post, $"notas/importacoes/{id}/confirmar",
        new ConfirmarImportacao(id, Hoje, await DinheiroAsync(), previa.Nota.Duplicatas, null, itens));

    [Fact]
    public async Task Nfe_da_entrada_cria_fornecedor_e_titulo_e_ensina_o_vinculo()
    {
        var cnpj = NfeExemplo.Cnpj();
        ItemExemplo[] itens = [new("REF", "REFRIGERANTE CX12", "CX", 5, 36, Ipi: 3, St: 6, Frete: 20, Desconto: 5), new("ARZ", "ARROZ 5KG", "FD", 2, 150)];
        var (_, xml) = NfeExemplo.Gerar(cnpj, itens);
        var (id, previa) = await ImportarAsync(xml);
        Assert.Null(previa.FornecedorId);
        Assert.All(previa.Itens, i => Assert.Null(i.ProdutoId));
        Assert.Equal(id, (await ImportarAsync(xml)).Id); // reenviar a pendente devolve a mesma

        var refri = await NovoProdutoAsync(TipoProduto.MERCADORIA, UnidadeMedida.UN, 7);
        var grupo = (await Http.ObterAsync<List<GrupoDto>>("grupos"))[0].Id;
        var nota = await Http.ObterAsync<NotaDto>($"notas/{await ConfirmarAsync(id, previa,
            new VinculoItem(1, refri, null, 12, 4), new VinculoItem(2, null, new NovoProduto(null, TipoProduto.INSUMO, UnidadeMedida.KG, grupo), 30, 2))}");

        var p = await Http.ObterAsync<ProdutoDados>($"produtos/{refri}");
        Assert.Equal((48m, 3.4m), (p.EstoqueAtual, p.PrecoCusto)); // recebeu 4 das 5 caixas; custo sobre o faturado
        Assert.Equal(60, await SaldoAsync(nota.Itens[1].ProdutoId));
        Assert.Equal(504, nota.Nota.ValorTotalNota);
        Assert.Equal(504, Assert.Single(nota.Titulos).ValorBruto);

        using (var repetida = await Http.EnviarXmlAsync(xml)) Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);

        var (_, segunda) = await ImportarAsync(NfeExemplo.Gerar(cnpj, itens).Xml);
        Assert.NotNull(segunda.FornecedorId);
        Assert.Equal([(refri, 12m, FormaVinculo.HISTORICO), (nota.Itens[1].ProdutoId, 30m, FormaVinculo.HISTORICO)], segunda.Itens.Select(i => (i.ProdutoId!.Value, i.QtdeEmbalagem, i.Vinculo)));
    }

    [Fact]
    public async Task Confirmacoes_simultaneas_dao_uma_entrada_so()
    {
        var produto = await NovoProdutoAsync(TipoProduto.INSUMO, UnidadeMedida.KG);
        var (id, previa) = await ImportarAsync(NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("X", "Item", "KG", 10, 5)).Xml);
        var comando = new ConfirmarImportacao(id, Hoje, await DinheiroAsync(), previa.Nota.Duplicatas, null, [new VinculoItem(1, produto, null, 1, 10)]);
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Http.ChamarAsync(Post, $"notas/importacoes/{id}/confirmar", comando)));
        Assert.Single(respostas, r => r.IsSuccessStatusCode);
        Assert.Equal(10, await SaldoAsync(produto));
    }

    // ------------------------------------------------------------ invariantes e relatórios
    [Fact]
    public async Task Relatorios_respondem_e_conferem_entre_si()
    {
        var (de, ate) = (DateTime.UtcNow.AddDays(-30).ToString("yyyy-MM-dd"), DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd"));
        var dias = await Http.ObterAsync<List<FaturamentoDia>>($"relatorios/faturamento?de={de}&ate={ate}");
        var ranking = await Http.ObterAsync<List<RankingProduto>>($"relatorios/ranking?de={de}&ate={ate}&ordem=FATURAMENTO&limite=200");
        Assert.True(dias.Sum(d => d.Faturamento) > 0);
        // A taxa do leva e traz é faturamento, mas não é produto.
        Assert.Equal(dias.Sum(d => d.Faturamento - d.TaxasLevaTraz), ranking.Sum(r => r.Faturamento));
        Assert.NotEmpty(await Http.ObterAsync<List<RegiaoClientes>>($"relatorios/mapa-clientes?de={de}&ate={ate}"));
        Assert.NotEmpty((await Http.ObterAsync<FluxoCaixa>($"relatorios/fluxo-caixa?de={de}&ate={ate}")).Dias);
    }

    private Task<Painel> PainelAsync(PeriodoPainel periodo = PeriodoPainel.HOJE) => Http.ObterAsync<Painel>($"relatorios/painel?periodo={periodo}");

    [Fact]
    public async Task Painel_acompanha_venda_cancelamento_e_perda()
    {
        var produto = await NovoProdutoAsync(TipoProduto.MERCADORIA, UnidadeMedida.UN, 12);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(produto, 20, "Contagem"));
        var antes = await PainelAsync();

        var venda = await BalcaoAsync(new ItemPedido(produto, 3));
        await Http.EnviarAsync<Nada>(Post, $"vendas/{venda}/itens", new LancarItens(venda, [new(produto)]));
        await Http.EnviarAsync<Nada>(Delete, $"vendas/{venda}/itens/{(await VendaAsync(venda)).Itens[1].Id}");
        var aberta = await PainelAsync();
        Assert.Equal((antes.Garagem.EmAberto + 36, antes.Vendas.Faturamento), (aberta.Garagem.EmAberto, aberta.Vendas.Faturamento));

        await PagarAsync(venda);
        var depois = await PainelAsync();
        Assert.Equal((36m, 1m, 0m, 12m, 1m), (depois.Vendas.Faturamento - antes.Vendas.Faturamento, depois.Vendas.Vendas - antes.Vendas.Vendas, depois.Vendas.Carros - antes.Vendas.Carros,
            depois.Vendas.Cancelado - antes.Vendas.Cancelado, depois.Vendas.ItensCancelados - antes.Vendas.ItensCancelados));
        Assert.Equal(depois.Vendas.Faturamento, depois.Horas.Sum(h => h.Atual));
        Assert.Equal(depois.Vendas.Faturamento, depois.Pagamentos.Sum(p => p.Total));
        Assert.Equal(depois.Vendas.Faturamento, depois.Dias[^1].Faturamento);

        // Ajuste para cima não é perda; para baixo, é.
        var insumo = await ProdutoAsync("I005");
        var saldo = await SaldoAsync(insumo);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(insumo, saldo + 100, "Contagem"));
        Assert.Equal(depois.Estoque.Perdas, (await PainelAsync()).Estoque.Perdas);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(insumo, saldo, "Vazou"));
        Assert.True((await PainelAsync()).Estoque.Perdas > depois.Estoque.Perdas);
    }

    [Fact]
    public async Task Painel_so_compara_periodos_com_historico_completo()
    {
        // A demonstração tem 5 semanas: cobre a semana anterior, mas não as quatro semanas anteriores.
        var semana = await PainelAsync(PeriodoPainel.SETE_DIAS);
        Assert.True(semana.Comparacao!.Faturamento > 0);
        Assert.Equal(semana.Vendas.Faturamento, semana.Dias.TakeLast(7).Sum(d => d.Faturamento));
        Assert.Null((await PainelAsync(PeriodoPainel.QUATRO_SEMANAS)).Comparacao);

        var hoje = await PainelAsync();
        Assert.Equal(6, hoje.Chegadas.Select(c => c.Dia).Distinct().Count()); // domingo fechado
        Assert.NotEmpty(hoje.Servicos);
        Assert.Equal(HttpStatusCode.BadRequest, (await Http.ChamarAsync(Get, "relatorios/painel?periodo=99")).StatusCode);
    }

    [Fact]
    public async Task Swagger_desligado_por_padrao_e_saude_publica()
    {
        using var anonimo = api.Anonimo();
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync("/swagger/v1/swagger.json")).StatusCode);
    }
}
