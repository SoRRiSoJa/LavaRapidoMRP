using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.Fichas;

namespace LavaRapidoMRP.Tests.Unidade;

public sealed class ComposicaoTests
{
    private const long Shampoo = 1, Agua = 2, Diluido = 3, Lavagem = 4, Aromatizante = 5, Pacote = 6;

    // 1 L de shampoo a 40,00; 1 L de água a 0,02. O diluído rende 2.000 ml; a lavagem usa 500 ml dele.
    private static Composicao Montar(decimal custoDiluido = 0, params FichaTecnica[] extras)
    {
        var produtos = new Componente[]
        {
            new(Shampoo, "Shampoo concentrado", TipoProduto.INSUMO, UnidadeMedida.L, 40), new(Agua, "Água", TipoProduto.INSUMO, UnidadeMedida.L, 0.02m),
            new(Diluido, "Shampoo diluído", TipoProduto.PRE_PREPARO, UnidadeMedida.ML, custoDiluido), new(Lavagem, "Lavagem simples", TipoProduto.SERVICO, UnidadeMedida.UN, 0),
            new(Aromatizante, "Aromatizante", TipoProduto.MERCADORIA, UnidadeMedida.UN, 5), new(Pacote, "Lavagem perfumada", TipoProduto.SERVICO, UnidadeMedida.UN, 0)
        }.ToDictionary(p => p.Id);
        var fichas = new FichaTecnica[]
        {
            new(Diluido, 2000, [new(Shampoo, 20, UnidadeMedida.ML, 1.1m), new(Agua, 2, UnidadeMedida.L, 1)]),
            new(Lavagem, 1, [new(Diluido, 500, UnidadeMedida.ML, 1)]),
            new(Pacote, 1, [new(Lavagem, 1, UnidadeMedida.UN, 1), new(Aromatizante, 1, UnidadeMedida.UN, 1)])
        }.Concat(extras).ToLookup(f => f.ProdutoId).ToDictionary(g => g.Key, g => g.Last());
        return new Composicao(produtos, fichas);
    }

    [Fact]
    public void Servico_consome_a_solucao_pronta_e_nao_o_concentrado() =>
        Assert.Equal([new Consumo(Diluido, 1500)], Montar().Explodir(Lavagem, 3).Valor);

    [Fact]
    public void Servico_dentro_de_servico_soma_o_que_cada_um_gasta() =>
        Assert.Equal([new Consumo(Diluido, 1000), new Consumo(Aromatizante, 2)], Montar().Explodir(Pacote, 2).Valor);

    [Fact]
    public void Veiculo_maior_gasta_mais_produto() =>
        Assert.Equal([new Consumo(Diluido, 650)], Montar().Explodir(Lavagem, 1, 1.3m).Valor);

    [Fact]
    public void Custo_converte_a_unidade_e_aplica_a_perda()
    {
        var ficha = new FichaTecnica(Diluido, 2000, [new(Shampoo, 20, UnidadeMedida.ML, 1.1m), new(Agua, 2, UnidadeMedida.L, 1)]);
        // 0,020 L × 1,1 × 40 = 0,88; 2 L × 0,02 = 0,04.
        Assert.Equal([0.88m, 0.04m], Montar().CustearItens(ficha).Valor);
    }

    [Theory]
    [InlineData(0, 0.23)] // nunca preparado: receita, 0,92 / 2000 × 500
    [InlineData(0.001, 0.5)] // já preparado: custo médio real
    public void Solucao_usa_o_custo_real_quando_existe(double custoDiluido, double esperado) =>
        Assert.Equal((decimal)esperado, Montar((decimal)custoDiluido).CustearItens(new FichaTecnica(Lavagem, 1, [new(Diluido, 500, UnidadeMedida.ML, 1)])).Valor.Sum(), 6);

    [Fact]
    public void Detecta_ciclo_direto_e_indireto()
    {
        var c = Montar();
        Assert.True(c.FormaCiclo(new FichaTecnica(Lavagem, 1, [new(Lavagem, 1, UnidadeMedida.UN, 1)])));
        Assert.True(c.FormaCiclo(new FichaTecnica(Lavagem, 1, [new(Pacote, 1, UnidadeMedida.UN, 1)])));
        Assert.False(c.FormaCiclo(new FichaTecnica(Pacote, 1, [new(Lavagem, 1, UnidadeMedida.UN, 1)])));
    }

    [Fact]
    public void Unidade_de_outra_grandeza_e_recusada()
    {
        var r = Montar(0, new FichaTecnica(Lavagem, 1, [new(Shampoo, 200, UnidadeMedida.G, 1)])).Explodir(Lavagem, 1);
        Assert.Equal("unidade_incompativel", r.Erro!.Codigo);
    }

    [Fact]
    public void Servico_sem_ficha_nao_gasta_nada_e_pode_ser_vendido()
    {
        var c = new Composicao(new Dictionary<long, Componente> { [Lavagem] = new(Lavagem, "Lavagem", TipoProduto.SERVICO, UnidadeMedida.UN, 0) }, new Dictionary<long, FichaTecnica>());
        Assert.Empty(c.Explodir(Lavagem, 1).Valor);
    }
}
