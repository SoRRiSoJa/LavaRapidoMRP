using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Domain.Indicadores;

namespace LavaRapidoMRP.Application.Relatorios;

/// <summary>O que aconteceu em um mês, ainda sem julgamento.</summary>
public sealed class MesBsc
{
    public DateOnly Mes { get; init; }
    public decimal Faturamento { get; init; }
    public decimal CustoProdutos { get; init; }
    public decimal Taxas { get; init; }
    public decimal Contas { get; init; }
    public int Carros { get; init; }
    public decimal FaturamentoCarros { get; init; }
    public int ComHora { get; init; }
    public int NoPrazo { get; init; }
    public int Medidos { get; init; }
    public decimal MinutosEspera { get; init; }
    public decimal MinutosServico { get; init; }
    public decimal MinutosPrevistos { get; init; }
    public int Agendados { get; init; }
    public int ComExtra { get; init; }
    public int Servicos { get; init; }
    public int ServicosComCusto { get; init; }
    public int ClientesNovos { get; init; }
    public int ClientesObservados { get; init; }
    public int ClientesQueVoltaram { get; init; }
    /// <summary>A casa já usava o sistema no começo do mês.</summary>
    public bool Inteiro { get; init; }

    /// <summary>O valor do indicador, ou nulo quando não há casos bastantes para dizer algo.</summary>
    public decimal? Valor(Indicador i) => i switch
    {
        Indicador.FATURAMENTO => Faturamento > 0 ? Faturamento : null,
        Indicador.CONTAS_COBERTAS => Contas > 0 ? (Faturamento - CustoProdutos - Taxas) / Contas * 100 : null,
        Indicador.TICKET => Media(FaturamentoCarros, Carros, Carros),
        Indicador.RETORNO => Media(ClientesQueVoltaram * 100, ClientesObservados, ClientesObservados),
        Indicador.CLIENTES_NOVOS => Carros > 0 ? ClientesNovos : null,
        Indicador.NO_PRAZO => Media(NoPrazo * 100, ComHora, ComHora),
        Indicador.GASTO_PRODUTOS => CustoProdutos > 0 ? Media(CustoProdutos * 100, Faturamento, Carros) : null,
        Indicador.TEMPO_BOX => Media(MinutosServico * 100, MinutosPrevistos, Medidos),
        Indicador.ESPERA => Media(MinutosEspera, Medidos, Medidos),
        Indicador.CUSTO_CONHECIDO => Media(ServicosComCusto * 100, Servicos, Servicos),
        Indicador.AGENDADOS => Media(Agendados * 100, Carros, Carros),
        Indicador.EXTRAS => Media(ComExtra * 100, Carros, Carros),
        _ => null
    };

    private static decimal? Media(decimal parte, decimal todo, int casos) => casos >= Bsc.MinimoDeCasos && todo > 0 ? parte / todo : null;
}

public sealed record PontoBsc(DateOnly Mes, decimal? Valor);
public sealed record ItemBsc(Indicador Indicador, Perspectiva Perspectiva, bool MenorMelhor, bool Acumula, decimal? Valor, decimal? Meta, decimal? Sugestao, AvaliacaoMeta Avaliacao, IReadOnlyList<PontoBsc> Historico);
/// <param name="Inicio">Primeiro mês com vendas; nulo em uma casa que ainda não vendeu.</param>
public sealed record PainelBsc(DateOnly Mes, bool EmAndamento, int DiasAbertos, int DiasPassados, DateOnly? Inicio, IReadOnlyList<ItemBsc> Itens, IReadOnlyList<Indicador> PorOndeComecar);
public sealed record MetaIndicador(Indicador Indicador, decimal? Valor);

public interface IBscRepository
{
    /// <summary>O mês pedido e os anteriores, do mais antigo para o mais novo.</summary>
    Task<IReadOnlyList<MesBsc>> MesesAsync(DateOnly mes, int quantos, DateOnly hoje, CancellationToken ct);
    Task<DateOnly?> InicioAsync(CancellationToken ct);
    Task<IReadOnlyList<MetaIndicador>> MetasAsync(CancellationToken ct);
    /// <summary>Valor nulo retira a meta.</summary>
    Task SalvarMetasAsync(IReadOnlyList<MetaIndicador> metas, CancellationToken ct);
    /// <summary>A meta de gasto com produtos é a mesma usada nas fichas e no Hoje.</summary>
    Task SalvarInsumosAlvoAsync(decimal valor, CancellationToken ct);
}

/// <param name="Mes">Qualquer dia do mês; nulo é o mês atual.</param>
public sealed record ObterBsc(DateOnly? Mes = null) : IQuery<PainelBsc>;
public sealed record SalvarMetas(IReadOnlyList<MetaIndicador> Metas) : ICommand<Nada>;

