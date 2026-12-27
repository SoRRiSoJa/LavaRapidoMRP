using LavaRapidoMRP.Domain.Indicadores;
using static LavaRapidoMRP.Domain.Indicadores.SituacaoMeta;

namespace LavaRapidoMRP.Tests.Unidade;

public sealed class BscTests
{
    [Theory]
    [InlineData(Indicador.FATURAMENTO, 5000, 10000, 0.5, NA_META)] // metade do mês, metade da meta
    [InlineData(Indicador.FATURAMENTO, 4500, 10000, 0.5, PERTO)]
    [InlineData(Indicador.FATURAMENTO, 4499, 10000, 0.5, FORA)]
    [InlineData(Indicador.FATURAMENTO, 5000, 10000, 1, FORA)]
    [InlineData(Indicador.FATURAMENTO, 300, 10000, 0, SEM_DADOS)] // primeiro dia: nada a cobrar
    [InlineData(Indicador.CLIENTES_NOVOS, 3, 4, 0.85, NA_META)] // 3,4 clientes são 3
    [InlineData(Indicador.TICKET, 50, 100, 0.5, FORA)] // média não se divide pelos dias
    [InlineData(Indicador.ESPERA, 15, 15, 0.5, NA_META)] // teto: igual serve, passar não
    [InlineData(Indicador.ESPERA, 16, 15, 1, PERTO)]
    [InlineData(Indicador.ESPERA, 30, 15, 1, FORA)]
    [InlineData(Indicador.ESPERA, 0, 15, 1, NA_META)]
    public void Avalia_conforme_o_sentido_e_o_andamento_do_mes(Indicador i, double valor, double meta, double decorrido, SituacaoMeta esperada) =>
        Assert.Equal(esperada, Bsc.Avaliar(Bsc.De(i), (decimal)valor, (decimal)meta, (decimal)decorrido).Situacao);

    [Fact]
    public void Sem_valor_ou_sem_meta_nao_ha_julgamento()
    {
        Assert.Equal(SEM_DADOS, Bsc.Avaliar(Bsc.De(Indicador.TICKET), null, 100, 1).Situacao);
        Assert.Equal(SEM_META, Bsc.Avaliar(Bsc.De(Indicador.TICKET), 80, null, 1).Situacao);
    }

    [Fact]
    public void Comeca_pela_causa_e_nao_pelo_sintoma()
    {
        var fora = new[] { Indicador.FATURAMENTO, Indicador.RETORNO, Indicador.ESPERA, Indicador.AGENDADOS, Indicador.CUSTO_CONHECIDO }.ToDictionary(i => i, _ => FORA);
        // A agenda explica a espera, que explica o retorno, que explica o faturamento.
        Assert.Equal([Indicador.AGENDADOS, Indicador.CUSTO_CONHECIDO], Bsc.PorOndeComecar(fora));
    }

    [Fact]
    public void Todo_indicador_aparece_uma_vez_tres_por_perspectiva_e_sem_circulo()
    {
        Assert.Equal(Enum.GetValues<Indicador>().Order(), Bsc.Indicadores.Select(d => d.Indicador).Order());
        Assert.All(Bsc.Indicadores.GroupBy(d => d.Perspectiva), g => Assert.Equal(3, g.Count()));
        Assert.All(Bsc.Indicadores, d => Assert.DoesNotContain(d.Indicador, Bsc.Afetados(d.Indicador)));
    }
}
