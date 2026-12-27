using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Domain.LevaETraz;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class CorridaRepository(SessaoDb db) : ICorridaRepository
{
    internal const string Consulta = """
        select r.id, r.tipo, r.status, r.agendamento_id, r.venda_id, p.nome as cliente, p.celular, c.placa, c.modelo, r.endereco, r.bairro, r.distancia_km, r.taxa, r.prometida_para, r.saiu_em,
               r.concluida_em, e.nome as entregador, r.repasse, r.tentativas, r.motivo, coalesce(v.etapa = 'PRONTO', false) as carro_pronto,
               coalesce((select x.total - x.recebido from vw_venda_valor x where x.venda_id = v.id), 0) as saldo_venda
          from corrida r left join agendamento a on a.id = r.agendamento_id left join venda v on v.id = r.venda_id
          join pessoa p on p.id = coalesce(v.cliente_id, a.cliente_id) join veiculo c on c.id = coalesce(v.veiculo_id, a.veiculo_id) left join pessoa e on e.id = r.entregador_id
        """;

    public async Task<RegrasLevaTraz> RegrasAsync(CancellationToken ct) => (await db.ObterAsync<RegrasLevaTraz>("""
        select lt_minimo as minimo, lt_valor_km as valor_km, lt_valor_minuto as valor_minuto, lt_custo_km as custo_km, lt_velocidade as velocidade, lt_fator_rota as fator_rota, lt_raio_km as raio_km,
               lt_ocupacao_alta as ocupacao_alta, lt_acrescimo_alta as acrescimo_alta, lt_ocupacao_baixa as ocupacao_baixa, lt_desconto_baixa as desconto_baixa,
               lt_desconto_visita as desconto_visita, lt_desconto_visita_max as desconto_visita_max
          from parametros_sistema
        """, null, ct))!;

    public Task SalvarRegrasAsync(RegrasLevaTraz r, CancellationToken ct) => db.ExecutarAsync("""
        update parametros_sistema set lt_minimo = @Minimo, lt_valor_km = @ValorKm, lt_valor_minuto = @ValorMinuto, lt_custo_km = @CustoKm, lt_velocidade = @Velocidade, lt_fator_rota = @FatorRota,
               lt_raio_km = @RaioKm, lt_ocupacao_alta = @OcupacaoAlta, lt_acrescimo_alta = @AcrescimoAlta, lt_ocupacao_baixa = @OcupacaoBaixa, lt_desconto_baixa = @DescontoBaixa,
               lt_desconto_visita = @DescontoVisita, lt_desconto_visita_max = @DescontoVisitaMax
        """, r, ct);

    public async Task<Ponto?> LojaAsync(CancellationToken ct)
    {
        var p = await db.ObterAsync<PontoLinha>("select latitude, longitude from parametros_sistema", null, ct);
        return Ponto.De(p?.Latitude, p?.Longitude);
    }

    public async Task<EnderecoCliente?> EnderecoAsync(long clienteId, CancellationToken ct) => await db.ObterAsync<EnderecoLinha>("""
        select nullif(concat_ws(', ', p.endereco, p.numero, p.complemento, p.bairro, c.nome || '/' || c.uf), '') as endereco, p.bairro, p.latitude, p.longitude
          from pessoa p left join cidade c on c.id = p.cidade_id where p.id = @clienteId
        """, new { clienteId }, ct) is { } e ? new EnderecoCliente(e.Endereco is { Length: > 300 } longo ? longo[..300] : e.Endereco, e.Bairro, e.Latitude, e.Longitude) : null;

    public Task<int> VisitasAsync(long clienteId, int dias, CancellationToken ct) => db.ValorAsync<int>(
        "select count(*)::int from venda where cliente_id = @clienteId and status = 'FECHADA' and veiculo_id is not null and fechada_em > now() - make_interval(days => @dias)", new { clienteId, dias }, ct);

    public async Task<PainelCorridas> PainelAsync(DateOnly hoje, CancellationToken ct) => new(
        await db.ListarAsync<CorridaResumo>($"{Consulta} where r.status in ('PENDENTE', 'EM_ROTA', 'FALHOU') order by r.prometida_para, r.id", null, ct),
        await db.ListarAsync<CorridaResumo>($"{Consulta} where r.status = 'CONCLUIDA' and r.concluida_em >= @hoje::date order by r.concluida_em desc", new { hoje }, ct),
        await db.ListarAsync<EntregadorSituacao>("""
            select p.id, p.nome, p.celular, e.valor_corrida, count(r.id) filter (where r.status = 'EM_ROTA')::int as em_rota,
                   count(r.id) filter (where r.status = 'CONCLUIDA' and r.titulo_id is null and r.repasse > 0)::int as corridas_a_acertar,
                   coalesce(sum(r.repasse) filter (where r.status = 'CONCLUIDA' and r.titulo_id is null), 0) as a_acertar
              from entregador e join pessoa p on p.id = e.pessoa_id left join corrida r on r.entregador_id = p.id
             group by p.id, e.pessoa_id having e.ativo or count(r.id) filter (where r.status = 'CONCLUIDA' and r.titulo_id is null and r.repasse > 0) > 0 order by p.nome
            """, null, ct));

    public Task<Corrida?> TravarAsync(long id, CancellationToken ct) => db.ObterAsync<Corrida>("""
        select id, tipo, agendamento_id, venda_id, status, entregador_id, saiu_em, concluida_em, tentativas, repasse, custo_km, motivo from corrida where id = @id for update
        """, new { id }, ct);

    public Task InserirAsync(TipoCorrida tipo, long? agendamentoId, long? vendaId, string endereco, string? bairro, decimal km, decimal taxa, DateTime prometidaPara, CancellationToken ct) => db.ExecutarAsync("""
        insert into corrida (tipo, agendamento_id, venda_id, endereco, bairro, distancia_km, taxa, prometida_para) values (@tipo, @agendamentoId, @vendaId, @endereco, @bairro, @km, @taxa, @prometidaPara)
        """, new { tipo = tipo.ToString(), agendamentoId, vendaId, endereco, bairro, km, taxa, prometidaPara }, ct);

    public Task GravarAsync(Corrida c, CancellationToken ct) => db.ExecutarAsync("""
        update corrida set status = @status, entregador_id = @EntregadorId, saiu_em = @SaiuEm::timestamptz, concluida_em = @ConcluidaEm::timestamptz, tentativas = @Tentativas, repasse = @Repasse,
               custo_km = @CustoKm, motivo = @Motivo where id = @Id
        """, new { c.Id, status = c.Status.ToString(), c.EntregadorId, c.SaiuEm, c.ConcluidaEm, c.Tentativas, c.Repasse, c.CustoKm, c.Motivo }, ct);

    public Task LigarVendaAsync(long agendamentoId, long vendaId, CancellationToken ct) =>
        db.ExecutarAsync("update corrida set venda_id = @vendaId where agendamento_id = @agendamentoId and status <> 'CANCELADA'", new { agendamentoId, vendaId }, ct);

    public Task RemarcarAsync(long agendamentoId, TimeSpan busca, TimeSpan devolucao, CancellationToken ct) => db.ExecutarAsync("""
        update corrida set prometida_para = prometida_para + case tipo when 'BUSCA' then @busca else @devolucao end where agendamento_id = @agendamentoId and status in ('PENDENTE', 'FALHOU')
        """, new { agendamentoId, busca, devolucao }, ct);

    public Task<IReadOnlyList<long>> AbertasAsync(long? agendamentoId, long? vendaId, CancellationToken ct) => db.ListarAsync<long>("""
        select id from corrida where (agendamento_id = @agendamentoId or venda_id = @vendaId) and status in ('PENDENTE', 'EM_ROTA', 'FALHOU') order by id
        """, new { agendamentoId, vendaId }, ct);

    public Task<decimal> TaxaAsync(long id, CancellationToken ct) => db.ValorAsync<decimal>("select taxa from corrida where id = @id", new { id }, ct);

    public Task<bool> PendenteDaVendaAsync(long vendaId, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from corrida where venda_id = @vendaId and tipo = 'DEVOLUCAO' and status in ('PENDENTE', 'EM_ROTA', 'FALHOU'))", new { vendaId }, ct);

    public Task<bool> EmRotaDaVendaAsync(long vendaId, CancellationToken ct) =>
        db.ValorAsync<bool>("select exists (select 1 from corrida where venda_id = @vendaId and tipo = 'DEVOLUCAO' and status = 'EM_ROTA')", new { vendaId }, ct);

    public Task<decimal?> ValorCorridaAsync(long entregadorId, CancellationToken ct) =>
        db.ObterAsync<decimal?>("select valor_corrida from entregador where pessoa_id = @entregadorId and ativo", new { entregadorId }, ct);

    public async Task<(string Nome, int Corridas, decimal Total)?> AAcertarAsync(long entregadorId, CancellationToken ct)
    {
        var nome = await db.ObterAsync<string>("select nome from pessoa where id = @entregadorId", new { entregadorId }, ct);
        var repasses = await db.ListarAsync<decimal>("select repasse from corrida where entregador_id = @entregadorId and status = 'CONCLUIDA' and titulo_id is null and repasse > 0 order by id for update",
            new { entregadorId }, ct);
        return nome is null ? null : (nome, repasses.Count, repasses.Sum());
    }

    public Task MarcarAcertadasAsync(long entregadorId, long tituloId, CancellationToken ct) => db.ExecutarAsync(
        "update corrida set titulo_id = @tituloId where entregador_id = @entregadorId and status = 'CONCLUIDA' and titulo_id is null and repasse > 0", new { entregadorId, tituloId }, ct);

    private class PontoLinha { public decimal? Latitude { get; init; } public decimal? Longitude { get; init; } }
    private sealed class EnderecoLinha : PontoLinha { public string? Endereco { get; init; } public string? Bairro { get; init; } }
}

