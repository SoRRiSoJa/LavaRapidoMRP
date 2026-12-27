using LavaRapidoMRP.Application.Relatorios;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

// Como nos relatórios, as datas são do fuso do estabelecimento: a conexão usa Timezone.
public sealed class PainelRepository(SessaoDb db) : IPainelRepository
{
    public Task<IReadOnlyList<VendasPainel>> VendasAsync(RecortePainel r, CancellationToken ct) => db.ListarAsync<VendasPainel>("""
        with janela as (
            select n as recuo, (@Inicio::date - n * @Passo)::timestamptz as inicio, now() - make_interval(days => n * @Passo) as fim,
                   (@Inicio::date - n * @Passo + @Dias)::timestamptz as fim_inteiro
              from generate_series(0, @Anteriores) n
        )
        select j.recuo, v.*, c.*,
               -- dois dias de folga: a casa pode não abrir no primeiro dia da janela
               exists (select 1 from venda x where x.status = 'FECHADA' and x.fechada_em < j.inicio + interval '3 days') as coberta
          from janela j
         cross join lateral (
            select coalesce(sum(x.valor_total) filter (where x.ate_agora), 0) as faturamento, coalesce(sum(x.valor_total), 0) as faturamento_inteiro,
                   count(*) filter (where x.ate_agora)::numeric as vendas, count(x.veiculo_id) filter (where x.ate_agora)::numeric as carros,
                   coalesce(sum(x.valor_total) filter (where x.ate_agora and x.veiculo_id is not null), 0) as faturamento_carros, coalesce(sum(x.custo) filter (where x.ate_agora), 0) as custo,
                   coalesce(sum(x.taxa_leva_traz) filter (where x.ate_agora), 0) as taxas_leva_traz,
                   count(*) filter (where x.ate_agora and x.medido)::numeric as carros_medidos, coalesce(sum(x.valor_total - x.taxa_leva_traz) filter (where x.ate_agora and x.medido), 0) as faturamento_medido,
                   coalesce(sum(extract(epoch from x.iniciada_em - x.aberta_em) / 60) filter (where x.ate_agora and x.medido), 0) as minutos_espera,
                   coalesce(sum(extract(epoch from x.pronta_em - x.iniciada_em) / 60) filter (where x.ate_agora and x.medido), 0) as minutos_servico,
                   coalesce(sum(x.minutos) filter (where x.ate_agora and x.medido), 0)::numeric as minutos_previstos,
                   coalesce(sum(extract(epoch from x.entregue_em - x.aberta_em) / 60) filter (where x.ate_agora and x.medido), 0) as minutos_loja,
                   count(distinct x.fechada_em::date) filter (where x.ate_agora)::numeric as dias, count(distinct x.fechada_em::date)::numeric as dias_inteiro
              from (select v.*, v.fechada_em <= j.fim as ate_agora, v.pronta_em > v.iniciada_em + interval '3 minutes' and t.minutos > 0 and v.entregue_em is not null as medido, t.custo, t.minutos
                      from venda v join vw_venda_valor t on t.venda_id = v.id where v.status = 'FECHADA' and v.fechada_em >= j.inicio and v.fechada_em < j.fim_inteiro) x
         ) v
         cross join lateral (
            select coalesce(sum(round(i.quantidade * i.preco_unitario, 2)), 0) as cancelado, count(*)::numeric as itens_cancelados
              from venda_item i where i.cancelado and i.lancado_em >= j.inicio and i.lancado_em <= j.fim
         ) c
         order by j.recuo
        """, r, ct);

    public Task<IReadOnlyList<HoraPainel>> HorasAsync(RecortePainel r, CancellationToken ct) => db.ListarAsync<HoraPainel>("""
        select extract(hour from fechada_em)::int as hora, coalesce(sum(valor_total) filter (where fechada_em >= @Inicio::date), 0) as atual,
               coalesce(sum(valor_total) filter (where fechada_em < @Inicio::date), 0) as anterior
          from venda
         where status = 'FECHADA' and fechada_em >= @Inicio::date - @Anteriores * @Passo and (@Dias > 1 or (@Hoje::date - fechada_em::date) % 7 = 0)
         group by 1 order by 1
        """, r, ct);

    public Task<IReadOnlyList<ChegadaPainel>> ChegadasAsync(DateOnly hoje, CancellationToken ct) => db.ListarAsync<ChegadaPainel>("""
        with v as (
            select aberta_em::date as data, extract(isodow from aberta_em)::int as dia, extract(hour from aberta_em)::int as hora
              from venda where veiculo_id is not null and status = 'FECHADA' and fechada_em >= @hoje::date - 28 and fechada_em < @hoje::date
        ), dias as (select dia, count(distinct data) as total from v group by dia)
        select v.dia, v.hora, count(*)::numeric / d.total as carros from v join dias d on d.dia = v.dia group by v.dia, v.hora, d.total order by v.dia, v.hora
        """, new { hoje }, ct);

