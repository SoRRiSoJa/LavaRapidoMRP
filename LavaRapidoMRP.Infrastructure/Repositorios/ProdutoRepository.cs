using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Domain.Cadastros;
using LavaRapidoMRP.Domain.Fichas;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class ProdutoRepository(SessaoDb db, IUsuarioAtual usuario) : IProdutoRepository
{
    internal const string ColunasEntidade = "id, codigo_referencia, descricao, tipo, unidade_medida, preco_custo, preco_venda, duracao_min, estoque_atual, ativo";

    public Task<Pagina<ProdutoResumo>> ListarAsync(FiltroProduto f, Paginacao pagina, CancellationToken ct)
    {
        var p = new DynamicParameters(new
        {
            busca = Sql.Contem(f.Busca), tipos = f.Tipos is { Length: > 0 } t ? t.Select(x => x.ToString()).ToArray() : null, f.GrupoId, f.EstoqueBaixo, f.IncluirInativos
        });
        return db.PaginarAsync<ProdutoResumo>("""
            p.id, p.codigo_referencia, p.descricao, p.tipo, p.unidade_medida, g.descricao as grupo, p.preco_custo, p.preco_venda, p.duracao_min, p.estoque_atual, p.estoque_minimo, p.ativo,
            exists (select 1 from ficha_tecnica f where f.produto_id = p.id and f.ativo) or exists (select 1 from combo_item c where c.combo_id = p.id) as tem_composicao
            """, """
            from produto p join grupo g on g.id = p.grupo_id
            where (p.ativo or @IncluirInativos)
              and (@busca::text is null or normalizar(p.descricao) like normalizar(@busca) or p.codigo_referencia ilike @busca or p.gtin like @busca)
              and (case when @tipos::text[] is null then p.tipo <> 'FICHA' else p.tipo = any(@tipos::text[]) end)
              and (@GrupoId::bigint is null or p.grupo_id = @GrupoId)
              and (not @EstoqueBaixo or p.estoque_atual < p.estoque_minimo)
            """, "p.descricao, p.id", p, pagina, ct);
    }

    public async Task<ProdutoDados?> ObterAsync(long id, CancellationToken ct)
    {
        var produto = await db.ObterAsync<ProdutoDados>("select * from produto where id = @id", new { id }, ct);
        if (produto is null) return null;
        produto.Tributacao = await db.ObterAsync<TributacaoDto>("select * from produto_tributacao where produto_id = @id", new { id }, ct) ?? new();
        produto.Excecoes = [.. (await db.ListarAsync<ExcecaoLinha>("select * from produto_categoria_veiculo where produto_id = @id order by categoria_id", new { id }, ct)).Select(e => e.Excecao)];
        return produto;
    }

    public Task<bool> FichasProntasAsync(IReadOnlyCollection<long> ids, CancellationToken ct) => db.ValorAsync<bool>(
        "select count(*) = cardinality(@ids) from produto p where p.id = any(@ids) and p.tipo = 'FICHA' and p.ativo and exists (select 1 from ficha_tecnica f where f.produto_id = p.id and f.ativo)", new { ids = ids.ToArray() }, ct);

    public async Task<IReadOnlyDictionary<long, ExcecaoCategoria>> ExcecoesAsync(long[] produtoIds, long categoriaId, CancellationToken ct) =>
        (await db.ListarAsync<ExcecaoLinha>("select * from produto_categoria_veiculo where produto_id = any(@produtoIds) and categoria_id = @categoriaId", new { produtoIds, categoriaId }, ct))
        .ToDictionary(e => e.ProdutoId, e => e.Excecao);

    public Task<IReadOnlyList<ProdutoVendavel>> VendaveisAsync(CancellationToken ct) => db.ListarAsync<ProdutoVendavel>("""
        with procura as (  -- o grupo mais pedido aparece primeiro: menos rolagem no celular
            select p.grupo_id, count(*) as vezes from venda_item i join produto p on p.id = i.produto_id
             where not i.cancelado and i.lancado_em > now() - interval '60 days' group by p.grupo_id)
        select p.id, p.codigo_referencia, p.descricao, p.tipo, g.descricao as grupo, p.preco_venda, p.duracao_min, p.estoque_atual from produto p join grupo g on g.id = p.grupo_id left join procura m on m.grupo_id = g.id
         where p.ativo and p.preco_venda > 0 and p.tipo in ('SERVICO', 'COMBO', 'MERCADORIA') and (p.tipo <> 'COMBO' or exists (select 1 from combo_item c where c.combo_id = p.id))
         order by array_position(array['SERVICO', 'COMBO', 'MERCADORIA'], p.tipo::text), coalesce(m.vezes, 0) desc, g.descricao, p.preco_venda, p.descricao
        """, null, ct);

    public Task<Produto?> BuscarAsync(long id, CancellationToken ct) => db.ObterAsync<Produto>($"select {ColunasEntidade} from produto where id = @id", new { id }, ct);

    public Task<bool> CodigoEmUsoAsync(string codigo, long? excetoId, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from produto where codigo_referencia = @codigo and id is distinct from @excetoId)", new { codigo = codigo.Trim(), excetoId }, ct);

    public Task<bool> TemHistoricoAsync(long id, CancellationToken ct) => db.ValorAsync<bool>("""
        select exists (select 1 from movimento_estoque where produto_id = @id) or exists (select 1 from ficha_tecnica where produto_id = @id)
            or exists (select 1 from ficha_tecnica_item where produto_id = @id) or exists (select 1 from combo_item where produto_id = @id or combo_id = @id)
            or exists (select 1 from venda_item where produto_id = @id) or exists (select 1 from produto where id = @id and estoque_atual <> 0)
        """, new { id }, ct);

    public async Task<long> SalvarAsync(ProdutoDados d, CancellationToken ct)
    {
        var p = new
        {
            d.Id, codigo = Sql.Nulo(d.CodigoReferencia), descricao = d.Descricao.Trim(), gtin = Sql.Nulo(d.Gtin), tipo = d.Tipo.ToString(), unidade = d.UnidadeMedida.ToString(),
            d.QtdeEmbalagem, ncm = Sql.Nulo(d.Ncm), d.PrecoCusto, d.PrecoVenda, d.EstoqueMinimo, d.GrupoId, d.Ativo, duracao = d.Tipo == TipoProduto.SERVICO ? d.DuracaoMin : 0
        };
        // Custo de pré-preparo, ficha e combo é calculado; só insumo e mercadoria aceitam valor digitado.
        var id = await db.ValorAsync<long>(d.Id is null
            ? """
              insert into produto (codigo_referencia, descricao, gtin, tipo, unidade_medida, qtde_embalagem, ncm, preco_custo, preco_venda, estoque_minimo, grupo_id, duracao_min)
              values (coalesce(@codigo, 'P' || lpad(nextval('produto_codigo_seq')::text, 5, '0')), @descricao, @gtin, @tipo, @unidade, @QtdeEmbalagem, @ncm,
                      case when @tipo in ('INSUMO', 'MERCADORIA') then @PrecoCusto else 0 end, @PrecoVenda, @EstoqueMinimo, @GrupoId, @duracao)
              returning id
              """
            : """
              update produto set codigo_referencia = coalesce(@codigo, codigo_referencia), descricao = @descricao, gtin = @gtin, tipo = @tipo, unidade_medida = @unidade,
                     qtde_embalagem = @QtdeEmbalagem, ncm = @ncm, preco_custo = case when @tipo in ('INSUMO', 'MERCADORIA') then @PrecoCusto else preco_custo end,
                     preco_venda = @PrecoVenda, estoque_minimo = @EstoqueMinimo, grupo_id = @GrupoId, duracao_min = @duracao, ativo = @Ativo, atualizado_em = now()
               where id = @Id returning id
              """, p, ct);
        var t = d.Tributacao;
        await db.ExecutarAsync("""
            insert into produto_tributacao (produto_id, percentual_pis, cst_pis, cfop, cst_cofins, percentual_cofins, csosn, aliquota_csosn, cest,
                                            aliquota_icms, aliquota_federal, aliquota_estadual, aliquota_municipal, situacao_tributaria)
            values (@id, @PercentualPis, @cstPis, @cfop, @cstCofins, @PercentualCofins, @csosn, @AliquotaCsosn, @cest,
                    @AliquotaIcms, @AliquotaFederal, @AliquotaEstadual, @AliquotaMunicipal, @situacao)
            on conflict (produto_id) do update set percentual_pis = excluded.percentual_pis, cst_pis = excluded.cst_pis, cfop = excluded.cfop,
                cst_cofins = excluded.cst_cofins, percentual_cofins = excluded.percentual_cofins, csosn = excluded.csosn, aliquota_csosn = excluded.aliquota_csosn,
                cest = excluded.cest, aliquota_icms = excluded.aliquota_icms, aliquota_federal = excluded.aliquota_federal,
                aliquota_estadual = excluded.aliquota_estadual, aliquota_municipal = excluded.aliquota_municipal, situacao_tributaria = excluded.situacao_tributaria
            """, new
        {
            id, t.PercentualPis, cstPis = Sql.Nulo(t.CstPis), cfop = Sql.Nulo(t.Cfop), cstCofins = Sql.Nulo(t.CstCofins), t.PercentualCofins, csosn = Sql.Nulo(t.Csosn),
            t.AliquotaCsosn, cest = Sql.Nulo(t.Cest), t.AliquotaIcms, t.AliquotaFederal, t.AliquotaEstadual, t.AliquotaMunicipal, situacao = t.SituacaoTributaria.ToString()
        }, ct);
        await db.ExecutarAsync("delete from produto_categoria_veiculo where produto_id = @id", new { id }, ct);
        if (d.Tipo is TipoProduto.SERVICO or TipoProduto.COMBO)
            foreach (var e in d.Excecoes.Where(e => e.PrecoVenda is not null || (d.Tipo == TipoProduto.SERVICO && (e.DuracaoMin is not null || e.FichaId is not null))))
                await db.ExecutarAsync("insert into produto_categoria_veiculo (produto_id, categoria_id, preco_venda, duracao_min, ficha_id) values (@id, @CategoriaId, @PrecoVenda, @minutos, @ficha)",
                    new { id, e.CategoriaId, e.PrecoVenda, minutos = d.Tipo == TipoProduto.SERVICO ? e.DuracaoMin : null, ficha = d.Tipo == TipoProduto.SERVICO ? e.FichaId : null }, ct);
        return id;
    }

    public async Task<IReadOnlyDictionary<long, Produto>> TravarAsync(IEnumerable<long> ids, CancellationToken ct) =>
        (await db.ListarAsync<Produto>($"select {ColunasEntidade} from produto where id = any(@ids) order by id for update", new { ids = ids.Distinct().ToArray() }, ct))
        .ToDictionary(p => p.Id);

    public Task GravarSaldoAsync(Produto p, CancellationToken ct) => db.ExecutarAsync(
        "update produto set estoque_atual = @EstoqueAtual, preco_custo = @PrecoCusto, atualizado_em = now() where id = @Id", new { p.Id, p.EstoqueAtual, p.PrecoCusto }, ct);

    public Task AtualizarCustoAsync(long id, decimal custo, CancellationToken ct) =>
        db.ExecutarAsync("update produto set preco_custo = @custo, atualizado_em = now() where id = @id and preco_custo <> @custo", new { id, custo }, ct);

    public Task RegistrarMovimentoAsync(MovimentoEstoque m, CancellationToken ct) => db.ExecutarAsync("""
        insert into movimento_estoque (produto_id, tipo, origem, quantidade, saldo_apos, custo_unitario, motivo, venda_item_id, producao_id, nota_fiscal_id, usuario_id)
        values (@ProdutoId, @tipo, @origem, @Quantidade, @SaldoApos, @CustoUnitario, @Motivo, @VendaItemId, @ProducaoId, @NotaFiscalId, @usuarioId)
        """, new
    {
        m.ProdutoId, tipo = m.Tipo.ToString(), origem = m.Origem.ToString(), m.Quantidade, m.SaldoApos, m.CustoUnitario, m.Motivo, m.VendaItemId, m.ProducaoId, m.NotaFiscalId,
        usuarioId = usuario.Id
    }, ct);

    public async Task<IReadOnlyList<Consumo>> ConsumoDoItemAsync(long vendaItemId, CancellationToken ct) => [.. (await db.ListarAsync<(long Id, decimal Quantidade)>("""
        select produto_id, sum(case tipo when 'SAIDA' then quantidade else -quantidade end) from movimento_estoque
         where venda_item_id = @vendaItemId group by produto_id
        having sum(case tipo when 'SAIDA' then quantidade else -quantidade end) > 0 order by produto_id
        """, new { vendaItemId }, ct)).Select(x => new Consumo(x.Id, x.Quantidade))];

    public Task<Pagina<MovimentoDto>> MovimentosAsync(long? produtoId, OrigemMovimento? origem, DateOnly? de, DateOnly? ate, Paginacao pagina, CancellationToken ct) =>
        db.PaginarAsync<MovimentoDto>("""
            m.id, m.criado_em, m.produto_id, p.descricao as produto, p.unidade_medida as unidade, m.tipo, m.origem, m.quantidade, m.saldo_apos, m.custo_unitario, m.motivo,
            u.login as usuario
            """, """
            from movimento_estoque m join produto p on p.id = m.produto_id join usuario u on u.id = m.usuario_id
            where (@produtoId::bigint is null or m.produto_id = @produtoId) and (@origem::text is null or m.origem = @origem)
              and (@de::date is null or m.criado_em >= @de::date) and (@ate::date is null or m.criado_em < @ate::date + 1)
            """, "m.id desc", new DynamicParameters(new { produtoId, origem = origem?.ToString(), de, ate }), pagina, ct);

    private sealed class ExcecaoLinha
    {
        public long ProdutoId { get; init; }
        public long CategoriaId { get; init; }
        public decimal? PrecoVenda { get; init; }
        public int? DuracaoMin { get; init; }
        public long? FichaId { get; init; }
        public ExcecaoCategoria Excecao => new(CategoriaId, PrecoVenda, DuracaoMin, FichaId);
    }
}
