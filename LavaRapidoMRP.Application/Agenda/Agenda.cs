using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Domain.Agenda;
using LavaRapidoMRP.Domain.LevaETraz;

namespace LavaRapidoMRP.Application.Agenda;

public sealed class AgendamentoResumo
{
    public long Id { get; init; }
    public DateTime Inicio { get; init; }
    public DateTime Fim { get; init; }
    public int Minutos { get; init; }
    public StatusAgendamento Status { get; init; }
    public long ClienteId { get; init; }
    public string Cliente { get; init; } = "";
    public string? Celular { get; init; }
    public long VeiculoId { get; init; }
    public string? Placa { get; init; }
    public string Modelo { get; init; } = "";
    public long CategoriaId { get; init; }
    public string Categoria { get; init; } = "";
    public string Servicos { get; init; } = "";
    /// <summary>Serviços e taxa do leva-e-traz.</summary>
    public decimal Total { get; init; }
    public ModoLevaTraz? LevaTraz { get; init; }
    public decimal? DistanciaKm { get; init; }
    public decimal TaxaLevaTraz { get; init; }
    public string? Observacao { get; init; }
    public string? Motivo { get; init; }
    public long? VendaId { get; init; }
}

public sealed class AgendamentoItemDto
{
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public string? Escolhas { get; init; }
    public decimal Quantidade { get; init; }
    public decimal PrecoUnitario { get; init; }
    public int DuracaoMin { get; init; }
}

public sealed record AgendamentoDto(AgendamentoResumo Resumo, IReadOnlyList<AgendamentoItemDto> Itens, IReadOnlyList<CorridaResumo> Corridas);

public sealed record DiaAgenda(DateOnly Data, bool Aberto, TimeOnly? Abre, TimeOnly? Fecha, string? Bloqueio, decimal PctOcupado);
public sealed record AgendaDto(IReadOnlyList<DiaAgenda> Dias, IReadOnlyList<AgendamentoResumo> Agendamentos);
public sealed record BloqueioAgenda(DateOnly Data, string Motivo);
public sealed record ConfiguracaoAgenda(int Simultaneos, int PassoMinutos, IReadOnlyList<Expediente> Semana, IReadOnlyList<BloqueioAgenda> Bloqueios);

public sealed record LevaTrazPedido(ModoLevaTraz Modo, decimal? DistanciaKm = null, decimal? TaxaCombinada = null);

/// <param name="Horarios">Hora local do estabelecimento.</param>
public sealed record HorariosLivres(DateOnly Data, int Minutos, decimal TotalServicos, Orcamento? LevaTraz, string? AvisoLevaTraz, IReadOnlyList<DateTime> Horarios);

public interface IAgendaRepository
{
    Task<ConfiguracaoAgenda> ConfiguracaoAsync(CancellationToken ct);
    Task SalvarConfiguracaoAsync(int simultaneos, int passo, IReadOnlyList<Expediente> semana, CancellationToken ct);
    Task BloquearAsync(BloqueioAgenda bloqueio, CancellationToken ct);
    Task<bool> DesbloquearAsync(DateOnly data, CancellationToken ct);
    /// <summary>Horários comprometidos em UTC: agendamentos de pé e carros que chegaram sem hora marcada.</summary>
    Task<IReadOnlyList<Ocupacao>> OcupacoesAsync(DateTime deUtc, DateTime ateUtc, long? excetoId, CancellationToken ct);
    Task<IReadOnlyList<AgendamentoResumo>> ListarAsync(DateTime deUtc, DateTime ateUtc, CancellationToken ct);
    Task<IReadOnlyList<AgendamentoResumo>> PendentesDoVeiculoAsync(long veiculoId, DateOnly dia, CancellationToken ct);
    Task<int> PendentesNoDiaAsync(DateOnly dia, CancellationToken ct);
    Task<AgendamentoDto?> ObterAsync(long id, CancellationToken ct);
    Task<Agendamento?> TravarAsync(long id, CancellationToken ct);
    /// <summary>Itens com o preço e o tempo combinados na marcação.</summary>
    Task<IReadOnlyList<ItemCotado>> ItensCotadosAsync(long id, CancellationToken ct);
    Task<long> InserirAsync(long clienteId, long veiculoId, DateTime inicioUtc, DateTime fimUtc, int minutos, ModoLevaTraz? modo, decimal? distanciaKm, decimal taxa, string? observacao, IReadOnlyList<ItemCotado> itens, CancellationToken ct);
    Task GravarAsync(Agendamento agendamento, CancellationToken ct);
    Task RemarcarAsync(long id, DateTime inicioUtc, DateTime fimUtc, CancellationToken ct);
    /// <summary>Uma marcação por vez: duas pessoas não reservam o mesmo horário ao mesmo tempo.</summary>
    Task TravarAgendaAsync(CancellationToken ct);
}

