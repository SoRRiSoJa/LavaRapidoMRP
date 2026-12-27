using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Agenda;
using LavaRapidoMRP.Domain.Cadastros;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class AgendaRepository(SessaoDb db, IUsuarioAtual usuario) : IAgendaRepository
{
    private const string Resumo = """
        select a.id, a.inicio, a.fim, a.minutos, a.status, a.cliente_id, p.nome as cliente, p.celular, a.veiculo_id, v.placa, v.modelo, v.categoria_id, k.descricao as categoria,
               a.leva_traz, a.distancia_km, a.taxa_leva_traz, a.observacao, a.motivo, a.venda_id, i.servicos, i.total + a.taxa_leva_traz as total
          from agendamento a join pessoa p on p.id = a.cliente_id join veiculo v on v.id = a.veiculo_id join categoria_veiculo k on k.id = v.categoria_id
         cross join lateral (select coalesce(string_agg(d.descricao, ', ' order by x.id), '') as servicos, coalesce(sum(round(x.quantidade * x.preco_unitario, 2)), 0) as total
                               from agendamento_item x join produto d on d.id = x.produto_id where x.agendamento_id = a.id) i
        """;

    public async Task<ConfiguracaoAgenda> ConfiguracaoAsync(CancellationToken ct)
    {
        var p = await db.ObterAsync<ParametrosLinha>("select simultaneos, passo_agenda from parametros_sistema", null, ct);
        var semana = await db.ListarAsync<ExpedienteLinha>("select * from horario_funcionamento order by dia", null, ct);
        var bloqueios = await db.ListarAsync<BloqueioLinha>("select data, motivo from agenda_bloqueio where data >= current_date - 60 order by data", null, ct);
        return new ConfiguracaoAgenda(p!.Simultaneos, p.PassoAgenda, [.. semana.Select(e => new Expediente(e.Dia, Hora(e.Abre), Hora(e.Fecha), Hora(e.PausaInicio), Hora(e.PausaFim)))],
            [.. bloqueios.Select(b => new BloqueioAgenda(b.Data, b.Motivo))]);
    }

    public async Task SalvarConfiguracaoAsync(int simultaneos, int passo, IReadOnlyList<Expediente> semana, CancellationToken ct)
    {
        await db.ExecutarAsync("update parametros_sistema set simultaneos = @simultaneos, passo_agenda = @passo", new { simultaneos, passo }, ct);
        foreach (var e in semana)
            await db.ExecutarAsync("""
                insert into horario_funcionamento (dia, abre, fecha, pausa_inicio, pausa_fim) values (@Dia, @abre::time, @fecha::time, @pausaInicio::time, @pausaFim::time)
                on conflict (dia) do update set abre = excluded.abre, fecha = excluded.fecha, pausa_inicio = excluded.pausa_inicio, pausa_fim = excluded.pausa_fim
                """, new { e.Dia, abre = e.Abre?.ToTimeSpan(), fecha = e.Fecha?.ToTimeSpan(), pausaInicio = e.PausaInicio?.ToTimeSpan(), pausaFim = e.PausaFim?.ToTimeSpan() }, ct);
    }

    public Task BloquearAsync(BloqueioAgenda b, CancellationToken ct) =>
        db.ExecutarAsync("insert into agenda_bloqueio (data, motivo) values (@Data, @Motivo) on conflict (data) do update set motivo = excluded.motivo", new { b.Data, b.Motivo }, ct);

    public async Task<bool> DesbloquearAsync(DateOnly data, CancellationToken ct) => await db.ExecutarAsync("delete from agenda_bloqueio where data = @data", new { data }, ct) == 1;

    public async Task<IReadOnlyList<Ocupacao>> OcupacoesAsync(DateTime deUtc, DateTime ateUtc, long? excetoId, CancellationToken ct) => [.. (await db.ListarAsync<OcupacaoLinha>("""
        select * from (
            select inicio, fim from agendamento where status in ('AGENDADO', 'CONFIRMADO') and id is distinct from @excetoId::bigint
            union all
            -- carro que já chegou: o tempo medido, ou o previsto enquanto não terminou
            select coalesce(v.iniciada_em, v.prometida_para - make_interval(mins => x.minutos)), coalesce(v.pronta_em, greatest(v.prometida_para, now()))
              from venda v join vw_venda_valor x on x.venda_id = v.id where v.status <> 'CANCELADA' and v.veiculo_id is not null and v.aberta_em > @deUtc - interval '30 days'
        ) o where o.inicio < @ateUtc and o.fim > @deUtc and o.fim > o.inicio
        """, new { deUtc, ateUtc, excetoId }, ct)).Select(o => new Ocupacao(o.Inicio, o.Fim))];

    public Task<IReadOnlyList<AgendamentoResumo>> ListarAsync(DateTime deUtc, DateTime ateUtc, CancellationToken ct) =>
        db.ListarAsync<AgendamentoResumo>($"{Resumo} where a.inicio < @ateUtc and a.fim > @deUtc order by a.inicio, a.id", new { deUtc, ateUtc }, ct);

    public Task<IReadOnlyList<AgendamentoResumo>> PendentesDoVeiculoAsync(long veiculoId, DateOnly dia, CancellationToken ct) => db.ListarAsync<AgendamentoResumo>(
        $"{Resumo} where a.veiculo_id = @veiculoId and a.status in ('AGENDADO', 'CONFIRMADO') and a.inicio >= @dia::date and a.inicio < @dia::date + 1 order by a.inicio", new { veiculoId, dia }, ct);

    public Task<int> PendentesNoDiaAsync(DateOnly dia, CancellationToken ct) => db.ValorAsync<int>(
        "select count(*)::int from agendamento where status in ('AGENDADO', 'CONFIRMADO') and inicio >= @dia::date and inicio < @dia::date + 1", new { dia }, ct);

    public async Task<AgendamentoDto?> ObterAsync(long id, CancellationToken ct)
    {
        if (await db.ObterAsync<AgendamentoResumo>($"{Resumo} where a.id = @id", new { id }, ct) is not { } resumo) return null;
        var itens = await db.ListarAsync<AgendamentoItemDto>("""
            select i.produto_id, p.descricao as produto, (select string_agg(e.descricao, ', ' order by e.descricao) from produto e where e.id = any(i.escolhas)) as escolhas, i.quantidade, i.preco_unitario, i.duracao_min
              from agendamento_item i join produto p on p.id = i.produto_id where i.agendamento_id = @id order by i.id
            """, new { id }, ct);
        return new AgendamentoDto(resumo, itens, await db.ListarAsync<CorridaResumo>($"{CorridaRepository.Consulta} where r.agendamento_id = @id order by r.id", new { id }, ct));
    }

    public Task<Agendamento?> TravarAsync(long id, CancellationToken ct) => db.ObterAsync<Agendamento>("""
        select id, cliente_id, veiculo_id, inicio, fim, minutos, status, leva_traz, taxa_leva_traz, observacao, motivo, venda_id from agendamento where id = @id for update
        """, new { id }, ct);

    public async Task<IReadOnlyList<ItemCotado>> ItensCotadosAsync(long id, CancellationToken ct)
    {
        var itens = await db.ListarAsync<ItemLinha>("select id, produto_id, quantidade, preco_unitario, duracao_min from agendamento_item where agendamento_id = @id order by id", new { id }, ct);
        var produtos = (await db.ListarAsync<Produto>($"select {ProdutoRepository.ColunasEntidade} from produto where id = any(@ids)", new { ids = itens.Select(i => i.ProdutoId).Distinct().ToArray() }, ct)).ToDictionary(p => p.Id);
        var escolhas = (await db.ListarAsync<(long ItemId, long ProdutoId, decimal Quantidade)>("""
            select i.id, c.produto_id, c.quantidade from agendamento_item i join combo_item c on c.combo_id = i.produto_id and c.produto_id = any(i.escolhas) where i.agendamento_id = @id order by c.etapa
            """, new { id }, ct)).ToLookup(e => e.ItemId, e => new Escolha(e.ProdutoId, e.Quantidade));
        return [.. itens.Select(i => new ItemCotado(produtos[i.ProdutoId], i.Quantidade, i.PrecoUnitario, i.DuracaoMin, [.. escolhas[i.Id]], null))];
    }

    public async Task<long> InserirAsync(long clienteId, long veiculoId, DateTime inicioUtc, DateTime fimUtc, int minutos, ModoLevaTraz? modo, decimal? distanciaKm, decimal taxa, string? observacao,
        IReadOnlyList<ItemCotado> itens, CancellationToken ct)
    {
        var id = await db.ValorAsync<long>("""
            insert into agendamento (cliente_id, veiculo_id, inicio, fim, minutos, leva_traz, distancia_km, taxa_leva_traz, observacao, usuario_id)
            values (@clienteId, @veiculoId, @inicioUtc, @fimUtc, @minutos, @modo, @distanciaKm, @taxa, @observacao, @usuarioId) returning id
            """, new { clienteId, veiculoId, inicioUtc, fimUtc, minutos, modo = modo?.ToString(), distanciaKm, taxa, observacao = Sql.Nulo(observacao), usuarioId = usuario.Id }, ct);
        foreach (var i in itens)
            await db.ExecutarAsync("""
                insert into agendamento_item (agendamento_id, produto_id, quantidade, preco_unitario, duracao_min, escolhas) values (@id, @produtoId, @Quantidade, @Preco, @DuracaoMin, @escolhas)
                """, new { id, produtoId = i.Produto.Id, i.Quantidade, i.Preco, i.DuracaoMin, escolhas = i.Escolhas.Select(e => e.ProdutoId).ToArray() }, ct);
        return id;
    }

    public Task GravarAsync(Agendamento a, CancellationToken ct) =>
        db.ExecutarAsync("update agendamento set status = @status, motivo = @Motivo, venda_id = @VendaId where id = @Id", new { a.Id, status = a.Status.ToString(), a.Motivo, a.VendaId }, ct);

    // Mudou o horário, muda a combinação: a confirmação antiga não vale para o novo.
    public Task RemarcarAsync(long id, DateTime inicioUtc, DateTime fimUtc, CancellationToken ct) =>
        db.ExecutarAsync("update agendamento set inicio = @inicioUtc, fim = @fimUtc, status = 'AGENDADO' where id = @id", new { id, inicioUtc, fimUtc }, ct);

    public Task TravarAgendaAsync(CancellationToken ct) => db.ExecutarAsync("select pg_advisory_xact_lock(hashtext('agenda'))", null, ct);

    private static TimeOnly? Hora(TimeSpan? t) => t is { } v ? TimeOnly.FromTimeSpan(v) : null;

    private sealed class ParametrosLinha { public int Simultaneos { get; init; } public int PassoAgenda { get; init; } }
    private sealed class BloqueioLinha { public DateOnly Data { get; init; } public string Motivo { get; init; } = ""; }
    private sealed class OcupacaoLinha { public DateTime Inicio { get; init; } public DateTime Fim { get; init; } }
    private sealed class ItemLinha { public long Id { get; init; } public long ProdutoId { get; init; } public decimal Quantidade { get; init; } public decimal PrecoUnitario { get; init; } public int DuracaoMin { get; init; } }

    private sealed class ExpedienteLinha
    {
        public int Dia { get; init; }
        public TimeSpan? Abre { get; init; }
        public TimeSpan? Fecha { get; init; }
        public TimeSpan? PausaInicio { get; init; }
        public TimeSpan? PausaFim { get; init; }
    }
}
