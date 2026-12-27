using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LavaRapidoMRP.API.Comum;

public static class Perfis
{
    public const string Gerencia = "ADMINISTRADOR";
    public const string Administracao = "ADMINISTRADOR";
    public const string Equipe = "ATENDENTE,ADMINISTRADOR";
}

[Authorize(Roles = Perfis.Equipe)]
[ApiController, Route("api/v1/[controller]"), Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
public abstract class ApiController(ISender mediator) : ControllerBase
{
    /// <summary>Executa a requisição e traduz o Resultado para HTTP.</summary>
    protected async Task<ActionResult<T>> Enviar<T>(IRequest<Resultado<T>> requisicao, CancellationToken ct)
    {
        var resultado = await mediator.Send(requisicao, ct);
        if (!resultado.Sucesso) return Falha(resultado.Erro!);
        return typeof(T) == typeof(Nada) ? NoContent() : Ok(resultado.Valor);
    }

    protected ObjectResult Falha(Erro erro)
    {
        var status = erro.Tipo switch
        {
            TipoErro.Validacao => StatusCodes.Status400BadRequest,
            TipoErro.NaoEncontrado => StatusCodes.Status404NotFound,
            TipoErro.Conflito => StatusCodes.Status409Conflict,
            TipoErro.NaoAutorizado => erro.Codigo == "credenciais_invalidas" ? StatusCodes.Status401Unauthorized : StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status422UnprocessableEntity
        };
        var problema = new ProblemDetails { Status = status, Title = erro.Mensagem, Type = $"urn:lavarapido:{erro.Codigo}" };
        if (erro.Campos is not null) problema.Extensions["campos"] = erro.Campos;
        return StatusCode(status, problema);
    }

    protected static Paginacao Pagina(int pagina, int tamanho) => new(pagina, tamanho);
}