/// <summary>Liga o calendário do domínio, que pensa em hora local, ao banco, que guarda UTC.</summary>
public sealed class AgendaServico(IAgendaRepository agenda, IRelogio relogio)
{
    // Um serviço longo pode atravessar dias; a janela precisa alcançar quem termina bem depois.
    private const int DiasDeAlcance = 60;

    public async Task<(CalendarioAgenda Calendario, ConfiguracaoAgenda Configuracao)> CalendarioAsync(CancellationToken ct)
    {
        var c = await agenda.ConfiguracaoAsync(ct);
        return (new CalendarioAgenda([.. c.Semana], [.. c.Bloqueios.Select(b => b.Data)], c.Simultaneos, c.PassoMinutos), c);
    }

    public async Task<IReadOnlyCollection<Ocupacao>> OcupacoesAsync(DateOnly de, DateOnly ate, long? excetoId, CancellationToken ct) =>
        [.. (await agenda.OcupacoesAsync(relogio.ParaUtc(de.ToDateTime(default)), relogio.ParaUtc(ate.AddDays(1).ToDateTime(default)), excetoId, ct))
            .Select(o => new Ocupacao(relogio.ParaLocal(o.Inicio), relogio.ParaLocal(o.Fim)))];

    public async Task<Resultado<DateTime>> ReservarAsync(DateTime inicioLocal, int minutos, bool encaixe, long? excetoId, CancellationToken ct)
    {
        await agenda.TravarAgendaAsync(ct);
        var (calendario, _) = await CalendarioAsync(ct);
        var dia = DateOnly.FromDateTime(inicioLocal);
        var ocupados = encaixe ? [] : await OcupacoesAsync(dia, dia.AddDays(DiasDeAlcance), excetoId, ct);
        return calendario.Reservar(inicioLocal, minutos, ocupados);
    }

    public async Task<decimal> PercentualOcupadoAsync(DateOnly dia, CancellationToken ct)
    {
        var (calendario, _) = await CalendarioAsync(ct);
        return calendario.PercentualOcupado(dia, await OcupacoesAsync(dia, dia, null, ct));
    }

    /// <summary>Quando fica pronto um trabalho que começa agora. Fora do expediente, conta a partir da próxima abertura.</summary>
    public async Task<DateTime?> PreverAsync(int minutos, CancellationToken ct)
    {
        if (minutos == 0) return null;
        var (calendario, _) = await CalendarioAsync(ct);
        return calendario.Terminar(relogio.Agora.DateTime, minutos) is { } fim ? relogio.ParaUtc(fim) : null;
    }
}

public sealed record ObterAgenda(DateOnly De, DateOnly Ate) : IQuery<AgendaDto>;
public sealed record ObterAgendamento(long Id) : IQuery<AgendamentoDto>;
/// <summary>Horários em que os serviços cabem naquele dia, com o preço para a categoria do veículo e o orçamento do leva-e-traz.</summary>
public sealed record BuscarHorarios(DateOnly Data, long CategoriaVeiculoId, IReadOnlyList<ItemPedido> Itens, long? ClienteId = null, LevaTrazPedido? LevaTraz = null, long? ExcetoId = null) : IQuery<HorariosLivres>;
/// <param name="Inicio">Hora local do estabelecimento. Com busca, é a hora de sair para buscar.</param>
/// <param name="Encaixe">Marca mesmo com o horário ocupado.</param>
public sealed record CriarAgendamento(Atendido Quem, DateTime Inicio, IReadOnlyList<ItemPedido> Itens, LevaTrazPedido? LevaTraz = null, string? Observacao = null, bool Encaixe = false, Guid? ChaveIdempotencia = null)
    : ICommand<long>, IIdempotente;
public sealed record RemarcarAgendamento(long Id, DateTime Inicio, bool Encaixe = false) : ICommand<Nada>;
public sealed record ConfirmarAgendamento(long Id) : ICommand<Nada>;
public sealed record CancelarAgendamento(long Id, string? Motivo) : ICommand<Nada>;
public sealed record RegistrarFalta(long Id) : ICommand<Nada>;
public sealed record ObterConfiguracaoAgenda : IQuery<ConfiguracaoAgenda>;
public sealed record SalvarConfiguracaoAgenda(int Simultaneos, int PassoMinutos, IReadOnlyList<Expediente> Semana) : ICommand<Nada>;
public sealed record BloquearDia(DateOnly Data, string Motivo) : ICommand<Nada>;
public sealed record DesbloquearDia(DateOnly Data) : ICommand<Nada>;

