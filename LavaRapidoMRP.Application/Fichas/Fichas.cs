using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Estoque;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Domain.Cadastros;
using LavaRapidoMRP.Domain.Fichas;

namespace LavaRapidoMRP.Application.Fichas;

public sealed class FichaResumo
{
    public long ProdutoId { get; init; }
    public string CodigoReferencia { get; init; } = "";
    public string Produto { get; init; } = "";
    public TipoProduto Tipo { get; init; }
    public UnidadeMedida Unidade { get; init; }
    public int? Versao { get; init; }
    public decimal? Rendimento { get; init; }
    public decimal? CustoTotal { get; init; }
    public decimal PrecoVenda { get; init; }
    public int Itens { get; init; }
    /// <summary>Serviços e fichas que usam esta ficha. Só para as que têm nome.</summary>
    public string? UsadaEm { get; init; }
    public decimal? CustoUnitario => Rendimento > 0 ? CustoTotal / Rendimento : null;
    /// <summary>Custo dos insumos sobre o preço de venda, em %.</summary>
    public decimal? PctInsumos => PrecoVenda > 0 && CustoUnitario is { } c ? c / PrecoVenda * 100 : null;
}

public sealed class FichaItemDto
{
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public TipoProduto Tipo { get; init; }
    public decimal Quantidade { get; init; }
    public UnidadeMedida UnidadeMedida { get; init; }
    public UnidadeMedida UnidadeEstoque { get; init; }
    public decimal FatorPerda { get; init; } = 1;
    public decimal PrecoCusto { get; init; }
    public decimal EstoqueAtual { get; init; }
    public decimal Custo { get; init; }
}

public sealed class FichaDto
{
    public long Id { get; init; }
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public TipoProduto Tipo { get; init; }
    public UnidadeMedida Unidade { get; init; }
    public decimal PrecoVenda { get; init; }
    public decimal EstoqueAtual { get; init; }
    public int Versao { get; init; }
    public decimal Rendimento { get; init; }
    public int? TempoPreparo { get; init; }
    public string? ModoPreparo { get; init; }
    public decimal CustoTotal { get; init; }
    public DateTime CriadoEm { get; init; }
    public IReadOnlyList<FichaItemDto> Itens { get; set; } = [];
    public decimal CustoUnitario => Rendimento > 0 ? CustoTotal / Rendimento : 0;
    public int DuracaoMin { get; init; }
    /// <summary>Quanto vale uma hora de trabalho, em Administração. Zero enquanto não for informado.</summary>
    public decimal CustoHora { get; init; }
    public decimal MaoDeObra => Math.Round(CustoHora * DuracaoMin / 60, 2);
    public decimal? PctInsumos => PrecoVenda > 0 ? CustoUnitario / PrecoVenda * 100 : null;
    /// <summary>O que sobra depois dos insumos e do tempo de trabalho.</summary>
    public decimal Margem => PrecoVenda - CustoUnitario - MaoDeObra;
}

public sealed class ProducaoDto
{
    public long Id { get; init; }
    public DateOnly DataProducao { get; init; }
    public DateOnly? Validade { get; init; }
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public UnidadeMedida Unidade { get; init; }
    public decimal RendimentoPrevisto { get; init; }
    public decimal RendimentoReal { get; init; }
    public decimal CustoTotal { get; init; }
    public string? Observacao { get; init; }
    public string Usuario { get; init; } = "";
    public decimal CustoUnitario => CustoTotal / RendimentoReal;
}

public sealed class ComboItemDto
{
    public int Etapa { get; init; }
    public string EtapaDescricao { get; init; } = "";
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public decimal Quantidade { get; init; } = 1;
    public decimal ValorAdicional { get; init; }
    public decimal PrecoCusto { get; init; }
    public TipoProduto Tipo { get; init; }
    public int DuracaoMin { get; init; }
}

public sealed record ComboDto(long ProdutoId, string Produto, decimal PrecoVenda, decimal PrecoCusto, IReadOnlyList<ComboItemDto> Itens);

