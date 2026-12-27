using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Cadastros;
using Npgsql;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class VeiculoRepository(SessaoDb db) : IVeiculoRepository
{
    private const string Colunas = """
        v.id, v.placa, v.marca, v.modelo, v.cor, v.ano, v.categoria_id, c.descricao as categoria, c.tipo, v.observacao, v.ativo,
        (select string_agg(p.nome, ', ' order by l.desde) from cliente_veiculo l join pessoa p on p.id = l.cliente_id where l.veiculo_id = v.id and l.ate is null) as clientes,
        (select max(s.aberta_em) from venda s where s.veiculo_id = v.id and s.status <> 'CANCELADA') as ultima_visita,
        (select count(*)::int from venda s where s.veiculo_id = v.id and s.status <> 'CANCELADA') as visitas
        """;

    public Task<IReadOnlyList<CategoriaVeiculoDto>> CategoriasAsync(CancellationToken ct) => db.ListarAsync<CategoriaVeiculoDto>("""
        select c.id, c.tipo, c.descricao, c.ordem, c.fator_preco, c.fator_consumo, c.fator_tempo, c.ativo, (select count(*)::int from veiculo v where v.categoria_id = c.id) as veiculos
          from categoria_veiculo c order by c.ordem, c.descricao
        """, null, ct);

    public async Task<CategoriaVeiculo?> CategoriaAsync(long id, CancellationToken ct) => await db.ObterAsync<CategoriaVeiculoDto>("select * from categoria_veiculo where id = @id", new { id }, ct) is { } c
        ? new CategoriaVeiculo(c.Id, c.Tipo, c.Descricao, c.FatorPreco, c.FatorConsumo, c.FatorTempo)
        : null;

    public async Task<Resultado<long>> SalvarCategoriaAsync(SalvarCategoriaVeiculo c, CancellationToken ct)
    {
        try
        {
            var id = await db.ObterAsync<long?>(c.Id is null
                ? "insert into categoria_veiculo (tipo, descricao, ordem, fator_preco, fator_consumo, fator_tempo) values (@tipo, @descricao, @Ordem, @FatorPreco, @FatorConsumo, @FatorTempo) returning id"
                : """
                  update categoria_veiculo set tipo = @tipo, descricao = @descricao, ordem = @Ordem, fator_preco = @FatorPreco, fator_consumo = @FatorConsumo, fator_tempo = @FatorTempo
                   where id = @Id returning id
                  """, new { c.Id, tipo = c.Tipo.ToString(), descricao = c.Descricao.Trim(), c.Ordem, c.FatorPreco, c.FatorConsumo, c.FatorTempo }, ct);
            return id is { } salvo ? salvo : Erro.NaoEncontrado("Categoria de veículo");
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Erro.Conflito("registro_duplicado", "Já existe uma categoria de veículo com este nome.");
        }
    }

    public Task<Pagina<VeiculoResumo>> ListarAsync(string? busca, long? clienteId, bool incluirInativos, Paginacao pagina, CancellationToken ct) => db.PaginarAsync<VeiculoResumo>(Colunas, """
        from veiculo v join categoria_veiculo c on c.id = v.categoria_id
        where (v.ativo or @incluirInativos)
          and (@clienteId::bigint is null or exists (select 1 from cliente_veiculo l where l.veiculo_id = v.id and l.cliente_id = @clienteId and l.ate is null))
          and (@busca::text is null or v.placa like @placa or normalizar(concat_ws(' ', v.marca, v.modelo, v.cor)) like normalizar(@busca)
               or exists (select 1 from cliente_veiculo l join pessoa p on p.id = l.cliente_id where l.veiculo_id = v.id and l.ate is null and normalizar(p.nome) like normalizar(@busca)))
        """, "v.modelo, v.id", new DynamicParameters(new { busca = Sql.Contem(busca), placa = Sql.Contem(Placa.Normalizar(busca)), clienteId, incluirInativos }), pagina, ct);

    public Task<VeiculoResumo?> ObterAsync(long id, CancellationToken ct) =>
        db.ObterAsync<VeiculoResumo>($"select {Colunas} from veiculo v join categoria_veiculo c on c.id = v.categoria_id where v.id = @id", new { id }, ct);

    public Task<VeiculoResumo?> PorPlacaAsync(string placa, CancellationToken ct) =>
        db.ObterAsync<VeiculoResumo>($"select {Colunas} from veiculo v join categoria_veiculo c on c.id = v.categoria_id where v.placa = @placa", new { placa }, ct);

    public Task<IReadOnlyList<ClienteVinculado>> ClientesAsync(long veiculoId, CancellationToken ct) => db.ListarAsync<ClienteVinculado>("""
        select p.id, p.nome, p.celular, l.desde from cliente_veiculo l join pessoa p on p.id = l.cliente_id
         where l.veiculo_id = @veiculoId and l.ate is null and p.anonimizada_em is null order by l.desde desc
        """, new { veiculoId }, ct);

    public Task<IReadOnlyList<VisitaDto>> VisitasAsync(long? veiculoId, long? clienteId, int limite, CancellationToken ct) => db.ListarAsync<VisitaDto>("""
        select s.id as venda_id, s.aberta_em as em, s.cliente_id, p.nome as cliente, concat_ws(' ', v.modelo, v.placa) as veiculo, coalesce(x.servicos, '') as servicos, x.total, s.status, h.quilometragem, h.avarias
          from venda s join pessoa p on p.id = s.cliente_id join vw_venda_valor x on x.venda_id = s.id left join veiculo v on v.id = s.veiculo_id left join checkin h on h.venda_id = s.id
         where s.status <> 'CANCELADA' and (@veiculoId::bigint is null or s.veiculo_id = @veiculoId) and (@clienteId::bigint is null or s.cliente_id = @clienteId)
         order by s.aberta_em desc, s.id desc limit @limite
        """, new { veiculoId, clienteId, limite }, ct);

    public Task<long> SalvarAsync(long? id, VeiculoDados d, CancellationToken ct) => db.ValorAsync<long>(id is null
        ? "insert into veiculo (placa, marca, modelo, cor, ano, categoria_id, observacao) values (@placa, @marca, @modelo, @cor, @Ano, @CategoriaId, @observacao) returning id"
        : """
          update veiculo set placa = @placa, marca = coalesce(@marca, marca), modelo = @modelo, cor = coalesce(@cor, cor), ano = coalesce(@Ano, ano), categoria_id = @CategoriaId,
                 observacao = coalesce(@observacao, observacao), ativo = true
           where id = @id returning id
          """, new { id, placa = Placa.Normalizar(d.Placa), marca = Sql.Nulo(d.Marca), modelo = d.Modelo.Trim(), cor = Sql.Nulo(d.Cor), d.Ano, d.CategoriaId, observacao = Sql.Nulo(d.Observacao) }, ct);

    public Task VincularAsync(long clienteId, long veiculoId, CancellationToken ct) => db.ExecutarAsync("""
        insert into cliente_veiculo (cliente_id, veiculo_id) values (@clienteId, @veiculoId)
        on conflict (cliente_id, veiculo_id) do update set ate = null, desde = now() where cliente_veiculo.ate is not null
        """, new { clienteId, veiculoId }, ct);

    public async Task<bool> DesvincularAsync(long clienteId, long veiculoId, CancellationToken ct) =>
        await db.ExecutarAsync("update cliente_veiculo set ate = now() where cliente_id = @clienteId and veiculo_id = @veiculoId and ate is null", new { clienteId, veiculoId }, ct) == 1;

    public Task<bool> VinculadoAsync(long clienteId, long veiculoId, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from cliente_veiculo where cliente_id = @clienteId and veiculo_id = @veiculoId and ate is null)", new { clienteId, veiculoId }, ct);
}