public sealed class SalvarMetasValidator : AbstractValidator<SalvarMetas>
{
    public SalvarMetasValidator()
    {
        RuleFor(c => c.Metas).NotEmpty().Must(m => m.Select(x => x.Indicador).Distinct().Count() == m.Count).WithMessage("Cada indicador tem uma meta só.");
        RuleForEach(c => c.Metas).ChildRules(m =>
        {
            m.RuleFor(x => x.Indicador).IsInEnum();
            m.RuleFor(x => x.Valor).GreaterThan(0).LessThanOrEqualTo(10_000_000).WithMessage("A meta deve ser maior que zero. Para não ter meta, deixe em branco.");
            m.RuleFor(x => x.Valor).LessThanOrEqualTo(100).When(x => Enum.IsDefined(x.Indicador) && Bsc.De(x.Indicador).Porcentagem).WithMessage("Esta meta não passa de 100%.");
            m.RuleFor(x => x.Valor).NotNull().InclusiveBetween(1, 99).When(x => x.Indicador == Indicador.GASTO_PRODUTOS).WithMessage("O gasto com produtos precisa de uma meta entre 1% e 99%.");
        });
    }
}

/// <summary>RF_S13.</summary>
public sealed class BscHandlers(IBscRepository bsc, ICadastroRepository cadastros, AgendaServico agenda, IRelogio relogio) :
    IRequestHandler<ObterBsc, Resultado<PainelBsc>>,
    IRequestHandler<SalvarMetas, Resultado<Nada>>
{
    private const int MesesDeHistorico = 6;

    public async Task<Resultado<PainelBsc>> Handle(ObterBsc q, CancellationToken ct)
    {
        var hoje = relogio.Hoje;
        var atual = new DateOnly(hoje.Year, hoje.Month, 1);
        var pedido = q.Mes ?? atual;
        var mes = new DateOnly(pedido.Year, pedido.Month, 1);
        if (mes > atual || mes.Year < 2000) return Erro.Regra("mes_invalido", "Escolha o mês atual ou um anterior.");

        var meses = await bsc.MesesAsync(mes, MesesDeHistorico, hoje, ct);
        var metas = (await bsc.MetasAsync(ct)).ToDictionary(m => m.Indicador, m => m.Valor);
        metas[Indicador.GASTO_PRODUTOS] = (await cadastros.ParametrosAsync(ct)).InsumosAlvo;

        // O dia de hoje ainda não acabou: a meta parcial conta os dias completos.
        var (calendario, _) = await agenda.CalendarioAsync(ct);
        var abertos = Enumerable.Range(0, DateTime.DaysInMonth(mes.Year, mes.Month)).Select(n => mes.AddDays(n)).Where(d => calendario.ExpedienteEm(d) is not null).ToList();
        var passados = abertos.Count(d => d < hoje);
        var decorrido = mes < atual || abertos.Count == 0 ? 1 : (decimal)passados / abertos.Count;

        var itens = Bsc.Indicadores.Select(d =>
        {
            var valor = meses[^1].Valor(d.Indicador);
            var meta = metas.GetValueOrDefault(d.Indicador);
            return new ItemBsc(d.Indicador, d.Perspectiva, d.MenorMelhor, d.Acumula, valor, meta, Sugerir(d, meses), Bsc.Avaliar(d, valor, meta, decorrido), [.. meses.Select(m => new PontoBsc(m.Mes, m.Valor(d.Indicador)))]);
        }).ToList();
        return new PainelBsc(mes, mes == atual, abertos.Count, mes == atual ? passados : abertos.Count, await bsc.InicioAsync(ct), itens, Bsc.PorOndeComecar(itens.ToDictionary(i => i.Indicador, i => i.Avaliacao.Situacao)));
    }

    public async Task<Resultado<Nada>> Handle(SalvarMetas c, CancellationToken ct)
    {
        if (c.Metas.FirstOrDefault(m => m.Indicador == Indicador.GASTO_PRODUTOS) is { Valor: { } gasto }) await bsc.SalvarInsumosAlvoAsync(gasto, ct);
        await bsc.SalvarMetasAsync([.. c.Metas.Where(m => m.Indicador != Indicador.GASTO_PRODUTOS)], ct);
        return Nada.Valor;
    }

    /// <summary>Alguns alvos são naturais, como cobrir as contas. Para os outros, 10% melhor que a média dos meses completos da própria casa; sem histórico, nada.</summary>
    private static decimal? Sugerir(DefinicaoIndicador d, IReadOnlyList<MesBsc> meses)
    {
        if (d.Indicador is Indicador.CONTAS_COBERTAS or Indicador.TEMPO_BOX or Indicador.CUSTO_CONHECIDO) return 100;
        var valores = meses.SkipLast(1).Where(m => m.Inteiro).Select(m => m.Valor(d.Indicador)).OfType<decimal>().ToList();
        if (valores.Count == 0) return null;
        var alvo = valores.Average() * (d.MenorMelhor ? 0.9m : 1.1m);
        alvo = d.Indicador == Indicador.FATURAMENTO ? Math.Round(alvo / 100) * 100 : Math.Round(alvo);
        return alvo <= 0 ? null : d.Porcentagem ? Math.Min(alvo, 100) : alvo;
    }
}