public sealed class LevaTrazPedidoValidator : AbstractValidator<LevaTrazPedido>
{
    public LevaTrazPedidoValidator()
    {
        RuleFor(l => l.Modo).IsInEnum();
        RuleFor(l => l.DistanciaKm).InclusiveBetween(0.1m, 500).When(l => l.DistanciaKm is not null).WithMessage("Distância inválida.");
        RuleFor(l => l.TaxaCombinada).GreaterThanOrEqualTo(0).PrecisionScale(14, 2, true).When(l => l.TaxaCombinada is not null);
    }
}

public sealed class ObterAgendaValidator : AbstractValidator<ObterAgenda>
{
    public ObterAgendaValidator() => RuleFor(q => q.Ate).Must((q, ate) => ate >= q.De && ate.DayNumber - q.De.DayNumber <= 62).WithMessage("O período deve ter até dois meses.");
}

public sealed class BuscarHorariosValidator : AbstractValidator<BuscarHorarios>
{
    public BuscarHorariosValidator()
    {
        RuleFor(q => q.CategoriaVeiculoId).GreaterThan(0).WithMessage("Selecione o veículo.");
        RuleFor(q => q.Itens).NotEmpty().WithMessage("Selecione ao menos um serviço.");
        RuleForEach(q => q.Itens).SetValidator(new ItemPedidoValidator());
        RuleFor(q => q.LevaTraz!).SetValidator(new LevaTrazPedidoValidator()).When(q => q.LevaTraz is not null);
    }
}

public sealed class CriarAgendamentoValidator : AbstractValidator<CriarAgendamento>
{
    public CriarAgendamentoValidator()
    {
        RuleFor(c => c.Quem).NotNull().SetValidator(new AtendidoValidator());
        RuleFor(c => c.Inicio).NotEmpty().WithMessage("Escolha o horário.");
        RuleFor(c => c.Itens).NotEmpty().WithMessage("Selecione ao menos um serviço.");
        RuleForEach(c => c.Itens).SetValidator(new ItemPedidoValidator());
        RuleFor(c => c.LevaTraz!).SetValidator(new LevaTrazPedidoValidator()).When(c => c.LevaTraz is not null);
        RuleFor(c => c.Observacao).MaximumLength(300);
    }
}

public sealed class CancelarAgendamentoValidator : AbstractValidator<CancelarAgendamento>
{
    public CancelarAgendamentoValidator() => RuleFor(c => c.Motivo).MaximumLength(200);
}

public sealed class SalvarConfiguracaoAgendaValidator : AbstractValidator<SalvarConfiguracaoAgenda>
{
    public SalvarConfiguracaoAgendaValidator()
    {
        RuleFor(c => c.Simultaneos).InclusiveBetween(1, 20);
        RuleFor(c => c.PassoMinutos).Must(p => p is 10 or 15 or 20 or 30 or 60).WithMessage("O intervalo deve ser de 10, 15, 20, 30 ou 60 minutos.");
        RuleFor(c => c.Semana).Must(s => s is { Count: 7 } && s.Select(e => e.Dia).Order().SequenceEqual(Enumerable.Range(1, 7))).WithMessage("Informe os sete dias da semana.");
        RuleForEach(c => c.Semana).Must(e => e.Abre is null == e.Fecha is null && (e.Abre is null || e.Abre < e.Fecha)).WithMessage("O horário de abertura deve ser antes do de fechamento.");
        RuleForEach(c => c.Semana).Must(e => (e.PausaInicio is null && e.PausaFim is null) || (e.Abre < e.PausaInicio && e.PausaInicio < e.PausaFim && e.PausaFim < e.Fecha))
            .WithMessage("A pausa deve ficar dentro do expediente.");
    }
}

public sealed class BloquearDiaValidator : AbstractValidator<BloquearDia>
{
    public BloquearDiaValidator()
    {
        RuleFor(c => c.Data).NotEmpty();
        RuleFor(c => c.Motivo).NotEmpty().Length(2, 80);
    }
}

