using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Domain.Fichas;

namespace LavaRapidoMRP.Tests.Unidade;

public sealed class PainelTests
{
    [Fact]
    public void Matriz_cruza_popularidade_e_margem()
    {
        // Média ponderada da margem: (100×5 + 90×20 + 10×30 + 10×2) ÷ 210 = 12,48. Corte de popularidade: 70% de 210 ÷ 4 = 36,75.
        var classes = MatrizServicos.Classificar([Lavagem(100, 5), Lavagem(90, 20), Lavagem(10, 30), Lavagem(10, 2)]);
        Assert.Equal([ClasseServico.POPULAR, ClasseServico.ESTRELA, ClasseServico.OPORTUNIDADE, ClasseServico.REVER], classes);
    }

    [Fact]
    public void Matriz_nao_compara_bebida_com_lavagem()
    {
        var classes = MatrizServicos.Classificar([Lavagem(50, 30), Lavagem(50, 20), new("Bebidas", 80, 80 * 7, 80 * 3), new("Bebidas", 80, 80 * 7, 80 * 4)]);
        Assert.Equal(ClasseServico.ESTRELA, classes[2]);
        Assert.Equal(ClasseServico.POPULAR, classes[3]);
    }

    [Fact]
    public void Matriz_vazia_ou_com_um_so_produto_nao_quebra()
    {
        Assert.Empty(MatrizServicos.Classificar([]));
        Assert.Equal([ClasseServico.ESTRELA], MatrizServicos.Classificar([Lavagem(1, 10)]));
    }

    [Theory]
    [InlineData(PeriodoPainel.HOJE, 1, 7, 4)]
    [InlineData(PeriodoPainel.SETE_DIAS, 7, 7, 1)]
    [InlineData(PeriodoPainel.QUATRO_SEMANAS, 28, 28, 1)]
    public void Recorte_recua_semanas_inteiras(PeriodoPainel periodo, int dias, int passo, int anteriores)
    {
        var r = RecortePainel.De(periodo, new DateOnly(2026, 12, 25));
        Assert.Equal((dias, passo, anteriores), (r.Dias, r.Passo, r.Anteriores));
        Assert.Equal(0, r.Passo % 7);
    }

    [Fact]
    public void Media_ignora_dias_fechados_e_janelas_sem_historico()
    {
        var media = VendasPainel.Media([
            new() { Recuo = 1, Coberta = true, Faturamento = 100, FaturamentoInteiro = 300, Carros = 4, FaturamentoCarros = 100 },
            new() { Recuo = 2, Coberta = true, Faturamento = 0, FaturamentoInteiro = 0 },               // casa fechada
            new() { Recuo = 3, Coberta = true, Faturamento = 0, FaturamentoInteiro = 100 },              // abriu mais tarde
            new() { Recuo = 4, Coberta = false, Faturamento = 900, FaturamentoInteiro = 900, Carros = 9 }])!;
        Assert.Equal((50m, 200m, 25m), (media.Faturamento, media.FaturamentoInteiro, media.TicketPorCarro));
        Assert.Null(VendasPainel.Media([new() { Recuo = 1, Coberta = false, FaturamentoInteiro = 10 }]));
    }

    [Fact]
    public void Indicadores_sem_vendas_ficam_vazios()
    {
        var v = new VendasPainel();
        Assert.Equal((null, null, null, null, null), (v.TicketPorCarro, v.PorHoraDeBox, v.Permanencia, v.PctInsumos, v.TaxaCancelamento));
    }

    private static DesempenhoProduto Lavagem(decimal quantidade, decimal margem) => new("Lavagens", quantidade, quantidade * (margem + 10), quantidade * 10);
}
