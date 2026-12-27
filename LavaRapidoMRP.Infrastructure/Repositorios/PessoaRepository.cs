using LavaRapidoMRP.Application.Cadastros;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class PessoaRepository(SessaoDb db) : IPessoaRepository
{
    private static string Tabela(Papel papel) => papel switch
    {
        Papel.CLIENTE => "cliente",
        Papel.FORNECEDOR => "fornecedor",
        Papel.ENTREGADOR => "entregador",
        _ => throw new ArgumentOutOfRangeException(nameof(papel))
    };

    public Task<Pagina<PessoaResumo>> ListarParceirosAsync(Papel papel, string? busca, bool incluirInativos, Paginacao pagina, CancellationToken ct)
    {
        var cliente = papel == Papel.CLIENTE;
        var colunas = $"""
            p.id, p.nome, p.nome_fantasia, case when length(p.documento) = 11 then '***' || substr(p.documento, 4, 6) || '**' else p.documento end as documento, p.email, p.celular, p.telefone,
            c.nome || '/' || c.uf as cidade, r.ativo, {(papel == Papel.ENTREGADOR ? "r.valor_corrida" : "0::numeric as valor_corrida")}
            {(cliente ? """
            , (select string_agg(concat_ws(' ', x.modelo, x.placa), ', ' order by x.id) from cliente_veiculo l join veiculo x on x.id = l.veiculo_id where l.cliente_id = p.id and l.ate is null) as veiculos,
              (select max(v.aberta_em) from venda v where v.cliente_id = p.id and v.status <> 'CANCELADA') as ultima_visita
            """ : "")}
            """;
        var origem = $"""
            from {Tabela(papel)} r join pessoa p on p.id = r.pessoa_id left join cidade c on c.id = p.cidade_id
            where (r.ativo or @incluirInativos) and p.anonimizada_em is null
              and (@busca::text is null or normalizar(p.nome) like normalizar(@busca) or normalizar(p.nome_fantasia) like normalizar(@busca)
                   or p.documento like @codigo or p.celular like @codigo or p.telefone like @codigo
                   {(cliente ? "or exists (select 1 from cliente_veiculo l join veiculo x on x.id = l.veiculo_id where l.cliente_id = p.id and l.ate is null and x.placa like @codigo)" : "")})
            """;
        return db.PaginarAsync<PessoaResumo>(colunas, origem, "p.nome, p.id", new DynamicParameters(new { busca = Sql.Contem(busca), codigo = Sql.Contem(Documento.Normalizar(busca)), incluirInativos }), pagina, ct);
    }

    public async Task<ParceiroDto?> ObterParceiroAsync(Papel papel, long id, CancellationToken ct)
    {
        var dados = await db.ObterAsync<PapelLinha>($"""
            select r.observacao, r.ativo, {(papel == Papel.ENTREGADOR ? "r.valor_corrida" : "0::numeric as valor_corrida")}
              from {Tabela(papel)} r join pessoa p on p.id = r.pessoa_id where r.pessoa_id = @id and p.anonimizada_em is null
            """, new { id }, ct);
        if (dados is null) return null;
        var pessoa = await db.ObterAsync<PessoaDados>("select p.*, c.uf from pessoa p left join cidade c on c.id = p.cidade_id where p.id = @id", new { id }, ct);
        return new ParceiroDto(id, pessoa!, dados.Observacao, dados.Ativo, dados.ValorCorrida);
    }

    public Task<long?> IdPorDocumentoAsync(string documento, CancellationToken ct) => db.ObterAsync<long?>("select id from pessoa where documento = @documento", new { documento }, ct);

    public async Task<(long Id, string Nome)?> ClientePorCelularAsync(string celular, CancellationToken ct)
    {
        var achados = await db.ListarAsync<(long Id, string Nome)>(
            "select p.id, p.nome from pessoa p join cliente c on c.pessoa_id = p.id where p.celular = @celular and c.ativo order by p.id limit 1", new { celular }, ct);
        return achados.Count == 0 ? null : achados[0];
    }

    public Task<bool> TemPapelAsync(Papel papel, long id, CancellationToken ct) => db.ValorAsync<bool>(
        $"select exists (select 1 from {Tabela(papel)} r join pessoa p on p.id = r.pessoa_id where r.pessoa_id = @id and p.anonimizada_em is null)", new { id }, ct);

    public Task<long> SalvarPessoaAsync(long? id, PessoaDados d, CancellationToken ct)
    {
        var documento = Documento.Normalizar(d.Documento);
        return db.ValorAsync<long>(id is null
            ? """
              insert into pessoa (natureza, nome, nome_fantasia, documento, inscricao_estadual, celular, telefone, email, endereco, numero, complemento, bairro, cep, cidade_id, latitude, longitude)
              values (@natureza, @nome, @nomeFantasia, @documento, @ie, @celular, @telefone, @email, @endereco, @numero, @complemento, @bairro, @cep, @CidadeId, @Latitude, @Longitude)
              returning id
              """
            : """
              update pessoa set natureza = @natureza, nome = @nome, nome_fantasia = @nomeFantasia, documento = @documento, inscricao_estadual = @ie, celular = @celular, telefone = @telefone, email = @email,
                     endereco = @endereco, numero = @numero, complemento = @complemento, bairro = @bairro, cep = @cep, cidade_id = @CidadeId, latitude = @Latitude, longitude = @Longitude, atualizado_em = now()
               where id = @id returning id
              """, new
        {
            id, natureza = documento?.Length == 14 ? "J" : "F", nome = d.Nome.Trim(), nomeFantasia = Sql.Nulo(d.NomeFantasia), documento, ie = Sql.Nulo(d.InscricaoEstadual),
            celular = Documento.SoDigitos(d.Celular), telefone = Documento.SoDigitos(d.Telefone), email = Sql.Nulo(d.Email), endereco = Sql.Nulo(d.Endereco), numero = Sql.Nulo(d.Numero),
            complemento = Sql.Nulo(d.Complemento), bairro = Sql.Nulo(d.Bairro), cep = Documento.SoDigitos(d.Cep), d.CidadeId, d.Latitude, d.Longitude
        }, ct);
    }

    public Task SalvarParceiroAsync(Papel papel, long pessoaId, string? observacao, decimal valorCorrida, CancellationToken ct) => db.ExecutarAsync(papel == Papel.ENTREGADOR
        ? """
          insert into entregador (pessoa_id, observacao, valor_corrida) values (@pessoaId, @observacao, @valorCorrida)
          on conflict (pessoa_id) do update set observacao = excluded.observacao, valor_corrida = excluded.valor_corrida
          """
        : $"insert into {Tabela(papel)} (pessoa_id, observacao) values (@pessoaId, @observacao) on conflict (pessoa_id) do update set observacao = excluded.observacao",
        new { pessoaId, observacao = Sql.Nulo(observacao), valorCorrida }, ct);

    private sealed class PapelLinha { public string? Observacao { get; init; } public bool Ativo { get; init; } public decimal ValorCorrida { get; init; } }
}
