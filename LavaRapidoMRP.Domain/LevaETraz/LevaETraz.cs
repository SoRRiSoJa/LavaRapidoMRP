using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.Vendas;

namespace LavaRapidoMRP.Domain.LevaETraz;

public readonly record struct Ponto(decimal Latitude, decimal Longitude)
{
    private const double RaioDaTerraKm = 6371.0088;

    public static Ponto? De(decimal? latitude, decimal? longitude) => latitude is { } a && longitude is { } o ? new Ponto(a, o) : null;

    /// <summary>Linha reta (haversine).</summary>
    public decimal DistanciaKm(Ponto outro)
    {
        var (lat1, lat2) = (Radianos(Latitude), Radianos(outro.Latitude));
        var (dLat, dLon) = (lat2 - lat1, Radianos(outro.Longitude - Longitude));
        var h = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(lat1) * Math.Cos(lat2) * Math.Pow(Math.Sin(dLon / 2), 2);
        return Math.Round((decimal)(2 * RaioDaTerraKm * Math.Asin(Math.Min(1, Math.Sqrt(h)))), 2);
    }

    private static double Radianos(decimal graus) => (double)graus * Math.PI / 180;
}

/// <summary>Como o dono decidiu cobrar. Percentuais de 0 a 100.</summary>
public sealed record RegrasLevaTraz
{
    public decimal Minimo { get; init; }
    public decimal ValorKm { get; init; }
    public decimal ValorMinuto { get; init; }
    /// <summary>Combustível e desgaste por quilômetro; não aparece para o cliente.</summary>
    public decimal CustoKm { get; init; }
    public int Velocidade { get; init; } = 25;
    /// <summary>Quanto as ruas alongam a linha reta.</summary>
    public decimal FatorRota { get; init; } = 1.3m;
    public decimal RaioKm { get; init; } = 15;
    public int OcupacaoAlta { get; init; } = 80;
    public decimal AcrescimoAlta { get; init; }
    public int OcupacaoBaixa { get; init; } = 30;
    public decimal DescontoBaixa { get; init; }
    public decimal DescontoVisita { get; init; }
    public decimal DescontoVisitaMax { get; init; }
}

/// <param name="DistanciaKm">Só de ida, pelas ruas.</param>
/// <param name="KmRodados">Soma de todas as viagens de ida e volta.</param>
/// <param name="PctVolume">Positivo é acréscimo de dia cheio; negativo, desconto de dia vazio.</param>
/// <param name="NoMinimo">O valor calculado ficou abaixo do mínimo, e vale o mínimo.</param>
public sealed record Orcamento(decimal DistanciaKm, int Corridas, decimal KmRodados, int Minutos, decimal ValorBase, decimal PctVolume, decimal PctFrequencia, bool NoMinimo, decimal Taxa);

/// <summary>
/// Preço do leva-e-traz: distância e tempo formam a base; o movimento do dia e a frequência do cliente ajustam; o mínimo é o piso de tudo.
/// </summary>
public static class CalculadoraLevaTraz
{
    public const int DiasDeFrequencia = 90;

    public static int Corridas(ModoLevaTraz modo) => modo == ModoLevaTraz.BUSCAR_E_ENTREGAR ? 2 : 1;

    public static decimal DistanciaPelasRuas(Ponto loja, Ponto cliente, RegrasLevaTraz regras) =>
        Math.Max(0.1m, Math.Round(loja.DistanciaKm(cliente) * regras.FatorRota, 1, MidpointRounding.AwayFromZero));

