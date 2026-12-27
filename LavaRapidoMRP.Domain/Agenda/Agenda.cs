using LavaRapidoMRP.Domain.Comum;

namespace LavaRapidoMRP.Domain.Agenda;

/// <summary>Expediente de um dia da semana (1 é segunda). Sem abertura, o dia é fechado.</summary>
public sealed record Expediente(int Dia, TimeOnly? Abre, TimeOnly? Fecha, TimeOnly? PausaInicio = null, TimeOnly? PausaFim = null)
{
    public bool Aberto => Abre is not null && Fecha is not null;

    /// <summary>Trechos de trabalho, já sem a pausa.</summary>
    public IEnumerable<(TimeOnly De, TimeOnly Ate)> Trechos()
    {
        if (Abre is not { } abre || Fecha is not { } fecha) yield break;
        if (PausaInicio is { } pi && PausaFim is { } pf)
        {
            yield return (abre, pi);
            yield return (pf, fecha);
        }
        else yield return (abre, fecha);
    }

    public int Minutos => Trechos().Sum(t => (int)(t.Ate - t.De).TotalMinutes);
}

public readonly record struct Ocupacao(DateTime Inicio, DateTime Fim);

/// <summary>
/// Horários livres. Trabalha em hora local do estabelecimento; o tempo do serviço só corre dentro do expediente,
/// então um serviço que atravessa o almoço ou a noite termina mais tarde no relógio.
/// </summary>
public sealed class CalendarioAgenda(IReadOnlyCollection<Expediente> semana, IReadOnlyCollection<DateOnly> bloqueios, int simultaneos, int passoMinutos)
{
    private const int LimiteDias = 60;

    public Expediente? ExpedienteEm(DateOnly data)
    {
        var dia = data.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)data.DayOfWeek;
        return bloqueios.Contains(data) ? null : semana.FirstOrDefault(e => e.Dia == dia && e.Aberto);
    }

    /// <summary>Quando termina um trabalho que começa em <paramref name="inicio"/>. Nulo se não couber nos próximos 60 dias.</summary>
    public DateTime? Terminar(DateTime inicio, int minutos)
    {
        double restam = minutos;
        for (var n = 0; n < LimiteDias; n++)
        {
            var data = DateOnly.FromDateTime(inicio).AddDays(n);
            if (ExpedienteEm(data) is not { } e) continue;
            foreach (var (de, ate) in e.Trechos())
            {
                var comeco = data.ToDateTime(de);
                if (n == 0 && comeco < inicio) comeco = inicio;
                var livre = (data.ToDateTime(ate) - comeco).TotalMinutes;
                if (livre <= 0) continue;
                if (restam <= livre) return comeco.AddMinutes(restam);
                restam -= livre;
            }
        }
        return null;
    }

    /// <summary>Confere um horário pedido e devolve o fim. O começo precisa estar dentro do expediente e haver vaga durante todo o trabalho.</summary>
    public Resultado<DateTime> Reservar(DateTime inicio, int minutos, IReadOnlyCollection<Ocupacao> ocupados)
    {
        var data = DateOnly.FromDateTime(inicio);
        if (ExpedienteEm(data) is not { } e) return Erro.Regra("dia_fechado", "O lava-rápido não abre neste dia.");
        var hora = TimeOnly.FromDateTime(inicio);
        if (!e.Trechos().Any(t => hora >= t.De && hora < t.Ate)) return Erro.Regra("fora_do_expediente", "O horário está fora do expediente.");
        if (Terminar(inicio, minutos) is not { } fim) return Erro.Regra("sem_vaga", "Não há expediente suficiente para este serviço.");
        // O que cabe em um dia precisa acabar no mesmo dia: ninguém deixa o carro à noite para uma lavagem simples.
        if (minutos <= e.Minutos && DateOnly.FromDateTime(fim) != data) return Erro.Regra("passa_do_expediente", "O serviço não termina antes de fechar. Escolha um horário mais cedo.");
        return Simultaneos(inicio, fim, ocupados) < simultaneos ? fim : Erro.Conflito("horario_ocupado", "Este horário já está ocupado.");
    }

    public IReadOnlyList<DateTime> Livres(DateOnly data, int minutos, IReadOnlyCollection<Ocupacao> ocupados, DateTime agora)
    {
        var livres = new List<DateTime>();
        if (ExpedienteEm(data) is not { } e) return livres;
        foreach (var (de, ate) in e.Trechos())
            for (var h = data.ToDateTime(de); h < data.ToDateTime(ate); h = h.AddMinutes(passoMinutos))
                if (h >= agora && Reservar(h, minutos, ocupados).Sucesso) livres.Add(h);
        return livres;
    }

    /// <summary>Parte do expediente do dia que já está comprometida, de 0 a 100.</summary>
    public decimal PercentualOcupado(DateOnly data, IReadOnlyCollection<Ocupacao> ocupados)
    {
        if (ExpedienteEm(data) is not { Minutos: > 0 } e) return 0;
        var minutos = e.Trechos().Sum(t => ocupados.Sum(o => Sobreposicao(data.ToDateTime(t.De), data.ToDateTime(t.Ate), o)));
        return Math.Min(100, Math.Round((decimal)minutos * 100 / (e.Minutos * simultaneos), 1));
    }

    private static double Sobreposicao(DateTime de, DateTime ate, Ocupacao o)
    {
        var inicio = o.Inicio > de ? o.Inicio : de;
        var fim = o.Fim < ate ? o.Fim : ate;
        return Math.Max(0, (fim - inicio).TotalMinutes);
    }

    // O pico de sobreposição sempre acontece no começo de algum trabalho.
    private static int Simultaneos(DateTime inicio, DateTime fim, IReadOnlyCollection<Ocupacao> ocupados)
    {
        var concorrentes = ocupados.Where(o => o.Inicio < fim && o.Fim > inicio).ToList();
        return concorrentes.Count == 0 ? 0 : concorrentes.Select(o => o.Inicio > inicio ? o.Inicio : inicio)
            .Max(instante => concorrentes.Count(o => o.Inicio <= instante && o.Fim > instante));
    }
}

