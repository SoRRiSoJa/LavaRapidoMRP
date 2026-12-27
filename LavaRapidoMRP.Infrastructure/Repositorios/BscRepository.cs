using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Domain.Indicadores;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class BscRepository(SessaoDb db, IUsuarioAtual usuario) : IBscRepository
{
    // Tempos seguem o critério do painel Hoje: lavagem marcada com menos de 3 minutos não foi medida.
    // Volta: de quem veio entre 60 e 31 dias antes do fim do mês (ou de hoje), quem voltou em até 30 dias.
    public Task<IReadOnlyList<MesBsc>> MesesAsync(DateOnly mes, int quantos, DateOnly hoje, CancellationToken ct) => db.ListarAsync<MesBsc>("""
        with janela as (
            select m::date as mes, (m + interval '1 month')::date as fim, least(@hoje::date, (m + interval '1 month')::date - 1) as ultimo
              from generate_series(@mes::date - make_interval(months => @quantos - 1), @mes::date, interval '1 month') m
        )
        select j.mes, v.*, s.*, r.*, n.*,
               (select coalesce(sum(t.taxa_cartao), 0) from titulo t join venda x on x.id = t.venda_id where t.status <> 'CANCELADO' and x.status = 'FECHADA' and x.fechada_em >= j.mes and x.fechada_em < j.fim) as taxas,
               -- compra de produto fica fora: ela já aparece como gasto quando o produto é usado
               (select coalesce(sum(t.valor_bruto + t.encargos + t.acrescimo - t.desconto), 0) from titulo t
                 where t.tipo = 'PAGAR' and t.status <> 'CANCELADO' and t.nota_fiscal_id is null and t.data_vencimento >= j.mes and t.data_vencimento < j.fim) as contas,
               exists (select 1 from venda x where x.status = 'FECHADA' and x.fechada_em < j.mes + interval '3 days') as inteiro
          from janela j
         cross join lateral (
            select coalesce(sum(x.valor_total), 0) as faturamento, coalesce(sum(t.custo), 0) as custo_produtos, count(x.veiculo_id)::int as carros,
                   coalesce(sum(x.valor_total) filter (where x.veiculo_id is not null), 0) as faturamento_carros,
                   count(*) filter (where x.pronta_em is not null and x.prometida_para is not null)::int as com_hora, count(*) filter (where x.pronta_em <= x.prometida_para)::int as no_prazo,
                   count(*) filter (where m.medido)::int as medidos, coalesce(sum(extract(epoch from x.iniciada_em - x.aberta_em) / 60) filter (where m.medido), 0) as minutos_espera,
                   coalesce(sum(extract(epoch from x.pronta_em - x.iniciada_em) / 60) filter (where m.medido), 0) as minutos_servico, coalesce(sum(t.minutos) filter (where m.medido), 0)::numeric as minutos_previstos,
                   count(*) filter (where exists (select 1 from agendamento a where a.venda_id = x.id))::int as agendados,
                   count(*) filter (where x.veiculo_id is not null and (select count(*) > 1 or bool_or(p.tipo = 'COMBO') from venda_item i join produto p on p.id = i.produto_id where i.venda_id = x.id and not i.cancelado))::int as com_extra
              from venda x join vw_venda_valor t on t.venda_id = x.id
             cross join lateral (select coalesce(x.pronta_em > x.iniciada_em + interval '3 minutes' and t.minutos > 0, false) as medido) m
             where x.status = 'FECHADA' and x.fechada_em >= j.mes and x.fechada_em < j.fim
         ) v
         cross join lateral (
            select count(*)::int as servicos, count(*) filter (where i.custo_unitario > 0)::int as servicos_com_custo
              from venda_item i join venda x on x.id = i.venda_id join produto p on p.id = i.produto_id
             where not i.cancelado and p.tipo in ('SERVICO', 'COMBO') and x.status = 'FECHADA' and x.fechada_em >= j.mes and x.fechada_em < j.fim
         ) s
         cross join lateral (
            select count(*)::int as clientes_novos from (select cliente_id, min(fechada_em) as primeira from venda where status = 'FECHADA' and veiculo_id is not null group by cliente_id) c
             where c.primeira >= j.mes and c.primeira < j.fim
         ) n
         cross join lateral (
            select count(*)::int as clientes_observados,
                   count(*) filter (where exists (select 1 from venda y where y.cliente_id = c.cliente_id and y.status <> 'CANCELADA' and y.veiculo_id is not null
                                                     and y.aberta_em::date > c.dia and y.aberta_em::date <= c.dia + 30))::int as clientes_que_voltaram
              from (select cliente_id, min(aberta_em)::date as dia from venda
                     where status = 'FECHADA' and veiculo_id is not null and aberta_em >= j.ultimo - 60 and aberta_em < j.ultimo - 30 group by cliente_id) c
         ) r
         order by j.mes
        """, new { mes, quantos, hoje }, ct);

    public Task<DateOnly?> InicioAsync(CancellationToken ct) =>
        db.ObterAsync<DateOnly?>("select date_trunc('month', min(fechada_em))::date from venda where status = 'FECHADA'", null, ct);

    public async Task<IReadOnlyList<MetaIndicador>> MetasAsync(CancellationToken ct) =>
        [.. (await db.ListarAsync<Linha>("select indicador, valor from meta_indicador", null, ct)).Select(l => new MetaIndicador(l.Indicador, l.Valor))];

    public async Task SalvarMetasAsync(IReadOnlyList<MetaIndicador> metas, CancellationToken ct)
    {
        foreach (var m in metas.OrderBy(m => m.Indicador))
            await db.ExecutarAsync(m.Valor is null ? "delete from meta_indicador where indicador = @indicador" : """
                insert into meta_indicador (indicador, valor, usuario_id) values (@indicador, @Valor, @usuario)
                on conflict (indicador) do update set valor = excluded.valor, usuario_id = excluded.usuario_id, atualizado_em = now() where meta_indicador.valor <> excluded.valor
                """, new { indicador = m.Indicador.ToString(), m.Valor, usuario = usuario.Id }, ct);
    }

    public Task SalvarInsumosAlvoAsync(decimal valor, CancellationToken ct) => db.ExecutarAsync("update parametros_sistema set insumos_alvo = @valor", new { valor }, ct);

    private sealed class Linha
    {
        public Indicador Indicador { get; init; }
        public decimal Valor { get; init; }
    }
}