    /// <param name="ocupacaoDia">Parte da agenda do dia já comprometida, de 0 a 100.</param>
    /// <param name="visitas">Atendimentos do cliente nos últimos 90 dias.</param>
    public static Resultado<Orcamento> Calcular(RegrasLevaTraz r, ModoLevaTraz modo, decimal distanciaKm, decimal ocupacaoDia, int visitas)
    {
        if (distanciaKm <= 0) return Erro.Regra("distancia_invalida", "Informe a distância até o cliente.");
        if (distanciaKm > r.RaioKm) return Erro.Regra("fora_da_area", $"O endereço está a {distanciaKm:0.#} km e o leva-e-traz vai até {r.RaioKm:0.#} km.");

        var corridas = Corridas(modo);
        // Cada corrida é uma ida e uma volta, com o carro do cliente em um dos trechos.
        var km = distanciaKm * 2 * corridas;
        var minutos = (int)Math.Ceiling(km / r.Velocidade * 60);
        var valorBase = Dinheiro.Arredondar(km * r.ValorKm + minutos * r.ValorMinuto);
        var volume = ocupacaoDia >= r.OcupacaoAlta ? r.AcrescimoAlta : ocupacaoDia <= r.OcupacaoBaixa ? -r.DescontoBaixa : 0;
        var frequencia = Math.Min(visitas * r.DescontoVisita, r.DescontoVisitaMax);
        var calculado = Dinheiro.Arredondar(valorBase * (1 + volume / 100) * (1 - frequencia / 100));
        return new Orcamento(distanciaKm, corridas, km, minutos, valorBase, volume, frequencia, calculado < r.Minimo, Math.Max(calculado, r.Minimo));
    }
}

/// <summary>Uma viagem de ida e volta: PENDENTE → EM_ROTA → CONCLUIDA. Se não der certo, FALHOU volta para a fila ou é cancelada.</summary>
public sealed class Corrida
{
    public long Id { get; init; }
    public TipoCorrida Tipo { get; init; }
    public long? AgendamentoId { get; init; }
    public long? VendaId { get; init; }
    public StatusCorrida Status { get; private set; }
    public long? EntregadorId { get; private set; }
    public DateTime? SaiuEm { get; private set; }
    public DateTime? ConcluidaEm { get; private set; }
    public int Tentativas { get; private set; }
    public decimal Repasse { get; private set; }
    public decimal CustoKm { get; private set; }
    public string? Motivo { get; private set; }

    public Resultado<Nada> Sair(long? entregadorId, decimal repasse, decimal custoKm, DateTime agora)
    {
        if (Status != StatusCorrida.PENDENTE) return Invalida("Esta corrida não está aguardando saída.");
        (Status, EntregadorId, Repasse, CustoKm, SaiuEm, Tentativas, Motivo) = (StatusCorrida.EM_ROTA, entregadorId, repasse, custoKm, agora, Tentativas + 1, null);
        return Nada.Valor;
    }

    public Resultado<Nada> Concluir(DateTime agora)
    {
        if (Status != StatusCorrida.EM_ROTA) return Invalida("Esta corrida não está em rota.");
        (Status, ConcluidaEm) = (StatusCorrida.CONCLUIDA, agora);
        return Nada.Valor;
    }

    public Resultado<Nada> Falhar(string motivo)
    {
        if (Status != StatusCorrida.EM_ROTA) return Invalida("Esta corrida não está em rota.");
        (Status, Motivo) = (StatusCorrida.FALHOU, motivo);
        return Nada.Valor;
    }

    public Resultado<Nada> TentarDeNovo()
    {
        if (Status != StatusCorrida.FALHOU) return Invalida("Só uma corrida que falhou pode voltar para a fila.");
        (Status, EntregadorId, Repasse, SaiuEm) = (StatusCorrida.PENDENTE, null, 0, null);
        return Nada.Valor;
    }

    public Resultado<Nada> Cancelar(string? motivo, DateTime agora)
    {
        if (Status is not (StatusCorrida.PENDENTE or StatusCorrida.FALHOU)) return Invalida("Esta corrida não pode mais ser cancelada.");
        (Status, Motivo, ConcluidaEm) = (StatusCorrida.CANCELADA, motivo ?? Motivo, agora);
        return Nada.Valor;
    }

    private static Erro Invalida(string mensagem) => Erro.Regra("situacao_invalida", mensagem);
}
