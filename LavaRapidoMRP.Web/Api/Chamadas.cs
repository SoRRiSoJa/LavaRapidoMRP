using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Application.Seguranca;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Domain.Comum;
using Refit;

namespace LavaRapidoMRP.Web.Api;

public static class Chamadas
{
    /// <summary>Recusa da API vira Resultado. Sessão expirada e indisponibilidade continuam como exceção.</summary>
    public static async Task<Resultado<T>> Tentar<T>(Task<T> chamada)
    {
        try { return Resultado.De(await chamada); }
        catch (ApiException e) { return e.Erro; }
    }

    public static async Task<Resultado<Nada>> Tentar(Task chamada)
    {
        try { await chamada; return Nada.Valor; }
        catch (ApiException e) { return e.Erro; }
    }

    /// <summary>Nulo quando o registro não existe; outras falhas interrompem a página.</summary>
    public static async Task<T?> OuNulo<T>(Task<T> chamada) where T : class
    {
        try { return await chamada; }
        catch (ApiException e) when (e.Erro.Tipo == TipoErro.NaoEncontrado) { return null; }
    }

    public static StreamPart Arquivo(IFormFile arquivo) => new(arquivo.OpenReadStream(), arquivo.FileName is { Length: > 0 } nome ? nome : "arquivo", "application/octet-stream");

    public static async Task<IReadOnlyList<ProdutoResumo>> TodosProdutosAsync(this ILavaRapidoMRPApi api, TipoProduto[] tipos, CancellationToken ct)
    {
        var todos = new List<ProdutoResumo>();
        for (var pagina = 1; ; pagina++)
        {
            var parte = await api.ProdutosAsync(null, tipos, null, false, false, pagina, 200, ct);
            todos.AddRange(parte.Itens);
            if (pagina >= parte.TotalPaginas) return todos;
        }
    }

    // Cadastro com id opcional: POST quando novo, PUT quando existente.
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, SalvarCategoria c, CancellationToken ct) => c.Id is { } id ? api.AlterarCategoriaAsync(id, c, ct) : api.CriarCategoriaAsync(c, ct);
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, SalvarGrupo c, CancellationToken ct) => c.Id is { } id ? api.AlterarGrupoAsync(id, c, ct) : api.CriarGrupoAsync(c, ct);
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, SalvarContaCorrente c, CancellationToken ct) => c.Id is { } id ? api.AlterarContaAsync(id, c, ct) : api.CriarContaAsync(c, ct);
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, SalvarMeioPagamento c, CancellationToken ct) => c.Id is { } id ? api.AlterarMeioAsync(id, c, ct) : api.CriarMeioAsync(c, ct);
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, SalvarUsuario c, CancellationToken ct) => c.Id is { } id ? api.AlterarUsuarioAsync(id, c, ct) : api.CriarUsuarioAsync(c, ct);
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, string papel, SalvarParceiro c, CancellationToken ct) => c.Id is { } id ? api.AlterarParceiroAsync(papel, id, c, ct) : api.CriarParceiroAsync(papel, c, ct);
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, SalvarBox c, CancellationToken ct) => c.Id is { } id ? api.AlterarBoxAsync(id, c, ct) : api.CriarBoxAsync(c, ct);
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, SalvarCategoriaVeiculo c, CancellationToken ct) => c.Id is { } id ? api.AlterarCategoriaVeiculoAsync(id, c, ct) : api.CriarCategoriaVeiculoAsync(c, ct);
    public static Task<long> SalvarAsync(this ILavaRapidoMRPApi api, SalvarVeiculo c, CancellationToken ct) => c.Id is { } id ? api.AlterarVeiculoAsync(id, c, ct) : api.CriarVeiculoAsync(c, ct);
}