public interface IFichaRepository
{
    /// <summary>Carrega produtos e fichas vigentes em memória para custeio e explosão.</summary>
    Task<GrafoFichas> CarregarGrafoAsync(CancellationToken ct);
    Task<IReadOnlyList<FichaResumo>> ListarFichasAsync(string? busca, TipoProduto? tipo, CancellationToken ct);
    Task<FichaDto?> ObterFichaAsync(long produtoId, CancellationToken ct);
    Task<long> SalvarFichaAsync(FichaTecnica ficha, IReadOnlyList<decimal> custos, int? tempoPreparo, string? modoPreparo, CancellationToken ct);
    Task<bool> NomeEmUsoAsync(string nome, long? excetoId, CancellationToken ct);
    Task<long> CriarFichaAsync(string nome, CancellationToken ct);
    Task RenomearAsync(long produtoId, string nome, CancellationToken ct);
    /// <summary>Onde a ficha com nome é usada, por extenso; nulo se em lugar nenhum.</summary>
    Task<string?> UsadaEmAsync(long produtoId, CancellationToken ct);
    Task InativarAsync(long produtoId, CancellationToken ct);
    Task AtualizarCustosAsync(long produtoId, IReadOnlyDictionary<long, decimal> custoPorItem, CancellationToken ct);
    Task<long> InserirProducaoAsync(long fichaId, long produtoId, DateOnly data, DateOnly? validade, decimal previsto, decimal real, decimal custo, string? observacao, CancellationToken ct);
    Task<Pagina<ProducaoDto>> ListarProducoesAsync(DateOnly? de, DateOnly? ate, long? produtoId, Paginacao pagina, CancellationToken ct);
    Task<IReadOnlyList<ComboItemDto>> ItensComboAsync(long comboId, CancellationToken ct);
    /// <summary>Etapas de todos os combos ativos, para montar o catálogo de uma vez.</summary>
    Task<ILookup<long, ComboItemDto>> CombosAsync(CancellationToken ct);
    Task SubstituirItensComboAsync(long comboId, IReadOnlyList<ComboItemEntrada> itens, CancellationToken ct);
    Task<IReadOnlyList<long>> CombosComProdutosAsync(IReadOnlyCollection<long> produtoIds, CancellationToken ct);
}

public sealed record GrafoFichas(IReadOnlyDictionary<long, Componente> Produtos, IReadOnlyDictionary<long, FichaTecnica> Fichas)
{
    public Composicao Composicao { get; } = new(Produtos, Fichas);

    /// <summary>O que um serviço ou produto gasta em um tipo de veículo.</summary>
    public Resultado<IReadOnlyList<Consumo>> Consumir(long produtoId, decimal quantidade, CategoriaVeiculo? categoria, ExcecaoCategoria? excecao) =>
        excecao?.FichaId is { } propria ? Composicao.Explodir(propria, quantidade)
        : Composicao.Explodir(produtoId, quantidade, Produtos.TryGetValue(produtoId, out var p) ? TabelaPreco.Consumo(p.Tipo, categoria) : 1);
}

/// <summary>Publicado quando o custo de um produto muda; as fichas que o usam são recalculadas.</summary>
public sealed record CustoProdutoAlterado(long ProdutoId) : IEvento;

public sealed class CustoServico(IFichaRepository fichas, IProdutoRepository produtos)
{
    /// <summary>Recalcula fichas e combos que dependem do produto, direta ou indiretamente.</summary>
    public async Task RecalcularDependentesAsync(long produtoId, CancellationToken ct)
    {
        var grafo = await fichas.CarregarGrafoAsync(ct);
        var afetados = Dependentes(grafo, produtoId);
        foreach (var id in afetados)
        {
            var ficha = grafo.Fichas[id];
            var custos = grafo.Composicao.CustearItens(ficha);
            if (!custos.Sucesso) continue;
            await fichas.AtualizarCustosAsync(id, ficha.Itens.Select((item, i) => (item.ProdutoId, Custo: custos.Valor[i]))
                .ToDictionary(x => x.ProdutoId, x => x.Custo), ct);
            // O custo do pré-preparo é o médio das produções reais; só o do serviço vem da ficha.
            if (grafo.Produtos[id].Tipo is TipoProduto.SERVICO or TipoProduto.FICHA)
                await produtos.AtualizarCustoAsync(id, Math.Round(custos.Valor.Sum() / ficha.Rendimento, 6), ct);
        }
        foreach (var combo in await fichas.CombosComProdutosAsync([produtoId, .. afetados], ct)) await RecalcularComboAsync(combo, ct);
    }

