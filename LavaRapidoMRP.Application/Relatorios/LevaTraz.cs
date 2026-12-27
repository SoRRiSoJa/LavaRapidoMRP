namespace LavaRapidoMRP.Application.Relatorios;

/// <summary>Indicadores das corridas de leva-e-traz de um período. Prazo e tempo contam só o que foi concluído.</summary>
public class IndicadoresLevaTraz
{
    public int Concluidas { get; init; }
    public int NoPrazo { get; init; }
    public int DePrimeira { get; init; }
    public int Canceladas { get; init; }
    /// <summary>Saídas que deram errado, somando todas as tentativas.</summary>
    public int Falhas { get; init; }
    public decimal Km { get; init; }
    public decimal Taxas { get; init; }
    public decimal Repasses { get; init; }
    public decimal CustoRodagem { get; init; }
    public decimal? Minutos { get; init; }

    public decimal Custo => Repasses + CustoRodagem;
    public decimal Resultado => Taxas - Custo;
    public decimal? PctNoPrazo => Pct(NoPrazo, Concluidas);
    /// <summary>Saiu uma vez só e deu certo.</summary>
    public decimal? PctDePrimeira => Pct(DePrimeira, Concluidas);
    public decimal? PctCanceladas => Pct(Canceladas, Concluidas + Canceladas);
    public decimal? CustoPorCorrida => Concluidas > 0 ? Custo / Concluidas : null;
    public decimal? CustoPorKm => Km > 0 ? Custo / Km : null;
    public decimal? TaxaMedia => Concluidas > 0 ? Taxas / Concluidas : null;

    protected static decimal? Pct(decimal parte, decimal todo) => todo > 0 ? parte * 100 / todo : null;
}

public sealed class ResumoLevaTraz : IndicadoresLevaTraz
{
    /// <summary>Atendimentos do período com ao menos uma corrida, e o que faturaram.</summary>
    public int Atendimentos { get; init; }
    public decimal Faturamento { get; init; }
    public int AtendimentosDaCasa { get; init; }
    public decimal? Participacao => Pct(Atendimentos, AtendimentosDaCasa);
    public decimal? TicketMedio => Atendimentos > 0 ? Faturamento / Atendimentos : null;
}

/// <summary>Os mesmos indicadores por entregador, tipo de corrida, distância ou bairro.</summary>
public sealed class LinhaLevaTraz : IndicadoresLevaTraz { public string Nome { get; init; } = ""; }
public sealed class MotivoCorrida { public string Motivo { get; init; } = ""; public int Quantidade { get; init; } }

public sealed record RelatorioLevaTrazDto(ResumoLevaTraz Resumo, IReadOnlyList<LinhaLevaTraz> Entregadores, IReadOnlyList<LinhaLevaTraz> Tipos, IReadOnlyList<LinhaLevaTraz> Distancias,
    IReadOnlyList<LinhaLevaTraz> Bairros, IReadOnlyList<MotivoCorrida> Motivos);

/// <summary>Bloco da tela Hoje: o que acontece agora e o resultado do período.</summary>
public sealed class LevaTrazPainel : IndicadoresLevaTraz
{
    public int Pendentes { get; init; }
    public int EmRota { get; init; }
    public int Atrasadas { get; init; }
    public int ComFalha { get; init; }
}

public sealed record RelatorioLevaTraz(DateOnly De, DateOnly Ate) : IQuery<RelatorioLevaTrazDto>, IPeriodo;
public sealed class RelatorioLevaTrazValidator : PeriodoValidator<RelatorioLevaTraz>;

public interface IIndicadoresLevaTrazRepository
{
    Task<RelatorioLevaTrazDto> RelatorioAsync(DateOnly de, DateOnly ate, CancellationToken ct);
    /// <summary>Nulo enquanto a casa não registrar nenhuma corrida.</summary>
    Task<LevaTrazPainel?> PainelAsync(DateOnly de, DateOnly ate, CancellationToken ct);
}

public sealed class RelatorioLevaTrazHandler(IIndicadoresLevaTrazRepository indicadores) : IRequestHandler<RelatorioLevaTraz, Resultado<RelatorioLevaTrazDto>>
{
    public async Task<Resultado<RelatorioLevaTrazDto>> Handle(RelatorioLevaTraz q, CancellationToken ct) => await indicadores.RelatorioAsync(q.De, q.Ate, ct);
}