    public async Task<GaragemPainel> GaragemAsync(CancellationToken ct) => (await db.ObterAsync<GaragemPainel>("""
        select (select count(*)::int from box where ativo) as boxes, count(*) filter (where v.etapa = 'LAVANDO')::int as ocupados, count(*) filter (where v.etapa = 'FILA')::int as na_fila,
               count(*) filter (where v.etapa = 'PRONTO')::int as prontos, count(*) filter (where v.etapa in ('FILA', 'LAVANDO') and v.prometida_para < now())::int as atrasados,
               coalesce(sum(x.total - x.recebido) filter (where v.etapa is distinct from 'ENTREGUE'), 0) as em_aberto, coalesce(sum(x.total - x.recebido) filter (where v.etapa = 'ENTREGUE'), 0) as fiado
          from venda v join vw_venda_valor x on x.venda_id = v.id where v.status = 'ABERTA'
        """, null, ct))!;

    public async Task<AgendaPainel> AgendaAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct) => (await db.ObterAsync<AgendaPainel>("""
        select count(*)::int as total, count(*) filter (where status = 'CHEGOU')::int as compareceram, count(*) filter (where status = 'NAO_COMPARECEU')::int as faltas,
               count(*) filter (where status = 'CANCELADO')::int as cancelados, count(*) filter (where status in ('AGENDADO', 'CONFIRMADO') and inicio >= @hoje::date)::int as ainda_hoje
          from agendamento where inicio >= @inicio::date and inicio < @hoje::date + 1
        """, new { inicio, hoje }, ct))!;

    public Task<IReadOnlyList<PagamentoPainel>> PagamentosAsync(DateOnly inicio, CancellationToken ct) => db.ListarAsync<PagamentoPainel>("""
        select m.tipo, sum(t.valor_bruto) as total, sum(t.taxa_cartao) as taxas
          from venda v join titulo t on t.venda_id = v.id and t.status <> 'CANCELADO' join meio_pagamento m on m.id = t.meio_pagamento_id
         where v.status = 'FECHADA' and v.fechada_em >= @inicio::date group by m.tipo order by total desc
        """, new { inicio }, ct);

    public async Task<TurnosPainel> TurnosAsync(DateOnly inicio, CancellationToken ct) => (await db.ObterAsync<TurnosPainel>("""
        select count(*) filter (where fechado_em >= @inicio::date)::int as fechados,
               coalesce(sum(valor_informado - valor_esperado) filter (where fechado_em >= @inicio::date), 0) as diferenca,
               count(*) filter (where status = 'FECHADO')::int as a_conferir
          from caixa where fechado_em >= @inicio::date or status = 'FECHADO'
        """, new { inicio }, ct))!;

    public async Task<ClientesPainel> ClientesAsync(DateOnly inicio, CancellationToken ct) => (await db.ObterAsync<ClientesPainel>("""
        with c as (select cliente_id, min(id) as primeira from venda where status = 'FECHADA' and fechada_em >= @inicio::date group by cliente_id)
        select count(*)::int as clientes, count(*) filter (where exists (select 1 from venda v where v.cliente_id = c.cliente_id and v.status = 'FECHADA' and v.id < c.primeira))::int as voltaram from c
        """, new { inicio }, ct))!;

    // Costume é o intervalo médio entre visitas; some quem passou de uma vez e meia dele, com mínimo de 21 dias. Depois de seis meses, já é outro assunto.
    public Task<IReadOnlyList<ClienteSumido>> SumidosAsync(DateOnly hoje, int limite, CancellationToken ct) => db.ListarAsync<ClienteSumido>("""
        with v as (
            select cliente_id, min(aberta_em)::date as primeira, max(aberta_em)::date as ultima, count(distinct aberta_em::date) as dias from venda
             where status = 'FECHADA' and veiculo_id is not null group by cliente_id having count(distinct aberta_em::date) >= 3
        ), c as (select cliente_id, ultima, @hoje::date - ultima as sem_vir, greatest(round((ultima - primeira)::numeric / (dias - 1)), 1)::int as costume from v)
        select p.id, p.nome, p.celular, c.sem_vir as dias_sem_vir, c.costume,
               (select concat_ws(' ', x.modelo, x.placa) from cliente_veiculo l join veiculo x on x.id = l.veiculo_id where l.cliente_id = p.id and l.ate is null order by l.desde desc limit 1) as veiculo
          from c join pessoa p on p.id = c.cliente_id join cliente k on k.pessoa_id = p.id and k.ativo
         where p.anonimizada_em is null and c.sem_vir >= greatest(c.costume * 1.5, 21) and c.sem_vir <= 180
           and not exists (select 1 from agendamento a where a.cliente_id = p.id and a.status in ('AGENDADO', 'CONFIRMADO')) and not exists (select 1 from venda a where a.cliente_id = p.id and a.status = 'ABERTA')
         order by c.sem_vir::numeric / c.costume desc, p.nome limit @limite
        """, new { hoje, limite }, ct);

    public async Task<PreparadosPainel> PreparadosAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct) => (await db.ObterAsync<PreparadosPainel>("""
        with catalogo as (
            select p.id, p.tipo, p.preco_custo / p.preco_venda * 100 as pct from produto p where p.ativo and p.preco_venda > 0 and p.tipo in ('MERCADORIA', 'SERVICO', 'COMBO')
        )
        select s.insumos_alvo, (select count(*)::int from catalogo where tipo <> 'MERCADORIA' and pct > s.insumos_alvo) as acima_da_meta,
               (select count(*)::int from catalogo c where not exists (
                   select 1 from venda_item i join venda v on v.id = i.venda_id
                    where i.produto_id = c.id and not i.cancelado and v.status = 'FECHADA' and v.fechada_em >= @hoje::date - 27)) as sem_venda,
               (select count(*)::int from (select distinct on (r.produto_id) r.produto_id, r.validade from producao r order by r.produto_id, r.id desc) u join produto p on p.id = u.produto_id
                 where p.estoque_atual > 0 and u.validade <= @hoje::date + 3) as vencendo,
               p.producoes, p.custo_produzido, p.rendimento
          from parametros_sistema s
         cross join (select count(*)::int as producoes, coalesce(sum(custo_total), 0) as custo_produzido, avg(rendimento_real / rendimento_previsto) * 100 as rendimento
                       from producao where data_producao between @inicio and @hoje) p
        """, new { inicio, hoje }, ct))!;

    public async Task<EstoquePainel> EstoqueAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct) => (await db.ObterAsync<EstoquePainel>("""
        with vendido as (
            select sum(case origem when 'ESTORNO' then -quantidade else quantidade end * custo_unitario) as custo, least(@hoje::date - min(criado_em)::date + 1, 28) as dias
              from movimento_estoque where criado_em >= @hoje::date - 27 and origem in ('VENDA', 'ESTORNO')
        )
        select coalesce(sum(p.estoque_atual * p.preco_custo), 0) as valor, count(*) filter (where p.estoque_atual < p.estoque_minimo)::int as abaixo_minimo,
               coalesce((select custo / dias from vendido), 0) as consumo_por_dia,
               (select coalesce(sum(quantidade * custo_unitario), 0) from movimento_estoque where criado_em >= @inicio::date and origem = 'AJUSTE' and tipo = 'SAIDA') as perdas
          from produto p where p.ativo
        """, new { inicio, hoje }, ct))!;

    public Task<IReadOnlyList<ReposicaoPainel>> ReposicaoAsync(DateOnly hoje, int limite, CancellationToken ct) => db.ListarAsync<ReposicaoPainel>("""
        with mov as (
            select produto_id, criado_em, case origem when 'ESTORNO' then -quantidade else quantidade end as quantidade
              from movimento_estoque where criado_em >= @hoje::date - 27 and origem in ('VENDA', 'PRODUCAO', 'ESTORNO') and (tipo = 'SAIDA' or origem = 'ESTORNO')
        ), consumo as (
            select produto_id, sum(quantidade) / (select least(@hoje::date - min(criado_em)::date + 1, 28) from mov) as por_dia from mov group by produto_id
        ), saldo as (
            select p.id as produto_id, p.descricao as produto, p.unidade_medida as unidade, p.estoque_atual as saldo, p.estoque_minimo as minimo,
                   case when c.por_dia > 0 then p.estoque_atual / c.por_dia end as dias_restantes
              from produto p left join consumo c on c.produto_id = p.id
             where p.ativo and p.tipo in ('INSUMO', 'MERCADORIA', 'PRE_PREPARO')
        )
        select * from saldo where saldo < minimo or dias_restantes <= 3 order by dias_restantes nulls last, saldo / nullif(minimo, 0), produto limit @limite
        """, new { hoje, limite }, ct);

    public async Task<FinanceiroPainel> FinanceiroAsync(DateOnly hoje, CancellationToken ct) => (await db.ObterAsync<FinanceiroPainel>("""
        select (select coalesce(sum(s.saldo), 0) from vw_saldo_conta s join conta_corrente c on c.id = s.conta_corrente_id where c.ativo) as saldo,
               coalesce(sum(valor) filter (where tipo = 'PAGAR' and data_vencimento < @hoje), 0) as pagar_vencido,
               coalesce(sum(valor) filter (where tipo = 'PAGAR' and data_vencimento >= @hoje), 0) as pagar_sete_dias,
               coalesce(sum(valor) filter (where tipo = 'RECEBER' and data_vencimento < @hoje), 0) as receber_vencido,
               coalesce(sum(valor) filter (where tipo = 'RECEBER' and data_vencimento >= @hoje), 0) as receber_sete_dias,
               (select count(*)::int from nfe_importacao where status = 'PENDENTE') as notas_pendentes
          from (select tipo, data_vencimento, valor_bruto + encargos + acrescimo - desconto - taxa_cartao as valor
                  from titulo where status = 'ABERTO' and data_vencimento <= @hoje::date + 7) t
        """, new { hoje }, ct))!;
}
