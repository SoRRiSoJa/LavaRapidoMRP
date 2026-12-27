-- O que está acontecendo agora, a agenda dos próximos dias e as contas a pagar.

do $$
declare
  adm bigint := (select min(id) from usuario); agora timestamptz := now(); cx bigint; r record; v bigint; ag bigint; preco numeric; minutos int; d date; n int := 0; hora time;
  meio bigint := (select id from meio_pagamento where descricao like 'Boleto%'); conta bigint := (select id from conta_corrente where descricao = 'Conta bancária');
begin
  select id into cx from caixa where status = 'ABERTO';
  if cx is null then insert into caixa (usuario_id, conta_corrente_id, aberto_em, valor_inicial) values (adm, (select id from conta_corrente where conta_caixa limit 1), agora - interval '90 minutes', 100); end if;

  -- um carro pronto, um no box e um na fila
  for r in select q.*, x.id as veiculo_id, x.categoria_id, k.fator_preco, k.fator_tempo, l.cliente_id
             from (values ('DEM0A03', 'S003', 'PRONTO', 95), ('DEM0A06', 'S003', 'LAVANDO', 35), ('DEM0A17', 'S002', 'FILA', 12)) q (placa, codigo, etapa, atras)
             join veiculo x on x.placa = q.placa join categoria_veiculo k on k.id = x.categoria_id
             join lateral (select cliente_id from cliente_veiculo where veiculo_id = x.id order by desde limit 1) l on true loop
    select round(preco_venda * r.fator_preco, 0), ceil(duracao_min * r.fator_tempo) into preco, minutos from produto where codigo_referencia = r.codigo;
    insert into venda (cliente_id, veiculo_id, categoria_veiculo_id, box_id, usuario_id, etapa, aberta_em, prometida_para, iniciada_em, pronta_em)
    values (r.cliente_id, r.veiculo_id, r.categoria_id, case when r.etapa <> 'FILA' then (select min(id) from box) end, adm, r.etapa, agora - make_interval(mins => r.atras), agora - make_interval(mins => r.atras - 15 - minutos),
            case when r.etapa <> 'FILA' then agora - make_interval(mins => r.atras - 5) end, case when r.etapa = 'PRONTO' then agora - interval '6 minutes' end) returning id into v;
    insert into venda_item (venda_id, produto_id, quantidade, preco_unitario, custo_unitario, duracao_min, usuario_id) select v, id, 1, preco, preco_custo, minutos, adm from produto where codigo_referencia = r.codigo;
    insert into checkin (veiculo_id, cliente_id, venda_id, origem, placa_lida, confianca, usuario_id, criado_em) values (r.veiculo_id, r.cliente_id, v, 'CAMERA', r.placa, 98.4, adm, agora - make_interval(mins => r.atras));
  end loop;

  -- próximos dias
  for d in select x::date from generate_series(current_date + 1, current_date + 6, interval '1 day') x where extract(isodow from x) < 7 loop
    foreach hora in array array[time '08:30', time '10:30'] loop
      n := n + 1;
      select x.id as veiculo_id, x.categoria_id, l.cliente_id, p.bairro, p.endereco || ', ' || p.numero || ', ' || p.bairro as endereco into r
        from veiculo x join lateral (select cliente_id from cliente_veiculo where veiculo_id = x.id order by desde limit 1) l on true join pessoa p on p.id = l.cliente_id join categoria_veiculo k on k.id = x.categoria_id
       where k.fator_tempo = 1 or k.descricao = 'Carro hatch' order by x.id offset (n * 3) % 12 limit 1;
      select round(s.preco_venda * k.fator_preco, 0), ceil(s.duracao_min * k.fator_tempo) into preco, minutos from produto s, categoria_veiculo k where s.codigo_referencia = 'S003' and k.id = r.categoria_id;
      insert into agendamento (cliente_id, veiculo_id, inicio, fim, minutos, status, leva_traz, distancia_km, taxa_leva_traz, usuario_id)
      values (r.cliente_id, r.veiculo_id, d + hora, d + hora + make_interval(mins => minutos + case when n = 2 then 20 else 0 end), minutos + case when n = 2 then 20 else 0 end, case when n % 2 = 0 then 'CONFIRMADO' else 'AGENDADO' end,
              case when n = 2 then 'BUSCAR_E_ENTREGAR' end, case when n = 2 then 2.0 end, case when n = 2 then 21.76 else 0 end, adm) returning id into ag;
      insert into agendamento_item (agendamento_id, produto_id, quantidade, preco_unitario, duracao_min) select ag, id, 1, preco, minutos from produto where codigo_referencia = 'S003';
      if n = 2 then
        insert into corrida (tipo, agendamento_id, endereco, bairro, distancia_km, taxa, prometida_para) values
          ('BUSCA', ag, r.endereco, r.bairro, 4, 10.88, d + hora + interval '10 minutes'), ('DEVOLUCAO', ag, r.endereco, r.bairro, 4, 10.88, d + hora + make_interval(mins => minutos + 15));
      end if;
    end loop;
  end loop;

  -- contas da casa: uma vencida, as demais em dia
  insert into titulo (tipo, favorecido, descricao, data_emissao, data_vencimento, data_pagamento, valor_bruto, valor_pago, meio_pagamento_id, conta_corrente_id, status)
  select 'PAGAR', q.quem, q.o_que, current_date - 30, q.vence, case when q.pago then q.vence end, q.valor, case when q.pago then q.valor end, meio, conta, case when q.pago then 'QUITADO' else 'ABERTO' end
    from (values ('Imobiliária Exemplo', 'Aluguel do ponto', current_date - 20, 1800.00, true), ('Companhia de água', 'Conta de água', current_date - 12, 412.30, true), ('Companhia de energia', 'Conta de luz', current_date - 1, 286.90, false),
                 ('Contador Exemplo', 'Honorários', current_date + 3, 320.00, false), ('Imobiliária Exemplo', 'Aluguel do ponto', current_date + 10, 1800.00, false), ('Companhia de água', 'Conta de água', current_date + 18, 398.10, false)) q (quem, o_que, vence, valor, pago);
end $$;

-- As corridas antigas do motorista já foram acertadas; as da última semana estão em aberto.
with t as (
  insert into titulo (tipo, favorecido, descricao, data_emissao, data_vencimento, data_pagamento, valor_bruto, valor_pago, meio_pagamento_id, conta_corrente_id, status)
  select 'PAGAR', max(p.nome), 'Leva e traz: ' || count(*) || ' corrida(s)', current_date - 7, current_date - 7, current_date - 7, sum(r.repasse), sum(r.repasse), m.id, m.conta_corrente_id, 'QUITADO'
    from corrida r join pessoa p on p.id = r.entregador_id cross join meio_pagamento m where m.descricao = 'Pix' and r.status = 'CONCLUIDA' and r.concluida_em < current_date - 7 group by m.id having count(*) > 0 returning id
)
update corrida set titulo_id = t.id from t where status = 'CONCLUIDA' and concluida_em < current_date - 7;