public sealed class IndicadoresLevaTrazRepository(SessaoDb db) : IIndicadoresLevaTrazRepository
{
    // No prazo tem 10 minutos de tolerância. Cada tentativa roda o caminho inteiro; o repasse é um só.
    private const string Colunas = """
        count(*) filter (where r.status = 'CONCLUIDA')::int as concluidas, count(*) filter (where r.status = 'CANCELADA')::int as canceladas,
        count(*) filter (where r.status = 'CONCLUIDA' and r.concluida_em <= r.prometida_para + interval '10 minutes')::int as no_prazo,
        count(*) filter (where r.status = 'CONCLUIDA' and r.tentativas = 1)::int as de_primeira,
        coalesce(sum(r.tentativas - case r.status when 'CONCLUIDA' then 1 else 0 end), 0)::int as falhas, coalesce(sum(r.distancia_km * r.tentativas), 0) as km,
        coalesce(sum(r.taxa) filter (where r.status = 'CONCLUIDA'), 0) as taxas, coalesce(sum(r.repasse) filter (where r.status = 'CONCLUIDA'), 0) as repasses,
        coalesce(sum(round(r.distancia_km * r.tentativas * r.custo_km, 2)), 0) as custo_rodagem,
        round((avg(extract(epoch from r.concluida_em - r.saiu_em) / 60) filter (where r.status = 'CONCLUIDA'))::numeric, 1) as minutos
        """;
    private const string Periodo = "r.concluida_em >= @de::date and r.concluida_em < @ate::date + 1";