/// <summary>AGENDADO → CONFIRMADO → CHEGOU. Quem não vem é cancelado antes ou marcado como falta depois.</summary>
public sealed class Agendamento
{
    public long Id { get; init; }
    public long ClienteId { get; init; }
    public long VeiculoId { get; init; }
    public DateTime Inicio { get; init; }
    public DateTime Fim { get; init; }
    public int Minutos { get; init; }
    public StatusAgendamento Status { get; private set; }
    public ModoLevaTraz? LevaTraz { get; init; }
    public decimal TaxaLevaTraz { get; init; }
    public string? Observacao { get; init; }
    public string? Motivo { get; private set; }
    public long? VendaId { get; private set; }

    public bool Pendente => Status is StatusAgendamento.AGENDADO or StatusAgendamento.CONFIRMADO;

    public Resultado<Nada> Confirmar()
    {
        if (Status != StatusAgendamento.AGENDADO) return Invalida("Só um horário agendado pode ser confirmado.");
        Status = StatusAgendamento.CONFIRMADO;
        return Nada.Valor;
    }

    public Resultado<Nada> Chegar(long vendaId)
    {
        if (!Pendente) return Invalida("Este agendamento já foi encerrado.");
        (Status, VendaId) = (StatusAgendamento.CHEGOU, vendaId);
        return Nada.Valor;
    }

    public Resultado<Nada> Cancelar(string? motivo)
    {
        if (!Pendente) return Invalida("Este agendamento já foi encerrado.");
        (Status, Motivo) = (StatusAgendamento.CANCELADO, motivo);
        return Nada.Valor;
    }

    public Resultado<Nada> Faltar(DateTime agora)
    {
        if (!Pendente) return Invalida("Este agendamento já foi encerrado.");
        if (agora < Inicio) return Invalida("O horário ainda não passou. Para desmarcar, cancele.");
        Status = StatusAgendamento.NAO_COMPARECEU;
        return Nada.Valor;
    }

    private static Erro Invalida(string mensagem) => Erro.Regra("situacao_invalida", mensagem);
}