    /// <summary>Custo do combo: a opção mais cara de cada etapa, para a margem nunca ser superestimada.</summary>
    public async Task RecalcularComboAsync(long comboId, CancellationToken ct)
    {
        var itens = await fichas.ItensComboAsync(comboId, ct);
        await produtos.AtualizarCustoAsync(comboId, itens.GroupBy(i => i.Etapa).Sum(e => e.Max(i => i.Quantidade * i.PrecoCusto)), ct);
    }

    private static HashSet<long> Dependentes(GrafoFichas grafo, long produtoId)
    {
        var usadoEm = grafo.Fichas.Values.SelectMany(f => f.Itens, (f, i) => (i.ProdutoId, Pai: f.ProdutoId)).ToLookup(x => x.ProdutoId, x => x.Pai);
        var afetados = new HashSet<long>();
        var fila = new Queue<long>([produtoId]);
        while (fila.TryDequeue(out var id))
            foreach (var pai in usadoEm[id])
                if (afetados.Add(pai)) fila.Enqueue(pai);
        return afetados;
    }
}

public sealed class RecalcularCustosConsumidor(CustoServico custos) : INotificationHandler<CustoProdutoAlterado>
{
    public Task Handle(CustoProdutoAlterado evento, CancellationToken ct) => custos.RecalcularDependentesAsync(evento.ProdutoId, ct);
}

public sealed record FichaItemEntrada(long ProdutoId, decimal Quantidade, UnidadeMedida UnidadeMedida, decimal FatorPerda = 1);
public sealed record ComboItemEntrada(int Etapa, string EtapaDescricao, long ProdutoId, decimal Quantidade, decimal ValorAdicional);

public sealed record ListarFichas(string? Busca, TipoProduto? Tipo) : IQuery<IReadOnlyList<FichaResumo>>;
public sealed record ObterFicha(long ProdutoId) : IQuery<FichaDto>;
public sealed record SalvarFicha(long ProdutoId, decimal Rendimento, int? TempoPreparo, string? ModoPreparo, IReadOnlyList<FichaItemEntrada> Itens) : ICommand<long>;
/// <summary>Cria uma ficha com nome, vazia ou copiada de outra, de um serviço ou de uma solução.</summary>
public sealed record CriarFicha(string Nome, long? CopiarDe = null) : ICommand<long>;
public sealed record RenomearFicha(long ProdutoId, string Nome) : ICommand<Nada>;
public sealed record ExcluirFicha(long ProdutoId) : ICommand<Nada>;
/// <summary>Quanto um serviço custa e rende em cada tipo de veículo.</summary>
public sealed record ObterCustosPorTipo(long ProdutoId) : IQuery<IReadOnlyList<CustoPorTipo>>;
public sealed record CustoPorTipo(long CategoriaId, string Categoria, string? Ficha, decimal Preco, int DuracaoMin, decimal Produtos, decimal MaoDeObra)
{
    public decimal Custo => Produtos + MaoDeObra;
    public decimal Sobra => Preco - Custo;
}
public sealed record RegistrarProducao(long ProdutoId, decimal RendimentoPrevisto, decimal RendimentoReal, DateOnly DataProducao, DateOnly? Validade,
    string? Observacao, Guid? ChaveIdempotencia = null) : ICommand<long>, IIdempotente;
public sealed record ListarProducoes(DateOnly? De, DateOnly? Ate, long? ProdutoId, Paginacao Pagina) : IQuery<Pagina<ProducaoDto>>;
public sealed record ObterCombo(long ProdutoId) : IQuery<ComboDto>;
public sealed record SalvarCombo(long ProdutoId, IReadOnlyList<ComboItemEntrada> Itens) : ICommand<Nada>;