    public async Task<RelatorioLevaTrazDto> RelatorioAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        var resumo = (await db.ObterAsync<ResumoLevaTraz>($"""
            select {Colunas},
                   (select count(*)::int from venda v where {VendaNoPeriodo} and {ComCorrida}) as atendimentos,
                   (select coalesce(sum(v.valor_total), 0) from venda v where {VendaNoPeriodo} and {ComCorrida}) as faturamento,
                   (select count(*)::int from venda v where {VendaNoPeriodo} and v.veiculo_id is not null) as atendimentos_da_casa
              from corrida r where {Periodo}
            """, new { de, ate }, ct))!;
        return new RelatorioLevaTrazDto(resumo, await LinhasAsync("coalesce(p.nome, 'Própria equipe')", "concluidas desc, nome"), await LinhasAsync("case r.tipo when 'BUSCA' then 'Buscar' else 'Devolver' end", "nome"),
            await LinhasAsync("case when r.distancia_km <= 6 then 'Até 3 km' when r.distancia_km <= 12 then 'De 3 a 6 km' when r.distancia_km <= 20 then 'De 6 a 10 km' else 'Mais de 10 km' end", "min(r.distancia_km)"),
            await LinhasAsync("coalesce(nullif(initcap(r.bairro), ''), 'Sem bairro')", "concluidas desc, nome"),
            await db.ListarAsync<MotivoCorrida>($"select coalesce(r.motivo, 'Sem motivo') as motivo, count(*)::int as quantidade from corrida r where {Periodo} and r.status = 'CANCELADA' group by 1 order by 2 desc, 1 limit 10", new { de, ate }, ct));

        Task<IReadOnlyList<LinhaLevaTraz>> LinhasAsync(string nome, string ordem) => db.ListarAsync<LinhaLevaTraz>(
            $"select {nome} as nome, {Colunas} from corrida r left join pessoa p on p.id = r.entregador_id where {Periodo} group by 1 order by {ordem} limit 30", new { de, ate }, ct);
    }

    private const string VendaNoPeriodo = "v.status = 'FECHADA' and v.fechada_em >= @de::date and v.fechada_em < @ate::date + 1";
    private const string ComCorrida = "exists (select 1 from corrida c where c.venda_id = v.id and c.status = 'CONCLUIDA')";

    public async Task<LevaTrazPainel?> PainelAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        if (!await db.ValorAsync<bool>("select exists (select 1 from corrida)", null, ct)) return null;
        return await db.ObterAsync<LevaTrazPainel>($"""
            select x.*, a.* from (select {Colunas} from corrida r where {Periodo}) x
             cross join (select count(*) filter (where status = 'PENDENTE' and prometida_para < @ate::date + 1)::int as pendentes, count(*) filter (where status = 'EM_ROTA')::int as em_rota,
                                count(*) filter (where status = 'FALHOU')::int as com_falha, count(*) filter (where prometida_para < now())::int as atrasadas
                           from corrida where status in ('PENDENTE', 'EM_ROTA', 'FALHOU')) a
            """, new { de, ate }, ct);
    }
}
