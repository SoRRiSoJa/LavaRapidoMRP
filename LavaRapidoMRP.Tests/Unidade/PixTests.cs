using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.Financeiro;

namespace LavaRapidoMRP.Tests.Unidade;

public sealed class PixTests
{
    private const string Aleatoria = "123e4567-e12b-12d1-a456-426655440000";

    /// <summary>Exemplo publicado no Manual de Padrões do Banco Central, com o dígito verificador dele.</summary>
    [Fact]
    public void Codigo_sem_valor_e_igual_ao_exemplo_do_banco_central() =>
        Assert.Equal("00020126580014br.gov.bcb.pix0136123e4567-e12b-12d1-a456-4266554400005204000053039865802BR5913Fulano de Tal6008BRASILIA62070503***63041D3D",
            Pix.CopiaECola(Aleatoria, "Fulano de Tal", "BRASILIA", 0));

    [Fact]
    public void Valor_vai_com_ponto_e_dois_decimais_e_nomes_sem_acento_no_tamanho_do_padrao()
    {
        var codigo = Pix.CopiaECola(Aleatoria, "Lava-Rápido São João & Irmãos Ltda.", "Presidente Prudente", 1234.5m);
        Assert.Contains("54071234.50", codigo);
        Assert.Contains("5925Lava Rapido Sao Joao Irma", codigo);
        Assert.Contains("6015Presidente Prud", codigo);
        Assert.All(codigo, c => Assert.True(char.IsAscii(c)));
    }

    [Theory]
    [InlineData(TipoChavePix.CPF, "529.982.247-25", "52998224725")]
    [InlineData(TipoChavePix.CPF, "529.982.247-26", null)]
    [InlineData(TipoChavePix.CNPJ, "11.222.333/0001-81", "11222333000181")]
    [InlineData(TipoChavePix.CNPJ, "52998224725", null)]
    [InlineData(TipoChavePix.CELULAR, "(18) 99999-1234", "+5518999991234")]
    [InlineData(TipoChavePix.CELULAR, "+55 18 99999-1234", "+5518999991234")]
    [InlineData(TipoChavePix.CELULAR, "(18) 3222-1234", null)]
    [InlineData(TipoChavePix.EMAIL, " Loja@Exemplo.com.br ", "loja@exemplo.com.br")]
    [InlineData(TipoChavePix.EMAIL, "loja", null)]
    [InlineData(TipoChavePix.ALEATORIA, "123E4567-E12B-12D1-A456-426655440000", Aleatoria)]
    [InlineData(TipoChavePix.ALEATORIA, "123", null)]
    [InlineData(TipoChavePix.ALEATORIA, null, null)]
    public void Chave_e_gravada_no_formato_do_banco_central(TipoChavePix tipo, string? texto, string? esperado) => Assert.Equal(esperado, Pix.Normalizar(tipo, texto));
}
