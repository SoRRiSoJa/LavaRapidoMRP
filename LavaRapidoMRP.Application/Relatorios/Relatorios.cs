namespace LavaRapidoMRP.Application.Relatorios;

public enum OrdemRanking { QUANTIDADE, FATURAMENTO, MARGEM }

public sealed class RankingProduto
{
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public string Grupo { get; init; } = "";
    public string Categoria { get; init; } = "";
    public decimal Quantidade { get; init; }
    public int Vendas { get; init; }
    public decimal Faturamento { get; init; }
    public decimal Custo { get; init; }
    public decimal Lucro => Faturamento - Custo;
    public decimal Margem => Faturamento > 0 ? Lucro / Faturamento * 100 : 0;
}

public sealed class FluxoDia
{
    public DateOnly Dia { get; init; }
    public decimal Entradas { get; init; }
    public decimal Saidas { get; init; }
    public decimal EntradasPrevistas { get; init; }
    public decimal SaidasPrevistas { get; init; }
}

public sealed record FluxoCaixa(decimal SaldoAnterior, IReadOnlyList<FluxoDia> Dias);

public sealed class FaturamentoDia
{
    public DateOnly Dia { get; init; }
    public int Vendas { get; init; }
    /// <summary>Vendas com veículo atendido; as demais são só de mercadoria.</summary>
    public int Carros { get; init; }
    public decimal Faturamento { get; init; }
    public decimal Custo { get; init; }
    public decimal TaxasLevaTraz { get; init; }
}

/// <summary>Atendimentos por categoria de veículo, com o tempo de trabalho previsto e o medido.</summary>
public sealed class CategoriaAtendida
{
    public string Categoria { get; init; } = "";
    public TipoVeiculo Tipo { get; init; }
    public int Atendimentos { get; init; }
    public int Veiculos { get; init; }
    public decimal Faturamento { get; init; }
    public decimal Custo { get; init; }
    public decimal? MinutosPrevistos { get; init; }
    public decimal? MinutosReais { get; init; }
    public decimal Ticket => Atendimentos > 0 ? Faturamento / Atendimentos : 0;
    /// <summary>Faturamento por hora de box ocupado.</summary>
    public decimal? PorHora => MinutosReais > 0 ? Ticket * 60 / MinutosReais : null;
}

public sealed class RegiaoClientes
{
    public string Uf { get; init; } = "";
    public string Cidade { get; init; } = "";
    public string Bairro { get; init; } = "";
    public int Clientes { get; init; }
    public int Vendas { get; init; }
    public decimal Faturamento { get; init; }
}

public interface IRelatorioRepository
{
    Task<IReadOnlyList<RankingProduto>> RankingAsync(DateOnly de, DateOnly ate, OrdemRanking ordem, int limite, CancellationToken ct);
    Task<FluxoCaixa> FluxoAsync(DateOnly de, DateOnly ate, long? contaId, CancellationToken ct);
    Task<IReadOnlyList<FaturamentoDia>> FaturamentoAsync(DateOnly de, DateOnly ate, CancellationToken ct);
    Task<IReadOnlyList<RegiaoClientes>> MapaClientesAsync(DateOnly de, DateOnly ate, CancellationToken ct);
    Task<IReadOnlyList<CategoriaAtendida>> VeiculosAsync(DateOnly de, DateOnly ate, CancellationToken ct);
}

public interface IPeriodo
{
    DateOnly De { get; }
    DateOnly Ate { get; }
}

public sealed record RelatorioRanking(DateOnly De, DateOnly Ate, OrdemRanking Ordem = OrdemRanking.QUANTIDADE, int Limite = 50) : IQuery<IReadOnlyList<RankingProduto>>, IPeriodo;
public sealed record RelatorioFluxoCaixa(DateOnly De, DateOnly Ate, long? ContaCorrenteId = null) : IQuery<FluxoCaixa>, IPeriodo;
public sealed record RelatorioFaturamento(DateOnly De, DateOnly Ate) : IQuery<IReadOnlyList<FaturamentoDia>>, IPeriodo;
public sealed record RelatorioMapaClientes(DateOnly De, DateOnly Ate) : IQuery<IReadOnlyList<RegiaoClientes>>, IPeriodo;

public sealed record RelatorioVeiculos(DateOnly De, DateOnly Ate) : IQuery<IReadOnlyList<CategoriaAtendida>>, IPeriodo;

public abstract class PeriodoValidator<T> : AbstractValidator<T> where T : IPeriodo
{
    protected PeriodoValidator()
    {
        RuleFor(q => q.Ate).GreaterThanOrEqualTo(q => q.De).WithMessage("A data final deve ser igual ou posterior à inicial.");
        RuleFor(q => q).Must(q => q.Ate.DayNumber - q.De.DayNumber <= 366).WithName("Periodo").WithMessage("O período máximo é de um ano.");
    }
}

public sealed class RelatorioRankingValidator : PeriodoValidator<RelatorioRanking>;
public sealed class RelatorioFluxoCaixaValidator : PeriodoValidator<RelatorioFluxoCaixa>;
public sealed class RelatorioFaturamentoValidator : PeriodoValidator<RelatorioFaturamento>;
public sealed class RelatorioMapaClientesValidator : PeriodoValidator<RelatorioMapaClientes>;

public sealed class RelatorioVeiculosValidator : PeriodoValidator<RelatorioVeiculos>;

public sealed class RelatorioHandlers(IRelatorioRepository relatorios) :
    IRequestHandler<RelatorioRanking, Resultado<IReadOnlyList<RankingProduto>>>,
    IRequestHandler<RelatorioFluxoCaixa, Resultado<FluxoCaixa>>,
    IRequestHandler<RelatorioFaturamento, Resultado<IReadOnlyList<FaturamentoDia>>>,
    IRequestHandler<RelatorioMapaClientes, Resultado<IReadOnlyList<RegiaoClientes>>>,
    IRequestHandler<RelatorioVeiculos, Resultado<IReadOnlyList<CategoriaAtendida>>>
{
    public async Task<Resultado<IReadOnlyList<RankingProduto>>> Handle(RelatorioRanking q, CancellationToken ct) =>
        Resultado.De(await relatorios.RankingAsync(q.De, q.Ate, q.Ordem, Math.Clamp(q.Limite, 1, 500), ct));

    public async Task<Resultado<FluxoCaixa>> Handle(RelatorioFluxoCaixa q, CancellationToken ct) => await relatorios.FluxoAsync(q.De, q.Ate, q.ContaCorrenteId, ct);

    public async Task<Resultado<IReadOnlyList<FaturamentoDia>>> Handle(RelatorioFaturamento q, CancellationToken ct) =>
        Resultado.De(await relatorios.FaturamentoAsync(q.De, q.Ate, ct));

    public async Task<Resultado<IReadOnlyList<RegiaoClientes>>> Handle(RelatorioMapaClientes q, CancellationToken ct) =>
        Resultado.De(await relatorios.MapaClientesAsync(q.De, q.Ate, ct));

    public async Task<Resultado<IReadOnlyList<CategoriaAtendida>>> Handle(RelatorioVeiculos q, CancellationToken ct) =>
        Resultado.De(await relatorios.VeiculosAsync(q.De, q.Ate, ct));
}
