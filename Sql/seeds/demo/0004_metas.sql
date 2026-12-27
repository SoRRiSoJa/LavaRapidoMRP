-- Metas fictícias, para o painel BSC da demonstração.
insert into meta_indicador (indicador, valor, usuario_id)
select v.indicador, v.valor, (select min(id) from usuario)
  from (values ('FATURAMENTO', 11000), ('CONTAS_COBERTAS', 200), ('TICKET', 105), ('RETORNO', 60), ('CLIENTES_NOVOS', 4), ('NO_PRAZO', 90),
               ('TEMPO_BOX', 100), ('ESPERA', 15), ('CUSTO_CONHECIDO', 100), ('AGENDADOS', 50), ('EXTRAS', 45)) v (indicador, valor)
on conflict do nothing;
