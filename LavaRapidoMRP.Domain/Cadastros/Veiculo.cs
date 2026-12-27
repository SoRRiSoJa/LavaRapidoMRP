using LavaRapidoMRP.Domain.Comum;

namespace LavaRapidoMRP.Domain.Cadastros;

/// <summary>Quanto o tipo e o tamanho do veículo pesam no preço, no consumo de produto e no tempo. As fichas são escritas para fator 1.</summary>
public sealed record CategoriaVeiculo(long Id, TipoVeiculo Tipo, string Descricao, decimal FatorPreco, decimal FatorConsumo, decimal FatorTempo);

/// <summary>Valor próprio de um serviço em uma categoria. O que estiver nulo segue o fator.</summary>
/// <param name="FichaId">Ficha com nome usada nesta categoria, no lugar da ficha do serviço. As quantidades dela já são as do veículo: o fator de consumo não se aplica.</param>
public sealed record ExcecaoCategoria(long CategoriaId, decimal? PrecoVenda, int? DuracaoMin, long? FichaId = null);

public static class TabelaPreco
{
    /// <summary>Mercadoria tem preço único. Serviço e combo seguem a categoria do veículo, em reais inteiros para facilitar o troco.</summary>
    public static decimal Preco(TipoProduto tipo, decimal precoBase, CategoriaVeiculo? categoria, ExcecaoCategoria? excecao, decimal adicional = 0)
    {
        if (tipo is not (TipoProduto.SERVICO or TipoProduto.COMBO) || categoria is null) return precoBase + adicional;
        var fator = categoria.FatorPreco;
        if (excecao?.PrecoVenda is { } proprio) return proprio + (fator == 1 ? adicional : Inteiro(adicional * fator));
        return fator == 1 ? precoBase + adicional : Inteiro((precoBase + adicional) * fator);
    }

    public static int Duracao(int minutosBase, CategoriaVeiculo? categoria, ExcecaoCategoria? excecao) =>
        excecao?.DuracaoMin ?? (int)Math.Ceiling(minutosBase * (categoria?.FatorTempo ?? 1));

    /// <summary>Só serviço gasta mais produto em veículo maior; mercadoria sai inteira.</summary>
    public static decimal Consumo(TipoProduto tipo, CategoriaVeiculo? categoria) => tipo == TipoProduto.SERVICO ? categoria?.FatorConsumo ?? 1 : 1;

    private static decimal Inteiro(decimal valor) => Math.Round(valor, 0, MidpointRounding.AwayFromZero);
}

public static class Placa
{
    private const int Tamanho = 7;

    /// <summary>Só letras e números, em maiúsculas: "abc-1d23" vira "ABC1D23".</summary>
    public static string? Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var limpa = new string([.. texto.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit)]);
        return limpa.Length == 0 ? null : limpa;
    }

    /// <summary>Padrão antigo (ABC1234) ou Mercosul (ABC1D23). Carro, moto e caminhão usam o mesmo formato.</summary>
    public static bool Valida(string? texto) => Normalizar(texto) is { Length: Tamanho } p
        && p[..3].All(char.IsAsciiLetterUpper) && char.IsAsciiDigit(p[3]) && char.IsAsciiLetterOrDigit(p[4]) && char.IsAsciiDigit(p[5]) && char.IsAsciiDigit(p[6]);

    /// <summary>
    /// Ajusta uma leitura óptica ao formato brasileiro: onde só cabe letra, 0 é O; onde só cabe número, O é 0.
    /// Aceita trocar um caractere só: com dois, a frase "Novo HB20" no lugar da placa virava NOV0H82.
    /// </summary>
    /// <returns>A placa e se precisou de ajuste; nulo quando a leitura não é uma placa.</returns>
    public static (string Placa, bool Ajustada)? Corrigir(string? lida)
    {
        if (Normalizar(lida) is not { Length: >= Tamanho } p) return null;
        // Uma janela já válida vale mais que uma ajustada: o "BR" da tarja às vezes entra na leitura.
        var janelas = Enumerable.Range(0, p.Length - Tamanho + 1).Select(i => p.Substring(i, Tamanho)).ToList();
        if (janelas.FirstOrDefault(Valida) is { } exata) return (exata, false);
        var ajustada = janelas.Select(j => (Lida: j, Placa: Ajustar(j))).FirstOrDefault(x => Valida(x.Placa) && x.Lida.Zip(x.Placa).Count(c => c.First != c.Second) == 1).Placa;
        return ajustada is null ? null : (ajustada, true);
    }

    private static string Ajustar(string p) => new([.. p.Select((c, i) => i < 3 ? Letra(c) : i == 4 ? c : Numero(c))]);

    private static char Letra(char c) => c switch { '0' => 'O', '1' => 'I', '2' => 'Z', '4' => 'A', '5' => 'S', '6' => 'G', '7' => 'T', '8' => 'B', _ => c };
    private static char Numero(char c) => c switch { 'O' or 'Q' or 'D' => '0', 'I' or 'L' => '1', 'Z' => '2', 'A' => '4', 'S' => '5', 'G' => '6', 'T' => '7', 'B' => '8', _ => c };
}
