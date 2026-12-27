using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Vendas;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class VendaRepository(SessaoDb db, IUsuarioAtual usuario) : IVendaRepository
{
    public Task<IReadOnlyList<BoxDto>> BoxesAsync(CancellationToken ct) => db.ListarAsync<BoxDto>("select id, nome, ativo from box order by nome", null, ct);

    public Task<IReadOnlyList<CartaoGaragem>> EmAndamentoAsync(CancellationToken ct) => db.ListarAsync<CartaoGaragem>("""
        select v.id as venda_id, v.cliente_id, p.nome as cliente, p.celular, v.veiculo_id, c.placa, c.modelo, c.cor, k.descricao as categoria, k.tipo as tipo_veiculo, v.etapa, v.box_id, b.nome as box,
               v.aberta_em, v.prometida_para, v.iniciada_em, v.pronta_em, v.entregue_em, x.minutos, x.servicos, x.total, x.recebido,
               exists (select 1 from corrida r where r.venda_id = v.id and r.tipo = 'DEVOLUCAO' and r.status in ('PENDENTE', 'EM_ROTA', 'FALHOU')) as devolver
          from venda v join pessoa p on p.id = v.cliente_id join vw_venda_valor x on x.venda_id = v.id
          left join veiculo c on c.id = v.veiculo_id left join categoria_veiculo k on k.id = v.categoria_veiculo_id left join box b on b.id = v.box_id
         where v.status = 'ABERTA' order by coalesce(v.prometida_para, v.aberta_em), v.id
        """, null, ct);

    public async Task<VendaDto?> ObterAsync(long id, CancellationToken ct)
    {
        var venda = await db.ObterAsync<VendaCabecalho>("""
            select v.id, v.cliente_id, p.nome as cliente, p.celular, v.veiculo_id, c.placa, c.modelo, c.cor, v.categoria_veiculo_id, k.descricao as categoria, b.nome as box, v.status, v.etapa,
                   v.taxa_leva_traz, v.observacao, v.aberta_em, v.prometida_para, v.iniciada_em, v.pronta_em, v.entregue_em, v.fechada_em, v.motivo, u.login as usuario,
                   h.agendamento_id, h.quilometragem, h.avarias
              from venda v join pessoa p on p.id = v.cliente_id join usuario u on u.id = v.usuario_id
              left join veiculo c on c.id = v.veiculo_id left join categoria_veiculo k on k.id = v.categoria_veiculo_id left join box b on b.id = v.box_id left join checkin h on h.venda_id = v.id
             where v.id = @id
            """, new { id }, ct);
        if (venda is null) return null;
        var itens = await db.ListarAsync<VendaItemDto>("""
            select i.id, i.produto_id, p.codigo_referencia, p.descricao as produto, p.tipo, i.quantidade, i.preco_unitario, i.duracao_min, i.observacao, i.cancelado, i.lancado_em, u.login as usuario,
                   (select string_agg(pe.descricao, ', ' order by pe.descricao) from venda_item_escolha e join produto pe on pe.id = e.produto_id where e.venda_item_id = i.id) as escolhas
              from venda_item i join produto p on p.id = i.produto_id join usuario u on u.id = i.usuario_id where i.venda_id = @id order by i.id
            """, new { id }, ct);
        var pagamentos = await db.ListarAsync<PagamentoDto>("""
            select m.descricao as meio_pagamento, max(t.total_parcelas) as parcelas, sum(t.valor_bruto) as valor
              from titulo t join meio_pagamento m on m.id = t.meio_pagamento_id where t.venda_id = @id and t.status <> 'CANCELADO' group by m.id, t.criado_em order by t.criado_em
            """, new { id }, ct);
        var corridas = await db.ListarAsync<CorridaResumo>($"{CorridaRepository.Consulta} where r.venda_id = @id order by r.id", new { id }, ct);
        return new VendaDto(venda, itens, pagamentos, corridas);
    }

    public Task<Pagina<VendaResumo>> ListarAsync(FiltroVenda f, Paginacao pagina, CancellationToken ct) => db.PaginarAsync<VendaResumo>("""
        v.id, v.aberta_em, v.fechada_em, p.nome as cliente, c.placa, c.modelo, x.servicos, v.status, v.etapa, x.total
        """, """
        from venda v join pessoa p on p.id = v.cliente_id join vw_venda_valor x on x.venda_id = v.id left join veiculo c on c.id = v.veiculo_id
        where (@busca::text is null or normalizar(p.nome) like normalizar(@busca) or c.placa like @placa or p.celular like @placa or v.id::text = @numero)
          and (@status::text is null or v.status = @status) and (@De::date is null or v.aberta_em >= @De::date) and (@Ate::date is null or v.aberta_em < @Ate::date + 1)
        """, "v.id desc", new DynamicParameters(new
    {
        busca = Sql.Contem(f.Busca), placa = Sql.Contem(Documento.Normalizar(f.Busca)), numero = f.Busca?.Trim(), status = f.Status?.ToString(), f.De, f.Ate
    }), pagina, ct);

    public async Task<Venda?> TravarAsync(long id, CancellationToken ct)
    {
        if (await db.ObterAsync<long?>("select id from venda where id = @id for update", new { id }, ct) is null) return null;
        // Lido depois da trava: enxerga o que a transação concorrente acabou de confirmar.
        var venda = (await db.ObterAsync<Venda>("""
            select v.id, v.cliente_id, v.veiculo_id, v.categoria_veiculo_id, v.box_id, v.status, v.etapa, v.aberta_em, v.prometida_para, v.iniciada_em, v.pronta_em, v.entregue_em, v.taxa_leva_traz, v.motivo,
                   coalesce((select sum(t.valor_bruto) from titulo t where t.venda_id = v.id and t.status <> 'CANCELADO'), 0) as recebido
              from venda v where v.id = @id
            """, new { id }, ct))!;
        venda.Itens = await db.ListarAsync<ItemVenda>("""
            select i.id, i.produto_id, p.tipo, i.quantidade, i.preco_unitario, i.duracao_min, i.cancelado from venda_item i join produto p on p.id = i.produto_id where i.venda_id = @id order by i.id
            """, new { id }, ct);
        return venda;
    }

    public Task<long?> AbertaDoVeiculoAsync(long veiculoId, CancellationToken ct) =>
        db.ObterAsync<long?>("select id from venda where veiculo_id = @veiculoId and status = 'ABERTA' and etapa <> 'ENTREGUE'", new { veiculoId }, ct);

    public Task<int> MinutosNaFilaAsync(CancellationToken ct) => db.ValorAsync<int>("""
        select coalesce(ceil(sum(case v.etapa when 'LAVANDO' then greatest(x.minutos - extract(epoch from now() - v.iniciada_em) / 60, 0) else x.minutos end) / (select simultaneos from parametros_sistema)), 0)::int
          from venda v join vw_venda_valor x on x.venda_id = v.id where v.status = 'ABERTA' and v.etapa in ('FILA', 'LAVANDO')
        """, null, ct);

    public async Task<(bool Existe, long? VendaId)> SituacaoBoxAsync(long boxId, CancellationToken ct) =>
        await db.ObterAsync<long?>("select id from box where id = @boxId and ativo for update", new { boxId }, ct) is null
            ? (false, null)
            : (true, await db.ObterAsync<long?>("select id from venda where box_id = @boxId and status = 'ABERTA' and etapa = 'LAVANDO'", new { boxId }, ct));

    public Task<long> AbrirAsync(long clienteId, long? veiculoId, long? categoriaVeiculoId, DateTime? prometidaPara, string? observacao, decimal taxaLevaTraz, CancellationToken ct) => db.ValorAsync<long>("""
        insert into venda (cliente_id, veiculo_id, categoria_veiculo_id, etapa, prometida_para, observacao, taxa_leva_traz, usuario_id)
        values (@clienteId, @veiculoId, @categoriaVeiculoId, case when @veiculoId::bigint is not null then 'FILA' end, @prometidaPara::timestamptz, @observacao, @taxaLevaTraz, @usuarioId) returning id
        """, new { clienteId, veiculoId, categoriaVeiculoId, prometidaPara, observacao = Sql.Nulo(observacao), taxaLevaTraz, usuarioId = usuario.Id }, ct);

    public async Task<long> InserirItemAsync(long vendaId, ItemCotado item, CancellationToken ct)
    {
        var id = await db.ValorAsync<long>("""
            insert into venda_item (venda_id, produto_id, quantidade, preco_unitario, duracao_min, observacao, usuario_id)
            values (@vendaId, @produtoId, @Quantidade, @Preco, @DuracaoMin, @observacao, @usuarioId) returning id
            """, new { vendaId, produtoId = item.Produto.Id, item.Quantidade, item.Preco, item.DuracaoMin, observacao = Sql.Nulo(item.Observacao), usuarioId = usuario.Id }, ct);
        foreach (var e in item.Escolhas)
            await db.ExecutarAsync("insert into venda_item_escolha (venda_item_id, produto_id, quantidade) values (@id, @ProdutoId, @Quantidade)", new { id, e.ProdutoId, e.Quantidade }, ct);
        return id;
    }

    public Task AdiarPromessaAsync(long vendaId, DateTime? prometidaPara, CancellationToken ct) =>
        db.ExecutarAsync("update venda set prometida_para = @prometidaPara::timestamptz where id = @vendaId", new { vendaId, prometidaPara }, ct);

    public Task GravarCustoAsync(long itemId, decimal custoUnitario, CancellationToken ct) =>
        db.ExecutarAsync("update venda_item set custo_unitario = @custoUnitario where id = @itemId", new { itemId, custoUnitario }, ct);

    public Task<decimal> CustoUnitarioAsync(long itemId, CancellationToken ct) => db.ValorAsync<decimal>("select custo_unitario from venda_item where id = @itemId", new { itemId }, ct);

    public async Task<IReadOnlyList<Escolha>> EscolhasAsync(long itemId, CancellationToken ct) =>
        [.. (await db.ListarAsync<(long Id, decimal Qtde)>("select produto_id, quantidade from venda_item_escolha where venda_item_id = @itemId order by produto_id", new { itemId }, ct))
            .Select(x => new Escolha(x.Id, x.Qtde))];

    public Task AlterarQuantidadeAsync(long itemId, decimal quantidade, CancellationToken ct) =>
        db.ExecutarAsync("update venda_item set quantidade = @quantidade where id = @itemId", new { itemId, quantidade }, ct);

    public Task CancelarItemAsync(long itemId, CancellationToken ct) => db.ExecutarAsync("update venda_item set cancelado = true where id = @itemId", new { itemId }, ct);

    public Task GravarEtapaAsync(Venda v, CancellationToken ct) => db.ExecutarAsync("""
        update venda set etapa = @etapa, box_id = @BoxId, iniciada_em = @IniciadaEm::timestamptz, pronta_em = @ProntaEm::timestamptz, entregue_em = @EntregueEm::timestamptz where id = @Id
        """, new { v.Id, etapa = v.Etapa?.ToString(), v.BoxId, v.IniciadaEm, v.ProntaEm, v.EntregueEm }, ct);

    public Task SomarTaxaAsync(long vendaId, decimal valor, CancellationToken ct) =>
        db.ExecutarAsync("update venda set taxa_leva_traz = taxa_leva_traz + @valor where id = @vendaId", new { vendaId, valor }, ct);

    public Task EncerrarAsync(Venda v, CancellationToken ct) => db.ExecutarAsync(
        "update venda set status = @status, valor_total = @Total, motivo = @Motivo, fechada_em = now() where id = @Id", new { v.Id, status = v.Status.ToString(), v.Total, v.Motivo }, ct);
}