public sealed class SalvarFichaValidator : AbstractValidator<SalvarFicha>
{
    public SalvarFichaValidator()
    {
        RuleFor(c => c.Rendimento).GreaterThan(0);
        RuleFor(c => c.TempoPreparo).GreaterThanOrEqualTo(0).When(c => c.TempoPreparo is not null);
        RuleFor(c => c.ModoPreparo).MaximumLength(10_000);
        RuleFor(c => c.Itens).NotEmpty().WithMessage("Adicione ao menos um item à ficha.");
        RuleFor(c => c.Itens).Must(i => i.Select(x => x.ProdutoId).Distinct().Count() == i.Count).When(c => c.Itens is not null)
            .WithMessage("O mesmo produto aparece mais de uma vez. Some as quantidades em uma linha.");
        RuleForEach(c => c.Itens).ChildRules(i =>
        {
            i.RuleFor(x => x.ProdutoId).GreaterThan(0).WithMessage("Selecione o produto do item.");
            i.RuleFor(x => x.Quantidade).GreaterThan(0);
            i.RuleFor(x => x.UnidadeMedida).IsInEnum();
            i.RuleFor(x => x.FatorPerda).InclusiveBetween(1, 100);
        });
    }
}

public sealed class CriarFichaValidator : AbstractValidator<CriarFicha>
{
    public CriarFichaValidator() => RuleFor(c => c.Nome).NotEmpty().Length(2, 80).WithMessage("Dê um nome à ficha, com até 80 letras.");
}

public sealed class RenomearFichaValidator : AbstractValidator<RenomearFicha>
{
    public RenomearFichaValidator() => RuleFor(c => c.Nome).NotEmpty().Length(2, 80).WithMessage("Dê um nome à ficha, com até 80 letras.");
}

public sealed class RegistrarProducaoValidator : AbstractValidator<RegistrarProducao>
{
    public RegistrarProducaoValidator(IRelogio relogio)
    {
        RuleFor(c => c.ProdutoId).GreaterThan(0).WithMessage("Selecione o pré-preparo.");
        RuleFor(c => c.RendimentoPrevisto).GreaterThan(0);
        RuleFor(c => c.RendimentoReal).GreaterThan(0);
        RuleFor(c => c.DataProducao).NotEmpty().Must(d => d <= relogio.Hoje).WithMessage("A data de produção não pode ser futura.");
        RuleFor(c => c.Validade).GreaterThanOrEqualTo(c => c.DataProducao).When(c => c.Validade is not null);
    }
}

