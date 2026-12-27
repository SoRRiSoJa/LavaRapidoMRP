using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Domain.Comum;

namespace LavaRapidoMRP.API.Comum;

public sealed class UsuarioAtual(IHttpContextAccessor contexto) : IUsuarioAtual
{
    private string Claim(string tipo) => contexto.HttpContext?.User.FindFirst(tipo)?.Value
        ?? throw new InvalidOperationException("Não há usuário autenticado neste contexto.");

    public long Id => long.Parse(Claim("sub"));
    public NivelAcesso Nivel => Enum.Parse<NivelAcesso>(Claim("role"));
}
