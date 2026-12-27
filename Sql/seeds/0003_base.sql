-- Dados mínimos para operar. Nenhum usuário é criado aqui: o administrador inicial
-- vem da configuração (Seed__AdminSenha), para que nenhuma senha fique no repositório.

insert into parametros_sistema (razao_social, nome_fantasia) values ('Meu Lava Rápido Ltda.', 'Meu Lava Rápido');

insert into conta_corrente (descricao, conta_caixa) values ('Caixa da loja', true);
insert into conta_corrente (descricao) values ('Conta bancária');

insert into meio_pagamento (descricao, tipo, prazo_recebimento, max_parcelas, taxa, conta_corrente_id)
select v.descricao, v.tipo, v.prazo, v.parcelas, v.taxa, c.id
  from (values ('Dinheiro',               'DINHEIRO',        0, 1, 0.00,  'Caixa da loja'),
               ('Pix',                    'PIX',             0, 1, 0.00,  'Conta bancária'),
               ('Boleto / transferência', 'PIX',             0, 1, 0.00,  'Conta bancária'),
               ('Cartão de débito',       'CARTAO_DEBITO',   1, 1, 1.49,  'Conta bancária'),
               ('Cartão de crédito',      'CARTAO_CREDITO', 30, 3, 3.19,  'Conta bancária')
       ) as v (descricao, tipo, prazo, parcelas, taxa, conta)
  join conta_corrente c on c.descricao = v.conta;

insert into categoria (descricao) values ('Serviços'), ('Loja'), ('Insumos'), ('Produção interna');

insert into grupo (descricao, categoria_id)
select v.grupo, c.id
  from (values ('Lavagens', 'Serviços'), ('Estética automotiva', 'Serviços'), ('Higienização', 'Serviços'), ('Combos', 'Serviços'),
               ('Aromatizantes', 'Loja'), ('Acessórios', 'Loja'), ('Bebidas', 'Loja'),
               ('Químicos', 'Insumos'), ('Panos e escovas', 'Insumos'), ('Descartáveis', 'Insumos'),
               ('Soluções diluídas', 'Produção interna')) as v (grupo, categoria)
  join categoria c on c.descricao = v.categoria;

-- O sedã é a referência das fichas (fatores 1). Os demais são um ponto de partida: ajuste em Administração, Categorias de veículo.
insert into categoria_veiculo (tipo, descricao, ordem, fator_preco, fator_consumo, fator_tempo) values
 ('MOTO',        'Moto',                    1, 0.60, 0.40, 0.70),
 ('CARRO',       'Carro hatch',             2, 0.90, 0.85, 0.90),
 ('CARRO',       'Carro sedã',              3, 1.00, 1.00, 1.00),
 ('CARRO',       'SUV',                     4, 1.30, 1.30, 1.25),
 ('CAMINHONETE', 'Caminhonete',             5, 1.40, 1.45, 1.30),
 ('VAN',         'Van ou furgão',           6, 1.70, 1.80, 1.60),
 ('CAMINHAO',    'Caminhão',                7, 3.00, 3.50, 2.50);

insert into box (nome) values ('Box 1'), ('Box 2');

insert into horario_funcionamento (dia, abre, fecha, pausa_inicio, pausa_fim)
select d, time '08:00', time '18:00', time '12:00', time '13:00' from generate_series(1, 5) d
union all select 6, '08:00', '14:00', null, null
union all select 7, null, null, null, null;