public sealed class SalvarComboValidator : AbstractValidator<SalvarCombo>
{
    public SalvarComboValidator()
    {
        RuleFor(c => c.Itens).NotEmpty().WithMessage("Adicione ao menos um item ao combo.");
        RuleFor(c => c.Itens).Must(i => i.Select(x => x.ProdutoId).Distinct().Count() == i.Count).When(c => c.Itens is not null)
            .WithMessage("O mesmo produto aparece mais de uma vez no combo.");
        RuleFor(c => c.Itens).Must(i => i.GroupBy(x => x.Etapa).All(g => g.Select(x => x.EtapaDescricao?.Trim()).Distinct().Count() == 1)).When(c => c.Itens is not null)
            .WithMessage("Itens da mesma etapa devem ter o mesmo nome de etapa.");
        RuleForEach(c => c.Itens).ChildRules(i =>
        {
            i.RuleFor(x => x.Etapa).InclusiveBetween(1, 20);
            i.RuleFor(x => x.EtapaDescricao).NotEmpty().MaximumLength(60);
            i.RuleFor(x => x.ProdutoId).GreaterThan(0).WithMessage("Selecione o produto do item.");
            i.RuleFor(x => x.Quantidade).GreaterThan(0);
            i.RuleFor(x => x.ValorAdicional).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class FichaHandlers(IFichaRepository fichas, IProdutoRepository produtos, IVeiculoRepository veiculos, ICadastroRepository cadastros, EstoqueServico estoque, CustoServico custos, IOutbox outbox) :
    IRequestHandler<ListarFichas, Resultado<IReadOnlyList<FichaResumo>>>,
    IRequestHandler<ObterFicha, Resultado<FichaDto>>,
    IRequestHandler<SalvarFicha, Resultado<long>>,
    IRequestHandler<CriarFicha, Resultado<long>>,
    IRequestHandler<RenomearFicha, Resultado<Nada>>,
    IRequestHandler<ExcluirFicha, Resultado<Nada>>,
    IRequestHandler<ObterCustosPorTipo, Resultado<IReadOnlyList<CustoPorTipo>>>,
    IRequestHandler<RegistrarProducao, Resultado<long>>,
    IRequestHandler<ListarProducoes, Resultado<Pagina<ProducaoDto>>>,
    IRequestHandler<ObterCombo, Resultado<ComboDto>>,
    IRequestHandler<SalvarCombo, Resultado<Nada>>
{
    public async Task<Resultado<IReadOnlyList<FichaResumo>>> Handle(ListarFichas q, CancellationToken ct) =>
        Resultado.De(await fichas.ListarFichasAsync(q.Busca, q.Tipo, ct));

    public async Task<Resultado<FichaDto>> Handle(ObterFicha q, CancellationToken ct) =>
        await fichas.ObterFichaAsync(q.ProdutoId, ct) is { } f ? f : Erro.NaoEncontrado("Ficha técnica");

    /// <summary>RF_F6 e a receita do RF_F5.</summary>
    public async Task<Resultado<long>> Handle(SalvarFicha c, CancellationToken ct)
    {
        // Trava o produto: duas edições simultâneas não geram a mesma versão.
        if (!(await produtos.TravarAsync([c.ProdutoId], ct)).TryGetValue(c.ProdutoId, out var produto)) return Erro.NaoEncontrado("Produto");
        if (!Produto.AceitaFicha(produto.Tipo))
            return Erro.Regra("tipo_sem_ficha", "Só serviços, pré-preparos e fichas com nome têm composição.");

        var ficha = new FichaTecnica(c.ProdutoId, c.Rendimento, [.. c.Itens.Select(i => new ItemFicha(i.ProdutoId, i.Quantidade, i.UnidadeMedida, i.FatorPerda))]);
        var grafo = await fichas.CarregarGrafoAsync(ct);
        if (ficha.Itens.Select(i => grafo.Produtos.GetValueOrDefault(i.ProdutoId)).FirstOrDefault(p => p?.Tipo == TipoProduto.COMBO) is { } combo)
            return Erro.Regra("combo_na_composicao", $"{combo.Descricao} é um combo e não pode compor uma ficha.");
        if (ficha.Itens.Select(i => grafo.Produtos.GetValueOrDefault(i.ProdutoId)).FirstOrDefault(p => p?.Tipo == TipoProduto.FICHA && !grafo.Fichas.ContainsKey(p.Id)) is { } vazia)
            return Erro.Regra("ficha_vazia", $"{vazia.Descricao} ainda não tem produtos.");
        if (grafo.Composicao.FormaCiclo(ficha))
            return Erro.Regra("ficha_ciclica", "Um dos itens já usa este produto na própria composição.");
        var custosItens = grafo.Composicao.CustearItens(ficha);
        if (!custosItens.Sucesso) return custosItens.Erro!;

        var id = await fichas.SalvarFichaAsync(ficha, custosItens.Valor, c.TempoPreparo, c.ModoPreparo, ct);
        if (produto.Tipo is TipoProduto.SERVICO or TipoProduto.FICHA)
            await produtos.AtualizarCustoAsync(c.ProdutoId, Math.Round(custosItens.Valor.Sum() / c.Rendimento, 6), ct);
        await outbox.PublicarAsync(new CustoProdutoAlterado(c.ProdutoId), ct);
        return id;
    }

    public async Task<Resultado<long>> Handle(CriarFicha c, CancellationToken ct)
    {
        if (await fichas.NomeEmUsoAsync(c.Nome, null, ct)) return NomeRepetido;
        FichaDto? origem = null;
        if (c.CopiarDe is { } copiar && (origem = await fichas.ObterFichaAsync(copiar, ct)) is null) return Erro.NaoEncontrado("Ficha a copiar");
        if (origem?.Tipo == TipoProduto.PRE_PREPARO) return Erro.Regra("tipo_invalido", "Copie de um serviço ou de outra ficha. Pré-preparo entra como item.");
        var id = await fichas.CriarFichaAsync(c.Nome.Trim(), ct);
        if (origem is null) return id;
        // Ficha com nome é sempre a conta de um veículo; a receita copiada mantém o rendimento.
        var copia = await Handle(new SalvarFicha(id, origem.Rendimento, null, origem.ModoPreparo, [.. origem.Itens.Select(i => new FichaItemEntrada(i.ProdutoId, i.Quantidade, i.UnidadeMedida, i.FatorPerda))]), ct);
        return copia.Sucesso ? id : copia.Erro!;
    }

    public async Task<Resultado<Nada>> Handle(RenomearFicha c, CancellationToken ct)
    {
        if (await produtos.BuscarAsync(c.ProdutoId, ct) is not { Tipo: TipoProduto.FICHA, Ativo: true }) return Erro.NaoEncontrado("Ficha técnica");
        if (await fichas.NomeEmUsoAsync(c.Nome, c.ProdutoId, ct)) return NomeRepetido;
        await fichas.RenomearAsync(c.ProdutoId, c.Nome.Trim(), ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(ExcluirFicha c, CancellationToken ct)
    {
        if (await produtos.BuscarAsync(c.ProdutoId, ct) is not { Tipo: TipoProduto.FICHA, Ativo: true }) return Erro.NaoEncontrado("Ficha técnica");
        if (await fichas.UsadaEmAsync(c.ProdutoId, ct) is { } onde) return Erro.Regra("ficha_em_uso", $"Esta ficha é usada em {onde}. Troque a ficha lá antes de excluir.");
        await fichas.InativarAsync(c.ProdutoId, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<IReadOnlyList<CustoPorTipo>>> Handle(ObterCustosPorTipo q, CancellationToken ct)
    {
        if (await produtos.BuscarAsync(q.ProdutoId, ct) is not { Tipo: TipoProduto.SERVICO } p) return Erro.NaoEncontrado("Serviço");
        var grafo = await fichas.CarregarGrafoAsync(ct);
        var hora = (await cadastros.ParametrosAsync(ct)).CustoHora;
        var linhas = new List<CustoPorTipo>();
        foreach (var tipo in (await veiculos.CategoriasAsync(ct)).Where(t => t.Ativo))
        {
            var categoria = new CategoriaVeiculo(tipo.Id, tipo.Tipo, tipo.Descricao, tipo.FatorPreco, tipo.FatorConsumo, tipo.FatorTempo);
            var excecao = (await produtos.ExcecoesAsync([p.Id], tipo.Id, ct)).GetValueOrDefault(p.Id);
            var consumos = grafo.Consumir(p.Id, 1, categoria, excecao);
            if (!consumos.Sucesso) return consumos.Erro!;
            var custo = grafo.Composicao.Custear(consumos.Valor);
            if (!custo.Sucesso) return custo.Erro!;
            var minutos = TabelaPreco.Duracao(p.DuracaoMin, categoria, excecao);
            linhas.Add(new CustoPorTipo(tipo.Id, tipo.Descricao, excecao?.FichaId is { } f ? grafo.Produtos[f].Descricao : null, TabelaPreco.Preco(p.Tipo, p.PrecoVenda, categoria, excecao), minutos,
                Math.Round(custo.Valor, 2), Math.Round(hora * minutos / 60, 2)));
        }
        return linhas;
    }

    private static readonly Erro NomeRepetido = Erro.Conflito("nome_em_uso", "Já existe uma ficha com este nome.");

    /// <summary>RF_F5: consome os itens proporcionalmente ao previsto e dá entrada no rendimento real.</summary>
    public async Task<Resultado<long>> Handle(RegistrarProducao c, CancellationToken ct)
    {
        var ficha = await fichas.ObterFichaAsync(c.ProdutoId, ct);
        if (ficha is null) return Erro.Regra("sem_ficha", "Cadastre a ficha do pré-preparo antes de produzir.");
        if (ficha.Tipo != TipoProduto.PRE_PREPARO) return Erro.Regra("tipo_invalido", "Só pré-preparos são produzidos para estoque.");

        var grafo = await fichas.CarregarGrafoAsync(ct);
        var consumos = grafo.Composicao.ExplodirItens(grafo.Fichas[c.ProdutoId], c.RendimentoPrevisto);
        if (!consumos.Sucesso) return consumos.Erro!;

        // Trava insumos e produto final juntos, em ordem de id, antes de qualquer alteração.
        await produtos.TravarAsync([.. consumos.Valor.Select(x => x.ProdutoId), c.ProdutoId], ct);
        // O id da produção é necessário nos movimentos; o custo sai dos saldos já travados.
        var travados = await produtos.TravarAsync(consumos.Valor.Select(x => x.ProdutoId), ct);
        var custo = Math.Round(consumos.Valor.Sum(x => travados.TryGetValue(x.ProdutoId, out var p) ? x.Quantidade * p.PrecoCusto : 0), 4);

        var id = await fichas.InserirProducaoAsync(ficha.Id, c.ProdutoId, c.DataProducao, c.Validade, c.RendimentoPrevisto, c.RendimentoReal, custo, c.Observacao, ct);
        var baixa = await estoque.BaixarAsync(consumos.Valor, OrigemMovimento.PRODUCAO, ct, producaoId: id);
        if (!baixa.Sucesso) return baixa.Erro!;
        var entrada = await estoque.DarEntradaAsync([new Entrada(c.ProdutoId, c.RendimentoReal, custo / c.RendimentoReal)], OrigemMovimento.PRODUCAO, ct, producaoId: id);
        return entrada.Sucesso ? id : entrada.Erro!;
    }

    public async Task<Resultado<Pagina<ProducaoDto>>> Handle(ListarProducoes q, CancellationToken ct) =>
        await fichas.ListarProducoesAsync(q.De, q.Ate, q.ProdutoId, q.Pagina, ct);

    public async Task<Resultado<ComboDto>> Handle(ObterCombo q, CancellationToken ct)
    {
        var produto = await produtos.BuscarAsync(q.ProdutoId, ct);
        if (produto is not { Tipo: TipoProduto.COMBO }) return Erro.NaoEncontrado("Combo");
        return new ComboDto(produto.Id, produto.Descricao, produto.PrecoVenda, produto.PrecoCusto, await fichas.ItensComboAsync(q.ProdutoId, ct));
    }

    /// <summary>RF_F7.</summary>
    public async Task<Resultado<Nada>> Handle(SalvarCombo c, CancellationToken ct)
    {
        var produto = await produtos.BuscarAsync(c.ProdutoId, ct);
        if (produto is null) return Erro.NaoEncontrado("Combo");
        if (produto.Tipo != TipoProduto.COMBO) return Erro.Regra("tipo_invalido", "Só produtos do tipo combo têm etapas.");
        foreach (var item in c.Itens)
        {
            var componente = await produtos.BuscarAsync(item.ProdutoId, ct);
            if (componente is null) return Erro.NaoEncontrado("Produto do combo");
            if (componente.Tipo == TipoProduto.FICHA) return Erro.Regra("tipo_invalido", "Use a ficha em um serviço e ponha o serviço no combo.");
            if (componente.Tipo == TipoProduto.COMBO) return Erro.Regra("combo_na_composicao", "Um combo não pode conter outro combo.");
        }
        await fichas.SubstituirItensComboAsync(c.ProdutoId, c.Itens, ct);
        await custos.RecalcularComboAsync(c.ProdutoId, ct);
        return Nada.Valor;
    }
}
