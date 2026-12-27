namespace LavaRapidoMRP.Domain.Comum;

/// <summary>Telefone brasileiro: DDD e número, só dígitos no banco.</summary>
public static class Telefones
{
    public static bool Valido(string? texto) => Documento.SoDigitos(texto) is { Length: 10 or 11 } d && d[0] != '0' && d[1] != '0';

    public static bool Celular(string? texto) => Valido(texto) && Documento.SoDigitos(texto) is { Length: 11 } d && d[2] == '9';
}
