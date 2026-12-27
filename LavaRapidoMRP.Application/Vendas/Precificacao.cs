using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Domain.Cadastros;

namespace LavaRapidoMRP.Application.Vendas;

/// <summary>Um serviço, combo ou mercadoria pedido pelo cliente. Escolhas são os produtos marcados nas etapas de um combo.</summary>
public sealed record ItemPedido(long ProdutoId, decimal Quantidade = 1, string? Observacao = null, IReadOnlyList<long>? Escolhas = null);

public sealed record Escolha(long ProdutoId, decimal Quantidade);

/// <summary>Item com preço e tempo resolvidos para a categoria do veículo.</summary>
public sealed record ItemCotado(Produto Produto, decimal Quantidade, decimal Preco, int DuracaoMin, IReadOnlyList<Escolha> Escolhas, string? Observacao)
{
    public decimal Total => Domain.Vendas.Dinheiro.Arredondar(Quantidade * Preco);
    public int Minutos => (int)Math.Ceiling(Quantidade * DuracaoMin);
}

public sealed record OpcaoCombo(long ProdutoId, string Produto, decimal Adicional, int DuracaoMin);
public sealed record EtapaCombo(int Etapa, string Descricao, IReadOnlyList<OpcaoCombo> Opcoes);
public sealed record ItemCatalogo(long ProdutoId, string Codigo, string Descricao, TipoProduto Tipo, string Grupo, decimal Preco, int DuracaoMin, decimal? Saldo, IReadOnlyList<EtapaCombo> Etapas);

/// <summary>Tabela de preços. Com a categoria do veículo, já vem com o preço e o tempo dela.</summary>
public sealed record ObterCatalogo(long? CategoriaVeiculoId = null) : IQuery<IReadOnlyList<ItemCatalogo>>;

public sealed class ItemPedidoValidator : AbstractValidator<ItemPedido>
{
    public ItemPedidoValidator()
    {
        RuleFor(i => i.ProdutoId).GreaterThan(0).WithMessage("Selecione um serviço ou produto.");
        RuleFor(i => i.Quantidade).GreaterThan(0).LessThanOrEqualTo(9999);
        RuleFor(i => i.Observacao).MaximumLength(200);
    }
}

public sealed class PrecificacaoServico(IProdutoRepository produtos, IFichaRepository fichas, IVeiculoRepository veiculos)
{
    public async Task<Resultado<IReadOnlyList<ItemCotado>>> CotarAsync(IReadOnlyList<ItemPedido> itens, long? categoriaId, CancellationToken ct)
    {
        var categoria = categoriaId is { } id ? await veiculos.CategoriaAsync(id, ct) : null;
        if (categoriaId is not null && categoria is null) return Erro.NaoEncontrado("Categoria de veículo");
        var cotados = new List<ItemCotado>(itens.Count);
        foreach (var item in itens)
        {
            var cotado = await CotarAsync(item, categoria, ct);
            if (!cotado.Sucesso) return cotado.Erro!;
            cotados.Add(cotado.Valor);
        }
        return cotados;
    }

    private async Task<Resultado<ItemCotado>> CotarAsync(ItemPedido item, CategoriaVeiculo? categoria, CancellationToken ct)
    {
        if (await produtos.BuscarAsync(item.ProdutoId, ct) is not { Ativo: true } p) return Erro.NaoEncontrado("Produto");
        if (p.Tipo is TipoProduto.INSUMO or TipoProduto.PRE_PREPARO or TipoProduto.FICHA) return Erro.Regra("produto_nao_vendavel", $"{p.Descricao} é de uso interno e não pode ser vendido.");
        if (p.PrecoVenda <= 0) return Erro.Regra("sem_preco", $"{p.Descricao} está sem preço de venda.");

        IReadOnlyList<ComboItemDto> marcadas = [];
        if (p.Tipo == TipoProduto.COMBO)
        {
            var escolha = await EscolherAsync(p, item.Escolhas ?? [], ct);
            if (!escolha.Sucesso) return escolha.Erro!;
            marcadas = escolha.Valor;
        }
        if (categoria is null && (p.Tipo == TipoProduto.SERVICO || marcadas.Any(m => m.Tipo == TipoProduto.SERVICO)))
            return Erro.Regra("veiculo_obrigatorio", $"{p.Descricao} é um serviço: informe o veículo.");

        var excecoes = categoria is null ? new Dictionary<long, ExcecaoCategoria>() : await produtos.ExcecoesAsync([p.Id, .. marcadas.Select(m => m.ProdutoId)], categoria.Id, ct);
        var preco = TabelaPreco.Preco(p.Tipo, p.PrecoVenda, categoria, excecoes.GetValueOrDefault(p.Id), marcadas.Sum(m => m.ValorAdicional));
        var duracao = p.Tipo switch
        {
            TipoProduto.SERVICO => TabelaPreco.Duracao(p.DuracaoMin, categoria, excecoes.GetValueOrDefault(p.Id)),
            TipoProduto.COMBO => (int)Math.Ceiling(marcadas.Sum(m => m.Quantidade * TabelaPreco.Duracao(m.DuracaoMin, categoria, excecoes.GetValueOrDefault(m.ProdutoId)))),
            _ => 0
        };
        return new ItemCotado(p, item.Quantidade, preco, duracao, [.. marcadas.Select(m => new Escolha(m.ProdutoId, m.Quantidade))], item.Observacao);
    }

