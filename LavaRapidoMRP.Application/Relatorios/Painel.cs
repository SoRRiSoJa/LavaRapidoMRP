using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Caixas;
using LavaRapidoMRP.Domain.Fichas;

namespace LavaRapidoMRP.Application.Relatorios;

public enum PeriodoPainel { HOJE, SETE_DIAS, QUATRO_SEMANAS }

/// <summary>
/// Recorte de datas do painel. A comparação recua sempre semanas inteiras e para na mesma hora de agora:
/// uma sexta às 15h se compara com sextas às 15h, e não com dias completos.
/// </summary>
/// <param name="Passo">Dias entre uma janela e a anterior.</param>
/// <param name="Anteriores">Quantas janelas anteriores entram na comparação.</param>
public sealed record RecortePainel(DateOnly Inicio, DateOnly Hoje, int Passo, int Anteriores)
{
    public int Dias => Hoje.DayNumber - Inicio.DayNumber + 1;

    public static RecortePainel De(PeriodoPainel periodo, DateOnly hoje) => periodo switch
    {
        PeriodoPainel.SETE_DIAS => new(hoje.AddDays(-6), hoje, 7, 1),
        PeriodoPainel.QUATRO_SEMANAS => new(hoje.AddDays(-27), hoje, 28, 1),
        _ => new(hoje, hoje, 7, 4)
    };
}

/// <summary>Vendas de uma janela de datas. Na comparação do dia, é a média das janelas anteriores; por isso as contagens são decimais.</summary>
public sealed class VendasPainel
{
    /// <summary>0 é a janela atual; 1 em diante, as anteriores.</summary>
    public int Recuo { get; init; }
    public decimal Faturamento { get; init; }
    /// <summary>Até o fim do último dia, e não só até a hora atual.</summary>
    public decimal FaturamentoInteiro { get; init; }
    public decimal Vendas { get; init; }
    /// <summary>Vendas com veículo. As demais são só de mercadoria.</summary>
    public decimal Carros { get; init; }
    public decimal FaturamentoCarros { get; init; }
    public decimal Custo { get; init; }
    /// <summary>Somas em minutos, só dos carros que passaram pelo box.</summary>
    public decimal MinutosEspera { get; init; }
    public decimal MinutosServico { get; init; }
    public decimal MinutosPrevistos { get; init; }
    public decimal MinutosLoja { get; init; }
    public decimal CarrosMedidos { get; init; }
    public decimal FaturamentoMedido { get; init; }
    public decimal Dias { get; init; }
    public decimal DiasInteiro { get; init; }
    public decimal TaxasLevaTraz { get; init; }
    public decimal Cancelado { get; init; }
    public decimal ItensCancelados { get; init; }
    /// <summary>O histórico alcança o começo da janela. Sem isso, um mês com dois dias de dados pareceria um mês ruim.</summary>
    public bool Coberta { get; init; }

    /// <summary>Faturamento sem a taxa do leva-e-traz, que paga a corrida e distorceria o peso dos insumos.</summary>
    public decimal Produtos => Faturamento - TaxasLevaTraz;
    public decimal? TicketPorCarro => Dividir(FaturamentoCarros, Carros);
    public decimal? CarrosPorDia => Dividir(Carros, Dias);
    public decimal? PctInsumos => Dividir(Custo * 100, Produtos);
    public decimal? Espera => Dividir(MinutosEspera, CarrosMedidos);
    public decimal? TempoServico => Dividir(MinutosServico, CarrosMedidos);
    public decimal? Permanencia => Dividir(MinutosLoja, CarrosMedidos);
    /// <summary>Tempo medido sobre o previsto: 120 quer dizer 20% mais demorado que o planejado.</summary>
    public decimal? Ritmo => Dividir(MinutosServico * 100, MinutosPrevistos);
    public decimal? PorHoraDeBox => Dividir(FaturamentoMedido * 60, MinutosServico);
    /// <summary>Parte do valor lançado que foi cancelada.</summary>
    public decimal? TaxaCancelamento => Dividir(Cancelado * 100, Faturamento + Cancelado);