public sealed class AgendaHandlers(IAgendaRepository agenda, AgendaServico servico, AtendimentoServico atendimento, PrecificacaoServico precos, LevaTrazServico levaTraz, IRelogio relogio) :
    IRequestHandler<ObterAgenda, Resultado<AgendaDto>>,
    IRequestHandler<ObterAgendamento, Resultado<AgendamentoDto>>,
    IRequestHandler<BuscarHorarios, Resultado<HorariosLivres>>,
    IRequestHandler<CriarAgendamento, Resultado<long>>,
    IRequestHandler<RemarcarAgendamento, Resultado<Nada>>,
    IRequestHandler<ConfirmarAgendamento, Resultado<Nada>>,
    IRequestHandler<CancelarAgendamento, Resultado<Nada>>,
    IRequestHandler<RegistrarFalta, Resultado<Nada>>,
    IRequestHandler<ObterConfiguracaoAgenda, Resultado<ConfiguracaoAgenda>>,
    IRequestHandler<SalvarConfiguracaoAgenda, Resultado<Nada>>,
    IRequestHandler<BloquearDia, Resultado<Nada>>,
    IRequestHandler<DesbloquearDia, Resultado<Nada>>
{
    public async Task<Resultado<AgendaDto>> Handle(ObterAgenda q, CancellationToken ct)
    {
        var (calendario, configuracao) = await servico.CalendarioAsync(ct);
        var ocupados = await servico.OcupacoesAsync(q.De, q.Ate, null, ct);
        var dias = Enumerable.Range(0, q.Ate.DayNumber - q.De.DayNumber + 1).Select(n => q.De.AddDays(n)).Select(d =>
        {
            var e = calendario.ExpedienteEm(d);
            return new DiaAgenda(d, e is not null, e?.Abre, e?.Fecha, configuracao.Bloqueios.FirstOrDefault(b => b.Data == d)?.Motivo, calendario.PercentualOcupado(d, ocupados));
        }).ToList();
        return new AgendaDto(dias, await agenda.ListarAsync(relogio.ParaUtc(q.De.ToDateTime(default)), relogio.ParaUtc(q.Ate.AddDays(1).ToDateTime(default)), ct));
    }

    public async Task<Resultado<AgendamentoDto>> Handle(ObterAgendamento q, CancellationToken ct) => await agenda.ObterAsync(q.Id, ct) is { } a ? a : Erro.NaoEncontrado("Agendamento");

    public async Task<Resultado<HorariosLivres>> Handle(BuscarHorarios q, CancellationToken ct)
    {
        var itens = await precos.CotarAsync(q.Itens, q.CategoriaVeiculoId, ct);
        if (!itens.Sucesso) return itens.Erro!;
        Orcamento? orcamento = null;
        string? aviso = null;
        if (q.LevaTraz is { } leva)
        {
            // Sem endereço ainda dá para mostrar os horários do serviço; o aviso diz o que falta.
            var r = await levaTraz.OrcarAsync(q.ClienteId, leva, q.Data, ct);
            if (r.Sucesso) orcamento = r.Valor;
            else aviso = r.Erro!.Mensagem;
        }
        var minutos = itens.Valor.Sum(i => i.Minutos) + (orcamento?.Minutos ?? 0);
        if (minutos == 0) return Erro.Regra("sem_servico", "Só serviços ocupam a agenda. Para vender um produto, abra uma venda no balcão.");
        var (calendario, _) = await servico.CalendarioAsync(ct);
        var livres = calendario.Livres(q.Data, minutos, await servico.OcupacoesAsync(q.Data, q.Data.AddDays(60), q.ExcetoId, ct), relogio.Agora.DateTime);
        return new HorariosLivres(q.Data, minutos, itens.Valor.Sum(i => i.Total), orcamento, aviso, livres);
    }

    public async Task<Resultado<long>> Handle(CriarAgendamento c, CancellationToken ct)
    {
        if (c.Inicio < relogio.Agora.DateTime.AddMinutes(-5)) return Erro.Regra("horario_passado", "Este horário já passou.");
        var cliente = await atendimento.ClienteAsync(c.Quem, ct);
        if (!cliente.Sucesso) return cliente;
        var veiculo = await atendimento.VeiculoAsync(c.Quem, cliente.Valor, ct);
        if (!veiculo.Sucesso) return veiculo.Erro!;
        if (veiculo.Valor is not { } carro) return Erro.Regra("veiculo_obrigatorio", "Informe o veículo do agendamento.");
        var itens = await precos.CotarAsync(c.Itens, carro.CategoriaId, ct);
        if (!itens.Sucesso) return itens.Erro!;

        Orcamento? orcamento = null;
        if (c.LevaTraz is { } leva)
        {
            var r = await levaTraz.OrcarAsync(cliente.Valor, leva, DateOnly.FromDateTime(c.Inicio), ct);
            if (!r.Sucesso) return r.Erro!;
            orcamento = r.Valor;
        }
        var minutos = itens.Valor.Sum(i => i.Minutos) + (orcamento?.Minutos ?? 0);
        if (minutos == 0) return Erro.Regra("sem_servico", "Só serviços ocupam a agenda. Para vender um produto, abra uma venda no balcão.");
        var fim = await servico.ReservarAsync(c.Inicio, minutos, c.Encaixe, null, ct);
        if (!fim.Sucesso) return fim.Erro!;

        var taxa = orcamento is null ? 0 : c.LevaTraz!.TaxaCombinada ?? orcamento.Taxa;
        var (inicioUtc, fimUtc) = (relogio.ParaUtc(c.Inicio), relogio.ParaUtc(fim.Valor));
        var id = await agenda.InserirAsync(cliente.Valor, carro.Id, inicioUtc, fimUtc, minutos, c.LevaTraz?.Modo, orcamento?.DistanciaKm, taxa, c.Observacao, itens.Valor, ct);
        if (orcamento is not null) await levaTraz.AgendarAsync(id, cliente.Valor, c.LevaTraz!.Modo, orcamento, taxa, inicioUtc, fimUtc, ct);
        return id;
    }

    public async Task<Resultado<Nada>> Handle(RemarcarAgendamento c, CancellationToken ct)
    {
        if (await agenda.TravarAsync(c.Id, ct) is not { } a) return Erro.NaoEncontrado("Agendamento");
        if (!a.Pendente) return Erro.Regra("situacao_invalida", "Este agendamento já foi encerrado.");
        if (c.Inicio < relogio.Agora.DateTime.AddMinutes(-5)) return Erro.Regra("horario_passado", "Este horário já passou.");
        var fim = await servico.ReservarAsync(c.Inicio, a.Minutos, c.Encaixe, a.Id, ct);
        if (!fim.Sucesso) return fim.Erro!;
        var inicio = relogio.ParaUtc(c.Inicio);
        await agenda.RemarcarAsync(a.Id, inicio, relogio.ParaUtc(fim.Valor), ct);
        await levaTraz.RemarcarAsync(a.Id, inicio - a.Inicio, relogio.ParaUtc(fim.Valor) - a.Fim, ct);
        return Nada.Valor;
    }

    public Task<Resultado<Nada>> Handle(ConfirmarAgendamento c, CancellationToken ct) => MudarAsync(c.Id, a => a.Confirmar(), null, ct);
    public Task<Resultado<Nada>> Handle(CancelarAgendamento c, CancellationToken ct) => MudarAsync(c.Id, a => a.Cancelar(c.Motivo), c.Motivo ?? "Agendamento cancelado", ct);
    public Task<Resultado<Nada>> Handle(RegistrarFalta c, CancellationToken ct) => MudarAsync(c.Id, a => a.Faltar(relogio.Agora.UtcDateTime), "Cliente não compareceu", ct);

    private async Task<Resultado<Nada>> MudarAsync(long id, Func<Agendamento, Resultado<Nada>> mudanca, string? cancelarCorridas, CancellationToken ct)
    {
        if (await agenda.TravarAsync(id, ct) is not { } a) return Erro.NaoEncontrado("Agendamento");
        var r = mudanca(a);
        if (!r.Sucesso) return r;
        if (cancelarCorridas is not null && await levaTraz.CancelarDoAgendamentoAsync(id, cancelarCorridas, ct) is { } erro) return erro;
        await agenda.GravarAsync(a, ct);
        return r;
    }

    public async Task<Resultado<ConfiguracaoAgenda>> Handle(ObterConfiguracaoAgenda q, CancellationToken ct) => await agenda.ConfiguracaoAsync(ct);

    public async Task<Resultado<Nada>> Handle(SalvarConfiguracaoAgenda c, CancellationToken ct)
    {
        await agenda.SalvarConfiguracaoAsync(c.Simultaneos, c.PassoMinutos, c.Semana, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(BloquearDia c, CancellationToken ct)
    {
        await agenda.BloquearAsync(new BloqueioAgenda(c.Data, c.Motivo.Trim()), ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(DesbloquearDia c, CancellationToken ct) => await agenda.DesbloquearAsync(c.Data, ct) ? Nada.Valor : Erro.NaoEncontrado("Bloqueio");
}
