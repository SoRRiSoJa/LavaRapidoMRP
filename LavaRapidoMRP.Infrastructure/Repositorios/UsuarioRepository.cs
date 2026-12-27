using LavaRapidoMRP.Application.Seguranca;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class UsuarioRepository(SessaoDb db) : IUsuarioRepository
{
    public Task<UsuarioCredencial?> BuscarPorLoginAsync(string login, CancellationToken ct) =>
        db.ObterAsync<UsuarioCredencial>("select id, login, senha_hash, nivel, ativo from usuario where lower(login) = lower(@login)", new { login }, ct);

    public Task<IReadOnlyList<UsuarioDto>> ListarAsync(CancellationToken ct) => db.ListarAsync<UsuarioDto>("select id, login, nivel, ativo from usuario order by login", null, ct);

    public Task<bool> LoginEmUsoAsync(string login, long? excetoId, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from usuario where lower(login) = lower(@login) and id is distinct from @excetoId)", new { login, excetoId }, ct);

    public Task<int> ContarAdministradoresAsync(long? excetoId, CancellationToken ct) => db.ValorAsync<int>(
        "select count(*)::int from usuario where nivel = 'ADMINISTRADOR' and ativo and id is distinct from @excetoId", new { excetoId }, ct);

    public Task<long> InserirAsync(string login, string senhaHash, NivelAcesso nivel, CancellationToken ct) => db.ValorAsync<long>(
        "insert into usuario (login, senha_hash, nivel) values (@login, @senhaHash, @nivel) returning id",
        new { login, senhaHash, nivel = nivel.ToString() }, ct);

    public async Task<bool> AtualizarAsync(long id, string login, string? senhaHash, NivelAcesso nivel, bool ativo, CancellationToken ct) =>
        await db.ExecutarAsync("""
            update usuario set login = @login, senha_hash = coalesce(@senhaHash, senha_hash), nivel = @nivel, ativo = @ativo
             where id = @id
            """, new { id, login, senhaHash, nivel = nivel.ToString(), ativo }, ct) == 1;
}
