using System.Globalization;
using System.Text;
using LavaRapidoMRP.Domain.Comum;

namespace LavaRapidoMRP.Domain.Financeiro;

/// <summary>Pix estático do Banco Central (BR Code): o texto do copia e cola, que é o mesmo do QR Code.</summary>
public static class Pix
{
    public const int MaximoNome = 25, MaximoCidade = 15, MaximoChave = 77;

    /// <summary>A chave no formato registrado no Banco Central, ou nulo quando não serve para o tipo.</summary>
    public static string? Normalizar(TipoChavePix tipo, string? texto)
    {
        var t = texto?.Trim() ?? "";
        switch (tipo)
        {
            case TipoChavePix.CPF: return Documento.Normalizar(t) is { Length: 11 } cpf && Documento.CpfValido(cpf) ? cpf : null;
            case TipoChavePix.CNPJ: return Documento.Normalizar(t) is { Length: 14 } cnpj && Documento.CnpjValido(cnpj) ? cnpj : null;
            case TipoChavePix.CELULAR:
                var numero = Documento.SoDigitos(t);
                if (numero is { Length: 13 } && numero.StartsWith("55", StringComparison.Ordinal)) numero = numero[2..];
                return Telefones.Celular(numero) ? $"+55{numero}" : null;
            case TipoChavePix.EMAIL:
                var arroba = t.IndexOf('@');
                return t.Length <= MaximoChave && arroba > 0 && arroba == t.LastIndexOf('@') && t.IndexOf('.', arroba) > arroba + 1 && !t.EndsWith('.')
                    && t.All(c => char.IsAscii(c) && c > ' ') ? t.ToLowerInvariant() : null;
            case TipoChavePix.ALEATORIA: return Guid.TryParse(t, out var g) ? g.ToString("D") : null;
            default: return null;
        }
    }

    /// <summary>O valor vai travado no código: quem paga não precisa digitar.</summary>
    public static string CopiaECola(string chave, string recebedor, string cidade, decimal valor)
    {
        var nome = Limpar(recebedor, MaximoNome);
        var local = Limpar(cidade, MaximoCidade);
        var corpo = new StringBuilder()
            .Append(Campo("00", "01"))
            .Append(Campo("26", Campo("00", "br.gov.bcb.pix") + Campo("01", chave)))
            .Append(Campo("52", "0000")).Append(Campo("53", "986"));
        if (valor > 0) corpo.Append(Campo("54", valor.ToString("0.00", CultureInfo.InvariantCulture)));
        // "***": sem identificador. Há banco que recusa Pix estático com um identificador que ele não gerou.
        corpo.Append(Campo("58", "BR")).Append(Campo("59", nome)).Append(Campo("60", local)).Append(Campo("62", Campo("05", "***"))).Append("6304");
        return corpo.Append(Crc(corpo.ToString())).ToString();
    }

    /// <summary>Sem acento nem símbolo, que alguns bancos recusam, e no tamanho que o padrão aceita.</summary>
    public static string Limpar(string texto, int maximo)
    {
        var limpo = new StringBuilder();
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(c)) limpo.Append(c);
            else if (limpo.Length > 0 && limpo[^1] != ' ') limpo.Append(' ');
        }
        var s = limpo.ToString();
        return (s.Length > maximo ? s[..maximo] : s).Trim();
    }

    private static string Campo(string id, string valor) => $"{id}{valor.Length:00}{valor}";

    // CRC-16/CCITT-FALSE, como pede o padrão.
    private static string Crc(string texto)
    {
        var crc = 0xFFFF;
        foreach (var b in Encoding.ASCII.GetBytes(texto))
        {
            crc ^= b << 8;
            for (var i = 0; i < 8; i++) crc = ((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1) & 0xFFFF;
        }
        return crc.ToString("X4", CultureInfo.InvariantCulture);
    }
}