    /// <summary>Média das janelas em que a casa funcionou. Nulo sem histórico suficiente.</summary>
    public static VendasPainel? Media(IEnumerable<VendasPainel> janelas)
    {
        var com = janelas.Where(j => j.Coberta && j.FaturamentoInteiro > 0).ToList();
        if (com.Count == 0) return null;
        return new VendasPainel
        {
            Recuo = 1, Coberta = true, Faturamento = com.Average(j => j.Faturamento), FaturamentoInteiro = com.Average(j => j.FaturamentoInteiro), Vendas = com.Average(j => j.Vendas),
            Carros = com.Average(j => j.Carros), FaturamentoCarros = com.Average(j => j.FaturamentoCarros), Custo = com.Average(j => j.Custo), MinutosEspera = com.Average(j => j.MinutosEspera),
            MinutosServico = com.Average(j => j.MinutosServico), MinutosPrevistos = com.Average(j => j.MinutosPrevistos), MinutosLoja = com.Average(j => j.MinutosLoja),
            CarrosMedidos = com.Average(j => j.CarrosMedidos), FaturamentoMedido = com.Average(j => j.FaturamentoMedido), Dias = com.Average(j => j.Dias), DiasInteiro = com.Average(j => j.DiasInteiro),
            TaxasLevaTraz = com.Average(j => j.TaxasLevaTraz), Cancelado = com.Average(j => j.Cancelado), ItensCancelados = com.Average(j => j.ItensCancelados)
        };
    }

    private static decimal? Dividir(decimal a, decimal b) => b > 0 ? a / b : null;
}

/// <summary>Faturamento da hora em que a venda fechou. Fora do dia de hoje, é a média por dia de funcionamento.</summary>
public sealed class HoraPainel
{
    public int Hora { get; init; }
    public decimal Atual { get; init; }
    public decimal Anterior { get; init; }
}

/// <summary>Média de carros que chegaram em cada hora, por dia da semana (1 é segunda).</summary>
public sealed class ChegadaPainel
{
    public int Dia { get; init; }
    public int Hora { get; init; }
    public decimal Carros { get; init; }
}

/// <summary>A garagem agora.</summary>
public sealed class GaragemPainel
{
    public int Boxes { get; init; }
    public int Ocupados { get; init; }
    public int NaFila { get; init; }
    public int Prontos { get; init; }
    /// <summary>Passaram da hora prometida e ainda não estão prontos.</summary>
    public int Atrasados { get; init; }
    public decimal EmAberto { get; init; }
    /// <summary>Carro já entregue e não pago.</summary>
    public decimal Fiado { get; init; }
}

/// <summary>Agendamentos cujo horário caiu no período.</summary>
public sealed class AgendaPainel
{
    public int Total { get; init; }
    public int Compareceram { get; init; }
    public int Faltas { get; init; }
    public int Cancelados { get; init; }
    public int AindaHoje { get; init; }
    public decimal? PctFaltas => Compareceram + Faltas > 0 ? Faltas * 100m / (Compareceram + Faltas) : null;
}

/// <summary>Quanto do expediente de cada dia já está comprometido.</summary>
public sealed record DiaOcupacao(DateOnly Dia, bool Aberto, decimal Pct);

public sealed class PagamentoPainel
{
    public TipoMeioPagamento Tipo { get; init; }
    public decimal Total { get; init; }
    public decimal Taxas { get; init; }
}

public sealed class TurnosPainel
{
    public int Fechados { get; init; }
    public decimal Diferenca { get; init; }
    public int AConferir { get; init; }
}

public sealed record CaixaPainel(DateTime? AbertoEm, string? Usuario, decimal DinheiroEsperado, TurnosPainel Turnos);

public sealed class ClientesPainel
{
    public int Clientes { get; init; }
    /// <summary>Clientes do período que já tinham vindo antes.</summary>
    public int Voltaram { get; init; }
    public int Novos => Clientes - Voltaram;
    public decimal? PctVoltaram => Clientes > 0 ? Voltaram * 100m / Clientes : null;
}

/// <summary>Cliente de costume que passou do intervalo habitual dele.</summary>
public sealed class ClienteSumido
{
    public long Id { get; init; }
    public string Nome { get; init; } = "";
    public string? Celular { get; init; }
    public string? Veiculo { get; init; }
    public int DiasSemVir { get; init; }
    /// <summary>Intervalo médio entre as visitas.</summary>
    public int Costume { get; init; }
}

