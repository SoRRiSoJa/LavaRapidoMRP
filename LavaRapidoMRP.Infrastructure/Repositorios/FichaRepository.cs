using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Domain.Fichas;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class FichaRepository(SessaoDb db, IUsuarioAtual usuario) : IFichaRepository
{
    public async Task<GrafoFichas> CarregarGrafoAsync(CancellationToken ct)
    {
        var produtos = await db.ListarAsync<ProdutoLinha>("select id, descricao, tipo, unidade_medida, preco_custo from produto", null, ct);
        var itens = await db.ListarAsync<ItemLinha>("""
            select f.produto_id as pai_id, f.rendimento, i.produto_id, i.quantidade, i.unidade_medida, i.fator_perda
              from ficha_tecnica f join ficha_tecnica_item i on i.ficha_id = f.id where f.ativo order by f.produto_id, i.ordem
            """, null, ct);
        return new GrafoFichas(
            produtos.ToDictionary(p => p.Id, p => new Componente(p.Id, p.Descricao, p.Tipo, p.UnidadeMedida, p.PrecoCusto)),
            itens.GroupBy(i => i.PaiId).ToDictionary(g => g.Key, g => new FichaTecnica(g.Key, g.First().Rendimento,
                [.. g.Select(i => new ItemFicha(i.ProdutoId, i.Quantidade, i.UnidadeMedida, i.FatorPerda))])));
    }

    public Task<IReadOnlyList<FichaResumo>> ListarFichasAsync(string? busca, TipoProduto? tipo, CancellationToken ct) => db.ListarAsync<FichaResumo>("""
        select p.id as produto_id, p.codigo_referencia, p.descricao as produto, p.tipo, p.unidade_medida as unidade, f.versao, f.rendimento, f.custo_total, p.preco_venda,
               (select count(*)::int from ficha_tecnica_item i where i.ficha_id = f.id) as itens,
               case when p.tipo = 'FICHA' then (select string_agg(distinct u.nome, ', ' order by u.nome) from (
                   select s.descricao as nome from ficha_tecnica_item i join ficha_tecnica t on t.id = i.ficha_id and t.ativo join produto s on s.id = t.produto_id and s.ativo where i.produto_id = p.id
                   union select s.descricao from produto_categoria_veiculo e join produto s on s.id = e.produto_id and s.ativo where e.ficha_id = p.id) u) end as usada_em
          from produto p left join ficha_tecnica f on f.produto_id = p.id and f.ativo
         where p.ativo and p.tipo in ('SERVICO', 'PRE_PREPARO', 'FICHA') and (@tipo::text is null or p.tipo = @tipo)
           and (@busca::text is null or normalizar(p.descricao) like normalizar(@busca) or p.codigo_referencia ilike @busca)
         order by p.descricao
        """, new { busca = Sql.Contem(busca), tipo = tipo?.ToString() }, ct);

    public async Task<FichaDto?> ObterFichaAsync(long produtoId, CancellationToken ct)
    {
        var ficha = await db.ObterAsync<FichaDto>("""
            select f.id, f.produto_id, p.descricao as produto, p.tipo, p.unidade_medida as unidade, p.preco_venda, p.estoque_atual, f.versao, f.rendimento, p.duracao_min, (select custo_hora from parametros_sistema) as custo_hora,
                   f.tempo_preparo, f.modo_preparo, f.custo_total, f.criado_em
              from ficha_tecnica f join produto p on p.id = f.produto_id where f.produto_id = @produtoId and f.ativo
            """, new { produtoId }, ct);
        if (ficha is not null)
            ficha.Itens = await db.ListarAsync<FichaItemDto>("""
                select i.produto_id, p.descricao as produto, p.tipo, i.quantidade, i.unidade_medida, p.unidade_medida as unidade_estoque, i.fator_perda, i.custo,
                       p.estoque_atual, case when p.preco_custo > 0 then p.preco_custo else coalesce(s.custo_total / s.rendimento, 0) end as preco_custo
                  from ficha_tecnica_item i join produto p on p.id = i.produto_id
                  left join ficha_tecnica s on s.produto_id = i.produto_id and s.ativo
                 where i.ficha_id = @Id order by i.ordem
                """, new { ficha.Id }, ct);
        return ficha;
    }

    public async Task<long> SalvarFichaAsync(FichaTecnica f, IReadOnlyList<decimal> custos, int? tempoPreparo, string? modoPreparo, CancellationToken ct)
    {
        await db.ExecutarAsync("update ficha_tecnica set ativo = false where produto_id = @ProdutoId and ativo", new { f.ProdutoId }, ct);
        var id = await db.ValorAsync<long>("""
            insert into ficha_tecnica (produto_id, versao, rendimento, tempo_preparo, modo_preparo, custo_total, usuario_id)
            select @ProdutoId, coalesce(max(versao), 0) + 1, @Rendimento, @tempoPreparo, @modoPreparo, @custo, @usuarioId from ficha_tecnica where produto_id = @ProdutoId
            returning id
            """, new { f.ProdutoId, f.Rendimento, tempoPreparo, modoPreparo = Sql.Nulo(modoPreparo), custo = custos.Sum(), usuarioId = usuario.Id }, ct);
        foreach (var (item, i) in f.Itens.Select((x, i) => (x, i)))
            await db.ExecutarAsync("""
                insert into ficha_tecnica_item (ficha_id, produto_id, quantidade, unidade_medida, fator_perda, custo, ordem)
                values (@id, @ProdutoId, @Quantidade, @unidade, @FatorPerda, @custo, @ordem)
                """, new { id, item.ProdutoId, item.Quantidade, unidade = item.Unidade.ToString(), item.FatorPerda, custo = custos[i], ordem = i + 1 }, ct);
        return id;
    }

    public Task<bool> NomeEmUsoAsync(string nome, long? excetoId, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from produto where tipo = 'FICHA' and ativo and normalizar(descricao) = normalizar(@nome) and id is distinct from @excetoId)", new { nome = nome.Trim(), excetoId }, ct);

    public async Task<long> CriarFichaAsync(string nome, CancellationToken ct)
    {
        // Toda ficha com nome fica no mesmo grupo, criado na primeira vez.
        var grupo = await db.ObterAsync<long?>("select id from grupo where descricao = 'Fichas técnicas' order by id limit 1", null, ct)
            ?? await db.ValorAsync<long>("insert into grupo (descricao, categoria_id) select 'Fichas técnicas', id from categoria order by descricao <> 'Produção interna', id limit 1 returning id", null, ct);
        var id = await db.ValorAsync<long>("""
            insert into produto (codigo_referencia, descricao, tipo, unidade_medida, grupo_id)
            values ('P' || lpad(nextval('produto_codigo_seq')::text, 5, '0'), @nome, 'FICHA', 'UN', @grupo) returning id
            """, new { nome, grupo }, ct);
        await db.ExecutarAsync("insert into produto_tributacao (produto_id, situacao_tributaria) values (@id, 'NAO_INCIDENTE')", new { id }, ct);
        return id;
    }

    public Task RenomearAsync(long produtoId, string nome, CancellationToken ct) =>
        db.ExecutarAsync("update produto set descricao = @nome, atualizado_em = now() where id = @produtoId", new { produtoId, nome }, ct);

    public Task<string?> UsadaEmAsync(long produtoId, CancellationToken ct) => db.ObterAsync<string>("""
        select (select string_agg(distinct u.nome, ', ' order by u.nome) from (
                   select s.descricao as nome from ficha_tecnica_item i join ficha_tecnica t on t.id = i.ficha_id and t.ativo join produto s on s.id = t.produto_id and s.ativo where i.produto_id = p.id
                   union select s.descricao from produto_categoria_veiculo e join produto s on s.id = e.produto_id and s.ativo where e.ficha_id = p.id) u) from produto p where p.id = @produtoId
        """, new { produtoId }, ct);

    public Task InativarAsync(long produtoId, CancellationToken ct) => db.ExecutarAsync("update produto set ativo = false, atualizado_em = now() where id = @produtoId", new { produtoId }, ct);

    public async Task AtualizarCustosAsync(long produtoId, IReadOnlyDictionary<long, decimal> custoPorItem, CancellationToken ct)
    {
        await db.ExecutarAsync("""
            update ficha_tecnica_item i set custo = n.custo
              from ficha_tecnica f, unnest(@ids, @custos) as n (produto_id, custo)
             where f.id = i.ficha_id and f.produto_id = @produtoId and f.ativo and i.produto_id = n.produto_id
            """, new { produtoId, ids = custoPorItem.Keys.ToArray(), custos = custoPorItem.Values.ToArray() }, ct);
        await db.ExecutarAsync("update ficha_tecnica set custo_total = @total where produto_id = @produtoId and ativo", new { produtoId, total = custoPorItem.Values.Sum() }, ct);
    }

    public Task<long> InserirProducaoAsync(long fichaId, long produtoId, DateOnly data, DateOnly? validade, decimal previsto, decimal real, decimal custo, string? observacao, CancellationToken ct) =>
        db.ValorAsync<long>("""
            insert into producao (ficha_id, produto_id, data_producao, validade, rendimento_previsto, rendimento_real, custo_total, observacao, usuario_id)
            values (@fichaId, @produtoId, @data, @validade::date, @previsto, @real, @custo, @observacao, @usuarioId) returning id
            """, new { fichaId, produtoId, data, validade, previsto, real, custo, observacao = Sql.Nulo(observacao), usuarioId = usuario.Id }, ct);

    public Task<Pagina<ProducaoDto>> ListarProducoesAsync(DateOnly? de, DateOnly? ate, long? produtoId, Paginacao pagina, CancellationToken ct) => db.PaginarAsync<ProducaoDto>("""
        r.id, r.data_producao, r.validade, r.produto_id, p.descricao as produto, p.unidade_medida as unidade, r.rendimento_previsto, r.rendimento_real, r.custo_total, r.observacao,
        u.login as usuario
        """, """
        from producao r join produto p on p.id = r.produto_id join usuario u on u.id = r.usuario_id
        where (@de::date is null or r.data_producao >= @de) and (@ate::date is null or r.data_producao <= @ate) and (@produtoId::bigint is null or r.produto_id = @produtoId)
        """, "r.data_producao desc, r.id desc", new DynamicParameters(new { de, ate, produtoId }), pagina, ct);

    public Task<IReadOnlyList<ComboItemDto>> ItensComboAsync(long comboId, CancellationToken ct) => db.ListarAsync<ComboItemDto>("""
        select i.etapa, i.etapa_descricao, i.produto_id, p.descricao as produto, i.quantidade, i.valor_adicional, p.preco_custo, p.tipo, p.duracao_min
          from combo_item i join produto p on p.id = i.produto_id where i.combo_id = @comboId order by i.etapa, i.id
        """, new { comboId }, ct);

    public async Task<ILookup<long, ComboItemDto>> CombosAsync(CancellationToken ct)
    {
        var combos = await db.ListarAsync<long>("select distinct i.combo_id from combo_item i join produto p on p.id = i.combo_id where p.ativo order by i.combo_id", null, ct);
        var itens = new List<(long Combo, ComboItemDto Item)>();
        foreach (var combo in combos) itens.AddRange((await ItensComboAsync(combo, ct)).Select(i => (combo, i)));
        return itens.ToLookup(x => x.Combo, x => x.Item);
    }

    public async Task SubstituirItensComboAsync(long comboId, IReadOnlyList<ComboItemEntrada> itens, CancellationToken ct)
    {
        await db.ExecutarAsync("delete from combo_item where combo_id = @comboId", new { comboId }, ct);
        foreach (var i in itens)
            await db.ExecutarAsync("""
                insert into combo_item (combo_id, etapa, etapa_descricao, produto_id, quantidade, valor_adicional)
                values (@comboId, @Etapa, @descricao, @ProdutoId, @Quantidade, @ValorAdicional)
                """, new { comboId, i.Etapa, descricao = i.EtapaDescricao.Trim(), i.ProdutoId, i.Quantidade, i.ValorAdicional }, ct);
    }

    public Task<IReadOnlyList<long>> CombosComProdutosAsync(IReadOnlyCollection<long> produtoIds, CancellationToken ct) =>
        db.ListarAsync<long>("select distinct combo_id from combo_item where produto_id = any(@ids) order by combo_id", new { ids = produtoIds.ToArray() }, ct);

    private sealed class ProdutoLinha
    {
        public long Id { get; init; }
        public string Descricao { get; init; } = "";
        public TipoProduto Tipo { get; init; }
        public UnidadeMedida UnidadeMedida { get; init; }
        public decimal PrecoCusto { get; init; }
    }

    private sealed class ItemLinha
    {
        public long PaiId { get; init; }
        public decimal Rendimento { get; init; }
        public long ProdutoId { get; init; }
        public decimal Quantidade { get; init; }
        public UnidadeMedida UnidadeMedida { get; init; }
        public decimal FatorPerda { get; init; }
    }
}
