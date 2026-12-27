using QRCoder;

namespace LavaRapidoMRP.Web.Comum;

/// <summary>Como a loja alcança o sistema pela rede. O instalador preenche o endereço, que o contêiner não tem como descobrir.</summary>
public sealed class RedeOpcoes
{
    public const string Secao = "Rede";
    /// <summary>Endereço que o celular abre no Wi-Fi, como http://192.168.0.10:5290.</summary>
    public string? Url { get; init; }
    public bool AtrasDeProxy { get; init; }

    public string EnderecoPara(HttpRequest pedido) => string.IsNullOrWhiteSpace(Url) ? $"{pedido.Scheme}://{pedido.Host}" : Url.TrimEnd('/');

    /// <summary>Imagem PNG, para baixar e anexar em uma conversa.</summary>
    public static string QrPng(string texto)
    {
        using var gerador = new QRCodeGenerator();
        using var dados = gerador.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M);
        return "data:image/png;base64," + Convert.ToBase64String(new PngByteQRCode(dados).GetGraphic(10));
    }

    public static string Qr(string texto)
    {
        using var gerador = new QRCodeGenerator();
        using var dados = gerador.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M);
        return "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(new SvgQRCode(dados).GetGraphic(8)));
    }
}