public sealed class CheckInRepository(SessaoDb db, IUsuarioAtual usuario) : ICheckInRepository
{
    public Task InserirAsync(long vendaId, long veiculoId, long clienteId, long? agendamentoId, DadosEntrada e, CancellationToken ct) => db.ExecutarAsync("""
        insert into checkin (venda_id, veiculo_id, cliente_id, agendamento_id, origem, placa_lida, confianca, quilometragem, avarias, usuario_id)
        values (@vendaId, @veiculoId, @clienteId, @agendamentoId, @origem, @placa, @Confianca, @Quilometragem, @avarias, @usuarioId)
        """, new { vendaId, veiculoId, clienteId, agendamentoId, origem = e.Origem.ToString(), placa = Placa.Normalizar(e.PlacaLida), e.Confianca, e.Quilometragem, avarias = Sql.Nulo(e.Avarias), usuarioId = usuario.Id }, ct);

    public Task<Pagina<CheckInResumo>> ListarAsync(string? busca, DateOnly? de, DateOnly? ate, Paginacao pagina, CancellationToken ct) => db.PaginarAsync<CheckInResumo>("""
        h.id, h.criado_em, h.venda_id, v.placa, v.modelo, k.descricao as categoria, p.nome as cliente, h.origem, h.confianca, h.agendamento_id is not null as agendado, h.avarias
        """, """
        from checkin h join veiculo v on v.id = h.veiculo_id join venda s on s.id = h.venda_id join categoria_veiculo k on k.id = s.categoria_veiculo_id join pessoa p on p.id = h.cliente_id
        where (@busca::text is null or v.placa like @placa or normalizar(p.nome) like normalizar(@busca) or normalizar(v.modelo) like normalizar(@busca))
          and (@de::date is null or h.criado_em >= @de::date) and (@ate::date is null or h.criado_em < @ate::date + 1)
        """, "h.id desc", new DynamicParameters(new { busca = Sql.Contem(busca), placa = Sql.Contem(Placa.Normalizar(busca)), de, ate }), pagina, ct);
}
