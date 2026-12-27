namespace LavaRapidoMRP.Domain.Indicadores;

/// <summary>As quatro perspectivas do Balanced Scorecard (Kaplan e Norton, 1992), do resultado para a base que o sustenta.</summary>
public enum Perspectiva { FINANCEIRA, CLIENTES, PROCESSOS, APRENDIZADO }

public enum Indicador
{
    FATURAMENTO, CONTAS_COBERTAS, TICKET,
    RETORNO, CLIENTES_NOVOS, NO_PRAZO,
    GASTO_PRODUTOS, TEMPO_BOX, ESPERA,
    CUSTO_CONHECIDO, AGENDADOS, EXTRAS
}

public enum SituacaoMeta { SEM_DADOS, SEM_META, NA_META, PERTO, FORA }

/// <param name="MenorMelhor">Tempo e gasto: a meta é um teto.</param>
/// <param name="Acumula">Cresce ao longo do mês. No meio do mês, compara-se com a parte da meta que já devia ter vindo.</param>
/// <param name="Porcentagem">Parte de um todo, que não passa de 100%.</param>
/// <param name="Causas">O que costuma puxar este indicador. É a hipótese do mapa estratégico, não uma prova.</param>
public sealed record DefinicaoIndicador(Indicador Indicador, Perspectiva Perspectiva, bool MenorMelhor, bool Acumula, bool Porcentagem, Indicador[] Causas);

/// <param name="Esperado">Quanto da meta já devia ter vindo. Igual à meta no mês encerrado e no que não se acumula.</param>
/// <param name="Atingimento">Quanto do esperado foi alcançado, em %. Acima de 100, passou da meta.</param>
public sealed record AvaliacaoMeta(SituacaoMeta Situacao, decimal? Esperado, decimal? Atingimento);

public static class Bsc
{
    /// <summary>A partir daqui falta pouco: vale atenção, não alarme.</summary>
    public const decimal Perto = 90;

    /// <summary>Com menos casos que isto, uma média ou porcentagem é acaso.</summary>
    public const int MinimoDeCasos = 5;

    public static readonly IReadOnlyList<DefinicaoIndicador> Indicadores =
    [
        new(Indicador.FATURAMENTO, Perspectiva.FINANCEIRA, false, true, false, [Indicador.TICKET, Indicador.RETORNO, Indicador.CLIENTES_NOVOS]),
        new(Indicador.CONTAS_COBERTAS, Perspectiva.FINANCEIRA, false, true, false, [Indicador.FATURAMENTO, Indicador.GASTO_PRODUTOS]),
        new(Indicador.TICKET, Perspectiva.FINANCEIRA, false, false, false, [Indicador.EXTRAS]),
        new(Indicador.RETORNO, Perspectiva.CLIENTES, false, false, true, [Indicador.NO_PRAZO, Indicador.ESPERA]),
        new(Indicador.CLIENTES_NOVOS, Perspectiva.CLIENTES, false, true, false, []),
        new(Indicador.NO_PRAZO, Perspectiva.CLIENTES, false, false, true, [Indicador.TEMPO_BOX, Indicador.ESPERA]),
        new(Indicador.GASTO_PRODUTOS, Perspectiva.PROCESSOS, true, false, true, [Indicador.CUSTO_CONHECIDO]),
        new(Indicador.TEMPO_BOX, Perspectiva.PROCESSOS, true, false, false, []),
        new(Indicador.ESPERA, Perspectiva.PROCESSOS, true, false, false, [Indicador.TEMPO_BOX, Indicador.AGENDADOS]),
        new(Indicador.CUSTO_CONHECIDO, Perspectiva.APRENDIZADO, false, false, true, []),
        new(Indicador.AGENDADOS, Perspectiva.APRENDIZADO, false, false, true, []),
        new(Indicador.EXTRAS, Perspectiva.APRENDIZADO, false, false, true, [])
    ];

    public static DefinicaoIndicador De(Indicador i) => Indicadores.Single(d => d.Indicador == i);

    /// <param name="decorrido">Parte dos dias de funcionamento do mês que já passou, de 0 a 1.</param>
    public static AvaliacaoMeta Avaliar(DefinicaoIndicador d, decimal? valor, decimal? meta, decimal decorrido)
    {
        if (valor is not { } v) return new(SituacaoMeta.SEM_DADOS, null, null);
        if (meta is not > 0) return new(SituacaoMeta.SEM_META, null, null);
        var esperado = d.Acumula ? meta.Value * decorrido : meta.Value;
        // Não existe meio cliente: 3,4 esperados são 3.
        if (d.Indicador == Indicador.CLIENTES_NOVOS) esperado = Math.Floor(esperado);
        // Primeiro dia do mês: ainda não dá para cobrar nada do que se acumula.
        if (esperado == 0) return new(SituacaoMeta.SEM_DADOS, 0, null);
        var atingimento = !d.MenorMelhor ? v / esperado * 100 : v <= 0 ? 100 : esperado / v * 100;
        return new(atingimento >= 100 ? SituacaoMeta.NA_META : atingimento >= Perto ? SituacaoMeta.PERTO : SituacaoMeta.FORA, esperado, atingimento);
    }

    /// <summary>
    /// Por onde começar: os indicadores fora da meta cujas causas estão em ordem. Mexer no que tem uma causa
    /// também fora da meta seria tratar o sintoma. Primeiro, o que arrasta mais indicadores consigo.
    /// </summary>
    public static IReadOnlyList<Indicador> PorOndeComecar(IReadOnlyDictionary<Indicador, SituacaoMeta> situacoes, int limite = 3)
    {
        bool Fora(Indicador i) => situacoes.GetValueOrDefault(i) is SituacaoMeta.FORA or SituacaoMeta.PERTO;
        return [.. Indicadores.Where(d => Fora(d.Indicador) && !d.Causas.Any(Fora))
            .OrderByDescending(d => Afetados(d.Indicador).Count(Fora)).ThenBy(d => situacoes[d.Indicador] == SituacaoMeta.FORA ? 0 : 1).ThenByDescending(d => d.Perspectiva)
            .Take(limite).Select(d => d.Indicador)];
    }

    /// <summary>Tudo o que este indicador influencia, direta ou indiretamente.</summary>
    public static IReadOnlyCollection<Indicador> Afetados(Indicador i)
    {
        var vistos = new HashSet<Indicador>();
        void Subir(Indicador causa)
        {
            foreach (var d in Indicadores.Where(d => d.Causas.Contains(causa)))
                if (vistos.Add(d.Indicador)) Subir(d.Indicador);
        }
        Subir(i);
        return vistos;
    }
}