public sealed class PreparadosPainel
{
    public decimal InsumosAlvo { get; init; }
    /// <summary>Só serviços e combos: a meta não serve para revenda, como aromatizantes.</summary>
    public int AcimaDaMeta { get; init; }
    public int SemVenda { get; init; }
    public int Producoes { get; init; }
    public decimal CustoProduzido { get; init; }
    /// <summary>Rendimento real ÷ previsto, em porcentagem.</summary>
    public decimal? Rendimento { get; init; }
    /// <summary>Produções com saldo que vencem em até 3 dias ou já venceram.</summary>
    public int Vencendo { get; init; }
}

public sealed class EstoquePainel
{
    public decimal Valor { get; init; }
    public decimal ConsumoPorDia { get; init; }
    public decimal Perdas { get; init; }
    public int AbaixoMinimo { get; init; }
    public decimal? DiasCobertura => ConsumoPorDia > 0 ? Valor / ConsumoPorDia : null;
}

public sealed class ReposicaoPainel
{
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public UnidadeMedida Unidade { get; init; }
    public decimal Saldo { get; init; }
    public decimal Minimo { get; init; }
    /// <summary>No ritmo de consumo dos últimos 28 dias. Nulo quando não houve consumo.</summary>
    public decimal? DiasRestantes { get; init; }
}

public sealed class FinanceiroPainel
{
    public decimal Saldo { get; init; }
    public decimal PagarVencido { get; init; }
    public decimal PagarSeteDias { get; init; }
    public decimal ReceberVencido { get; init; }
    public decimal ReceberSeteDias { get; init; }
    public int NotasPendentes { get; init; }
    /// <summary>Saldo depois de tudo o que vence até o sétimo dia. O que está vencido a receber fica de fora, porque pode não entrar.</summary>
    public decimal Previsto => Saldo - PagarVencido - PagarSeteDias + ReceberSeteDias;
}

public sealed record ItemMatriz(string Produto, decimal Quantidade, decimal MargemUnitaria, ClasseServico Classe);

public sealed record Painel(PeriodoPainel Periodo, DateTime GeradoEm, VendasPainel Vendas, VendasPainel? Comparacao, IReadOnlyList<HoraPainel> Horas, IReadOnlyList<FaturamentoDia> Dias,
    IReadOnlyList<ChegadaPainel> Chegadas, IReadOnlyList<RankingProduto> MaisVendidos, IReadOnlyList<ItemMatriz> Servicos, IReadOnlyList<CategoriaAtendida> Veiculos, GaragemPainel Garagem,
    AgendaPainel Agenda, IReadOnlyList<DiaOcupacao> Ocupacao, CaixaPainel Caixa, IReadOnlyList<PagamentoPainel> Pagamentos, ClientesPainel Clientes, IReadOnlyList<ClienteSumido> Sumidos,
    PreparadosPainel Preparados, EstoquePainel Estoque, IReadOnlyList<ReposicaoPainel> Reposicao, FinanceiroPainel Financeiro, LevaTrazPainel? LevaTraz = null);

public interface IPainelRepository
{
    Task<IReadOnlyList<VendasPainel>> VendasAsync(RecortePainel r, CancellationToken ct);
    /// <summary>Somas por hora, ainda sem dividir pelos dias.</summary>
    Task<IReadOnlyList<HoraPainel>> HorasAsync(RecortePainel r, CancellationToken ct);
    Task<IReadOnlyList<ChegadaPainel>> ChegadasAsync(DateOnly hoje, CancellationToken ct);
    Task<GaragemPainel> GaragemAsync(CancellationToken ct);
    Task<AgendaPainel> AgendaAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct);
    Task<IReadOnlyList<PagamentoPainel>> PagamentosAsync(DateOnly inicio, CancellationToken ct);
    Task<TurnosPainel> TurnosAsync(DateOnly inicio, CancellationToken ct);
    Task<ClientesPainel> ClientesAsync(DateOnly inicio, CancellationToken ct);
    Task<IReadOnlyList<ClienteSumido>> SumidosAsync(DateOnly hoje, int limite, CancellationToken ct);
    Task<PreparadosPainel> PreparadosAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct);
    Task<EstoquePainel> EstoqueAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct);
    Task<IReadOnlyList<ReposicaoPainel>> ReposicaoAsync(DateOnly hoje, int limite, CancellationToken ct);
    Task<FinanceiroPainel> FinanceiroAsync(DateOnly hoje, CancellationToken ct);
}

