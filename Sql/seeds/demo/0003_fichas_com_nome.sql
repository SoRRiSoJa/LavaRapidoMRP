-- A mesma ficha serve a mais de um serviço: a ducha e a lavagem simples de um hatch usam LAVAGEM-HATCH-PEQUENO.
-- Quantidades fictícias.

do $$
declare
  adm bigint := (select min(id) from usuario); quimicos bigint := (select id from grupo where descricao = 'Químicos'); cheiros bigint := (select id from grupo where descricao = 'Descartáveis');
  cat bigint := (select id from categoria where descricao = 'Produção interna'); g bigint; r record; f bigint; fi bigint; total numeric;
begin
  insert into produto (codigo_referencia, descricao, tipo, unidade_medida, preco_custo, estoque_atual, estoque_minimo, grupo_id) values
    ('I014', 'Cera em pasta', 'INSUMO', 'G', 0.0900, 1200, 300, quimicos), ('I015', 'Sachê perfumado', 'INSUMO', 'UN', 0.8500, 100, 30, cheiros);
  insert into produto_tributacao (produto_id) select id from produto where codigo_referencia in ('I014', 'I015');
  insert into movimento_estoque (produto_id, tipo, origem, quantidade, saldo_apos, custo_unitario, motivo, usuario_id)
  select id, 'ENTRADA', 'AJUSTE', estoque_atual, estoque_atual, preco_custo, 'Saldo inicial', adm from produto where codigo_referencia in ('I014', 'I015');

  insert into grupo (descricao, categoria_id) select 'Fichas técnicas', cat where not exists (select 1 from grupo where descricao = 'Fichas técnicas');
  select id into g from grupo where descricao = 'Fichas técnicas';
  for r in select * from (values ('F001', 'LAVAGEM-HATCH-PEQUENO', 800, 10), ('F002', 'LAVAGEM-SUV-GRANDE', 1400, 18)) v (codigo, nome, shampoo, cera) loop
    insert into produto (codigo_referencia, descricao, tipo, unidade_medida, grupo_id) values (r.codigo, r.nome, 'FICHA', 'UN', g) returning id into f;
    insert into produto_tributacao (produto_id, situacao_tributaria) values (f, 'NAO_INCIDENTE');
    insert into ficha_tecnica (produto_id, versao, rendimento, usuario_id) values (f, 1, 1, adm) returning id into fi;
    insert into ficha_tecnica_item (ficha_id, produto_id, quantidade, unidade_medida, fator_perda, custo, ordem)
    select fi, p.id, v.q, p.unidade_medida, v.perda, round(v.q * v.perda * p.preco_custo, 4), v.ordem
      from (values ('P001', r.shampoo::numeric, 1.05, 1), ('I015', 1, 1, 2), ('I014', r.cera, 1, 3)) v (codigo, q, perda, ordem) join produto p on p.codigo_referencia = v.codigo;
    select sum(custo) into total from ficha_tecnica_item where ficha_id = fi;
    update ficha_tecnica set custo_total = total where id = fi;
    update produto set preco_custo = round(total, 6) where id = f;
  end loop;

  insert into produto_categoria_veiculo (produto_id, categoria_id, ficha_id)
  select s.id, k.id, x.id from (values ('S001', 'Carro hatch', 'F001'), ('S002', 'Carro hatch', 'F001'), ('S001', 'SUV', 'F002')) v (servico, tipo, ficha)
    join produto s on s.codigo_referencia = v.servico join categoria_veiculo k on k.descricao = v.tipo join produto x on x.codigo_referencia = v.ficha
  on conflict (produto_id, categoria_id) do update set ficha_id = excluded.ficha_id;
end $$;
