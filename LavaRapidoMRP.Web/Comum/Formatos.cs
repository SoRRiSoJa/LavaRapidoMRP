using System.Globalization;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.Fichas;

namespace LavaRapidoMRP.Web.Comum;

public static class Formatos
{
    public static readonly CultureInfo Br = new("pt-BR");
    public static TimeZoneInfo Fuso { get; set; } = TimeZoneInfo.Utc;

    public static string Moeda(this decimal v) => v.ToString("C2", Br).Replace(' ', '\u00a0');
    public static string Moeda(this decimal? v) => v?.Moeda() ?? "–";
    /// <summary>Custo por grama ou mililitro precisa de mais casas que um preço.</summary>
    public static string Custo(this decimal v) => v is > 0 and < 0.1m ? $"R$\u00a0{v.ToString("0.0000", Br)}" : v.Moeda();
    public static string Qtd(this decimal v) => v.ToString("#,##0.####", Br);
    public static string Pct(this decimal v) => v.ToString("0.0", Br) + "%";
    public static string Pct(this decimal? v) => v?.Pct() ?? "–";
    public static string Dia(this DateOnly d) => d.ToString("dd/MM/yyyy", Br);
    public static string Dia(this DateOnly? d) => d?.Dia() ?? "–";
    public static DateTime Local(this DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.ToUniversalTime(), DateTimeKind.Utc), Fuso);
    public static string DataHora(this DateTime utc) => utc.Local().ToString("dd/MM/yyyy HH:mm", Br);
    public static string Hora(this DateTime utc) => utc.Local().ToString("HH:mm", Br);
    public static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Fuso));

    public static string Km(this decimal? v) => v is null ? "–" : $"{v.Value.ToString("0.0", Br)} km";
    public static string Minutos(this decimal? v) => v is null ? "–" : v < 59.5m ? $"{v:0}\u00a0min" : $"{(int)Math.Round(v.Value) / 60}h{(int)Math.Round(v.Value) % 60:00}";
    public static string Minutos(this int v) => ((decimal?)v).Minutos();
    /// <summary>ABC-1234 no padrão antigo e ABC1D23 no Mercosul, como na placa de verdade.</summary>
    public static string Placa(string? p) => p is { Length: 7 } && char.IsAsciiDigit(p[4]) ? $"{p[..3]}-{p[3..]}" : p ?? "sem placa";
    /// <summary>"Hoje", "Amanhã" ou o dia da semana com a data.</summary>
    public static string DiaCurto(this DateOnly d) => d == Hoje ? "Hoje" : d == Hoje.AddDays(1) ? "Amanhã" : d.ToString("ddd dd/MM", Br);
    /// <summary>Endereço que abre a conversa no WhatsApp. Nulo quando o número não é celular.</summary>
    public static string? WhatsApp(string? celular, string texto) => celular is { Length: 11 } ? $"https://wa.me/55{celular}?text={Uri.EscapeDataString(texto)}" : null;
    /// <summary>Quanto falta para o horário prometido, ou quanto já passou.</summary>
    public static string Prazo(this DateTime prometida) => (int)Math.Round((prometida.ToUniversalTime() - DateTime.UtcNow).TotalMinutes) switch
    {
        0 => "vence agora", > 0 and var m => $"faltam {((decimal?)m).Minutos()}", var m => $"atrasado {((decimal?)-m).Minutos()}"
    };
    public static string Telefone(string? t) => t?.Length switch { 11 => $"({t[..2]}) {t[2..7]}-{t[7..]}", 10 => $"({t[..2]}) {t[2..6]}-{t[6..]}", _ => t ?? "" };

    public static string HaQuanto(this DateTime utc)
    {
        var t = DateTime.UtcNow - utc.ToUniversalTime();
        return t.TotalMinutes < 1 ? "agora" : t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min" : $"{(int)t.TotalHours}h{t.Minutes:00}";
    }

    public static string MascararDocumento(string? d) => d?.Length switch
    {
        11 => $"{d[..3]}.{d[3..6]}.{d[6..9]}-{d[9..]}",
        14 => $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}",
        _ => d ?? "–"
    };

    public static string Rotulo(this Enum valor) => valor switch
    {
        TipoProduto.INSUMO => "Insumo", TipoProduto.MERCADORIA => "Mercadoria", TipoProduto.PRE_PREPARO => "Pré-preparo",
        TipoProduto.SERVICO => "Serviço", TipoProduto.COMBO => "Combo", TipoProduto.FICHA => "Ficha técnica",
        UnidadeMedida.KG => "kg", UnidadeMedida.G => "g", UnidadeMedida.MG => "mg", UnidadeMedida.L => "L", UnidadeMedida.ML => "ml", UnidadeMedida.CM => "cm", UnidadeMedida.UN => "un",
        NivelAcesso.ADMINISTRADOR => "Administrador", NivelAcesso.ATENDENTE => "Atendente",
        TipoMeioPagamento.DINHEIRO => "Dinheiro", TipoMeioPagamento.PIX => "Pix ou transferência", TipoMeioPagamento.CARTAO_DEBITO => "Cartão de débito",
        TipoMeioPagamento.CARTAO_CREDITO => "Cartão de crédito", TipoMeioPagamento.CHEQUE => "Cheque",
        TipoChavePix.CPF => "CPF", TipoChavePix.CNPJ => "CNPJ", TipoChavePix.CELULAR => "Celular", TipoChavePix.EMAIL => "E-mail", TipoChavePix.ALEATORIA => "Chave aleatória",
        SituacaoTributaria.NAO_INCIDENTE => "Não incidente", SituacaoTributaria.SERVICO => "Serviço", SituacaoTributaria.SUBSTITUICAO_TRIBUTARIA => "Substituição tributária",
        SituacaoTributaria.ISENTO => "Isento", SituacaoTributaria.TRIBUTADO => "Tributado",
        StatusTitulo.ABERTO => "Em aberto", StatusTitulo.QUITADO => "Quitado", StatusTitulo.CANCELADO => "Cancelado",
        TipoVeiculo.CARRO => "Carro", TipoVeiculo.MOTO => "Moto", TipoVeiculo.CAMINHONETE => "Caminhonete", TipoVeiculo.VAN => "Van", TipoVeiculo.CAMINHAO => "Caminhão", TipoVeiculo.OUTRO => "Outro",
        OrigemCheckIn.CAMERA => "Câmera", OrigemCheckIn.DIGITADA => "Placa digitada", OrigemCheckIn.BUSCA => "Buscado no cliente", OrigemCheckIn.CADASTRO => "Sem leitura",
        StatusVenda.ABERTA => "Em aberto", StatusVenda.FECHADA => "Encerrada", StatusVenda.CANCELADA => "Cancelada",
        EtapaServico.FILA => "Na fila", EtapaServico.LAVANDO => "Lavando", EtapaServico.PRONTO => "Pronto", EtapaServico.ENTREGUE => "Entregue",
        StatusAgendamento.AGENDADO => "Agendado", StatusAgendamento.CONFIRMADO => "Confirmado", StatusAgendamento.CHEGOU => "Chegou", StatusAgendamento.CANCELADO => "Cancelado", StatusAgendamento.NAO_COMPARECEU => "Não veio",
        ModoLevaTraz.BUSCAR => "Buscar no cliente", ModoLevaTraz.ENTREGAR => "Entregar no cliente", ModoLevaTraz.BUSCAR_E_ENTREGAR => "Buscar e entregar",
        TipoCorrida.BUSCA => "Buscar", TipoCorrida.DEVOLUCAO => "Devolver",
        StatusCorrida.PENDENTE => "A fazer", StatusCorrida.EM_ROTA => "Na rua", StatusCorrida.CONCLUIDA => "Concluída", StatusCorrida.FALHOU => "Não deu certo", StatusCorrida.CANCELADA => "Cancelada",
        ClasseServico.ESTRELA => "Vende bem e rende bem", ClasseServico.POPULAR => "Vende bem, rende pouco", ClasseServico.OPORTUNIDADE => "Vende pouco, rende bem", ClasseServico.REVER => "Vende pouco e rende pouco",
        TipoMovimentoCaixa.SANGRIA => "Sangria", TipoMovimentoCaixa.SUPRIMENTO => "Suprimento",
        TipoMovimentoEstoque.ENTRADA => "Entrada", TipoMovimentoEstoque.SAIDA => "Saída",
        OrigemMovimento.COMPRA => "Compra", OrigemMovimento.PRODUCAO => "Produção", OrigemMovimento.VENDA => "Venda", OrigemMovimento.ESTORNO => "Estorno", OrigemMovimento.AJUSTE => "Ajuste",
        PeriodoPainel.HOJE => "Hoje", PeriodoPainel.SETE_DIAS => "7 dias", PeriodoPainel.QUATRO_SEMANAS => "4 semanas",
        _ => valor.ToString()
    };
}