    // Etapa com uma só opção é automática; nas demais o cliente escolhe exatamente uma.
    private async Task<Resultado<IReadOnlyList<ComboItemDto>>> EscolherAsync(Produto combo, IReadOnlyList<long> escolhidos, CancellationToken ct)
    {
        var itens = await fichas.ItensComboAsync(combo.Id, ct);
        if (itens.Count == 0) return Erro.Regra("combo_sem_itens", $"{combo.Descricao} não tem itens cadastrados.");
        var escolhas = new List<ComboItemDto>();
        foreach (var etapa in itens.GroupBy(i => i.Etapa))
        {
            var opcoes = etapa.ToList();
            var marcadas = opcoes.Count == 1 ? opcoes : opcoes.Where(o => escolhidos.Contains(o.ProdutoId)).ToList();
            if (marcadas.Count != 1) return Erro.Regra("escolha_invalida", $"{combo.Descricao}: escolha uma opção em \"{opcoes[0].EtapaDescricao}\".");
            escolhas.Add(marcadas[0]);
        }
        return escolhas;
    }

    public async Task<Resultado<IReadOnlyList<ItemCatalogo>>> CatalogoAsync(long? categoriaId, CancellationToken ct)
    {
        var categoria = categoriaId is { } id ? await veiculos.CategoriaAsync(id, ct) : null;
        if (categoriaId is not null && categoria is null) return Erro.NaoEncontrado("Categoria de veículo");
        var vendaveis = await produtos.VendaveisAsync(ct);
        var combos = await fichas.CombosAsync(ct);
        long[] ids = [.. vendaveis.Select(v => v.Id), .. combos.SelectMany(c => c.Select(i => i.ProdutoId))];
        var excecoes = categoria is null ? new Dictionary<long, ExcecaoCategoria>() : await produtos.ExcecoesAsync([.. ids.Distinct()], categoria.Id, ct);
        return vendaveis.Select(v =>
        {
            var etapas = combos[v.Id].GroupBy(i => (i.Etapa, i.EtapaDescricao)).OrderBy(g => g.Key.Etapa).Select(g => new EtapaCombo(g.Key.Etapa, g.Key.EtapaDescricao,
                [.. g.Select(o => new OpcaoCombo(o.ProdutoId, o.Produto, Adicional(o), (int)Math.Ceiling(o.Quantidade * TabelaPreco.Duracao(o.DuracaoMin, categoria, excecoes.GetValueOrDefault(o.ProdutoId)))))])).ToList();
            // O tempo do combo no catálogo é o da opção mais demorada: melhor sobrar tempo que faltar.
            var duracao = v.Tipo == TipoProduto.COMBO ? etapas.Sum(e => e.Opcoes.Max(o => o.DuracaoMin)) : v.Tipo == TipoProduto.SERVICO ? TabelaPreco.Duracao(v.DuracaoMin, categoria, excecoes.GetValueOrDefault(v.Id)) : 0;
            return new ItemCatalogo(v.Id, v.CodigoReferencia, v.Descricao, v.Tipo, v.Grupo, TabelaPreco.Preco(v.Tipo, v.PrecoVenda, categoria, excecoes.GetValueOrDefault(v.Id)), duracao,
                v.Tipo == TipoProduto.MERCADORIA ? v.EstoqueAtual : null, etapas);

            // Diferença entre preços cheios: assim o que a tela soma é o que será cobrado, com o mesmo arredondamento.
            decimal Adicional(ComboItemDto o) => TabelaPreco.Preco(TipoProduto.COMBO, v.PrecoVenda, categoria, excecoes.GetValueOrDefault(v.Id), o.ValorAdicional)
                - TabelaPreco.Preco(TipoProduto.COMBO, v.PrecoVenda, categoria, excecoes.GetValueOrDefault(v.Id));
        }).ToList();
    }
}

public sealed class CatalogoHandler(PrecificacaoServico precos) : IRequestHandler<ObterCatalogo, Resultado<IReadOnlyList<ItemCatalogo>>>
{
    public Task<Resultado<IReadOnlyList<ItemCatalogo>>> Handle(ObterCatalogo q, CancellationToken ct) => precos.CatalogoAsync(q.CategoriaVeiculoId, ct);
}