public sealed record ObterPainel(PeriodoPainel Periodo = PeriodoPainel.HOJE) : IQuery<Painel>;

public sealed class ObterPainelValidator : AbstractValidator<ObterPainel>
{
    public ObterPainelValidator() => RuleFor(q => q.Periodo).IsInEnum();
}

/// <summary>RF_S9.</summary>
public sealed class PainelHandler(IPainelRepository painel, IRelatorioRepository relatorios, ICaixaRepository caixas, IIndicadoresLevaTrazRepository levaTraz, AgendaServico agenda, IRelogio relogio)
    : IRequestHandler<ObterPainel, Resultado<Painel>>
{
    public async Task<Resultado<Painel>> Handle(ObterPainel q, CancellationToken ct)
    {
        var hoje = relogio.Hoje;
        var r = RecortePainel.De(q.Periodo, hoje);
        var janelas = await painel.VendasAsync(r, ct);
        var atual = janelas.Single(j => j.Recuo == 0);
        var anteriores = janelas.Where(j => j.Recuo > 0).ToList();
        var comparacao = VendasPainel.Media(anteriores);

        // Hoje mostra o valor cheio de cada hora; períodos maiores, a média por dia de funcionamento.
        var diasAtual = q.Periodo == PeriodoPainel.HOJE ? 1 : Math.Max(atual.Dias, 1);
        var diasAnterior = Math.Max(anteriores.Sum(j => j.DiasInteiro), 1);
        var horas = (await painel.HorasAsync(r, ct)).Select(h => new HoraPainel { Hora = h.Hora, Atual = h.Atual / diasAtual, Anterior = comparacao is null ? 0 : h.Anterior / diasAnterior }).ToList();

        // A matriz usa sempre quatro semanas: com um dia de vendas, a classificação seria ruído.
        var ranking = await relatorios.RankingAsync(hoje.AddDays(-27), hoje, OrdemRanking.FATURAMENTO, 500, ct);
        var classes = MatrizServicos.Classificar([.. ranking.Select(p => new DesempenhoProduto(p.Categoria, p.Quantidade, p.Faturamento, p.Custo))]);
        var matriz = ranking.Select((p, i) => new ItemMatriz(p.Produto, p.Quantidade, p.Lucro / p.Quantidade, classes[i])).ToList();

        var aberto = await caixas.IdAbertoAsync(ct) is { } id ? await caixas.ObterAsync(id, ct) : null;
        var caixa = new CaixaPainel(aberto?.Caixa.AbertoEm, aberto?.Caixa.Usuario, aberto?.DinheiroEsperado ?? 0, await painel.TurnosAsync(r.Inicio, ct));

        // Hoje e os seis dias seguintes: é onde ainda dá para encaixar alguém.
        var (calendario, _) = await agenda.CalendarioAsync(ct);
        var ocupados = await agenda.OcupacoesAsync(hoje, hoje.AddDays(6), null, ct);
        var ocupacao = Enumerable.Range(0, 7).Select(n => hoje.AddDays(n)).Select(d => new DiaOcupacao(d, calendario.ExpedienteEm(d) is not null, calendario.PercentualOcupado(d, ocupados))).ToList();

        return new Painel(q.Periodo, relogio.Agora.UtcDateTime, atual, comparacao, horas,
            await relatorios.FaturamentoAsync(hoje.AddDays(q.Periodo == PeriodoPainel.QUATRO_SEMANAS ? -27 : -13), hoje, ct),
            await painel.ChegadasAsync(hoje, ct), await relatorios.RankingAsync(r.Inicio, hoje, OrdemRanking.FATURAMENTO, 6, ct), matriz, await relatorios.VeiculosAsync(r.Inicio, hoje, ct),
            await painel.GaragemAsync(ct), await painel.AgendaAsync(r.Inicio, hoje, ct), ocupacao, caixa, await painel.PagamentosAsync(r.Inicio, ct), await painel.ClientesAsync(r.Inicio, ct),
            await painel.SumidosAsync(hoje, 5, ct), await painel.PreparadosAsync(r.Inicio, hoje, ct), await painel.EstoqueAsync(r.Inicio, hoje, ct), await painel.ReposicaoAsync(hoje, 5, ct),
            await painel.FinanceiroAsync(hoje, ct), await levaTraz.PainelAsync(r.Inicio, hoje, ct));
    }
}
