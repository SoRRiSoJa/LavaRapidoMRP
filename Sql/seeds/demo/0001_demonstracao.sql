-- Dados fictícios de demonstração. Só entram com Seed__Demo=true.
-- Cinco semanas de um lava-rápido tocado por uma pessoa. As placas DEM e os telefones 90000 são inventados.
-- Preços, quantidades de produto por carro e tempos são ilustrativos: não são referência de mercado.

select setseed(0.37);

update parametros_sistema set razao_social = 'Lava Rápido Demonstração Ltda.', nome_fantasia = 'Lava Rápido Demonstração', custo_hora = 22,
       endereco = 'Rua da Loja', numero = '100', bairro = 'Centro', cidade_id = (select id from cidade where nome = 'Campinas' and uf = 'SP'), latitude = -22.905600, longitude = -47.060800;
update conta_corrente set saldo_inicial = 300 where descricao = 'Caixa da loja';
update conta_corrente set saldo_inicial = 6000 where descricao = 'Conta bancária';

-- ------------------------------------------------------------ produtos
create temp table d (codigo text, descricao text, tipo text, un text, custo numeric, venda numeric, minutos int, inicial numeric, minimo numeric, grupo text) on commit drop;
insert into d values
 ('I001', 'Shampoo automotivo concentrado', 'INSUMO', 'ML', 0.0220, 0, 0,  5000, 2000, 'Químicos'),
 ('I002', 'APC limpador multiuso',          'INSUMO', 'ML', 0.0260, 0, 0,  5000, 2000, 'Químicos'),
 ('I003', 'Cera líquida',                   'INSUMO', 'ML', 0.0700, 0, 0,  1200,  500, 'Químicos'),
 ('I004', 'Pretinho para pneus',            'INSUMO', 'ML', 0.0180, 0, 0, 10000, 3000, 'Químicos'),
 ('I005', 'Desengraxante',                  'INSUMO', 'ML', 0.0150, 0, 0,  8000, 3000, 'Químicos'),
 ('I006', 'Limpa-vidros concentrado',       'INSUMO', 'ML', 0.0240, 0, 0,  2000,  500, 'Químicos'),
 ('I007', 'Composto polidor',               'INSUMO', 'G',  0.1800, 0, 0,  1500,  400, 'Químicos'),
 ('I008', 'Vitrificador de pintura',        'INSUMO', 'ML', 3.6000, 0, 0,   150,   50, 'Químicos'),
 ('I009', 'Descontaminante ferroso',        'INSUMO', 'ML', 0.0600, 0, 0,  2500,  500, 'Químicos'),
 ('I010', 'Hidratante de couro',            'INSUMO', 'ML', 0.0900, 0, 0,  1500,  500, 'Químicos'),
 ('I011', 'Pano de microfibra (uso interno)', 'INSUMO', 'UN', 5.5000, 0, 0,  40, 15, 'Panos e escovas'),
 ('I012', 'Disco de polimento',             'INSUMO', 'UN', 32.000, 0, 0,     8,    4, 'Panos e escovas'),
 ('I013', 'Tapete de papel',                'INSUMO', 'UN', 0.3200, 0, 0,   420,  100, 'Descartáveis'),
 ('P001', 'Shampoo diluído 1:100',          'PRE_PREPARO', 'ML', 0, 0, 0,      0, 8000, 'Soluções diluídas'),
 ('P002', 'APC diluído 1:10',               'PRE_PREPARO', 'ML', 0, 0, 0,      0, 1500, 'Soluções diluídas'),
 ('P003', 'Limpa-vidros pronto',            'PRE_PREPARO', 'ML', 0, 0, 0,      0,  500, 'Soluções diluídas'),
 ('S001', 'Ducha',                          'SERVICO', 'UN', 0,   35,  25, 0, 0, 'Lavagens'),
 ('S002', 'Lavagem simples',                'SERVICO', 'UN', 0,   50,  40, 0, 0, 'Lavagens'),
 ('S003', 'Lavagem completa',               'SERVICO', 'UN', 0,   80,  70, 0, 0, 'Lavagens'),
 ('S004', 'Lavagem detalhada',              'SERVICO', 'UN', 0,  180, 150, 0, 0, 'Lavagens'),
 ('S005', 'Enceramento',                    'SERVICO', 'UN', 0,   70,  45, 0, 0, 'Estética automotiva'),
 ('S006', 'Polimento técnico',              'SERVICO', 'UN', 0,  600, 360, 0, 0, 'Estética automotiva'),
 ('S007', 'Vitrificação de pintura',        'SERVICO', 'UN', 0, 1200, 480, 0, 0, 'Estética automotiva'),
 ('S008', 'Higienização interna',           'SERVICO', 'UN', 0,  350, 240, 0, 0, 'Higienização'),
 ('S009', 'Hidratação de couro',            'SERVICO', 'UN', 0,  120,  60, 0, 0, 'Higienização'),
 ('S010', 'Limpeza de motor',               'SERVICO', 'UN', 0,   90,  45, 0, 0, 'Lavagens'),
 ('C001', 'Completa com acabamento',        'COMBO',   'UN', 0,  135,   0, 0, 0, 'Combos'),
 ('C002', 'Carro renovado',                 'COMBO',   'UN', 0,  480,   0, 0, 0, 'Combos'),
 ('M001', 'Aromatizante para carro',        'MERCADORIA', 'UN',  4.80, 12, 0, 30, 15, 'Aromatizantes'),
 ('M002', 'Flanela de microfibra',          'MERCADORIA', 'UN',  6.20, 15, 0, 30, 10, 'Acessórios'),
 ('M003', 'Água mineral 500 ml',            'MERCADORIA', 'UN',  1.25,  4, 0, 90, 24, 'Bebidas'),
 ('M004', 'Refrigerante lata',              'MERCADORIA', 'UN',  2.90,  7, 0, 40, 24, 'Bebidas');

insert into produto (codigo_referencia, descricao, tipo, unidade_medida, preco_custo, preco_venda, duracao_min, estoque_minimo, grupo_id)
select d.codigo, d.descricao, d.tipo, d.un, d.custo, d.venda, d.minutos, d.minimo, g.id from d join grupo g on g.descricao = d.grupo;
insert into produto_tributacao (produto_id, situacao_tributaria) select id, case when tipo in ('SERVICO', 'COMBO') then 'SERVICO' else 'TRIBUTADO' end from produto;
create temp table cod on commit drop as select codigo_referencia as codigo, id from produto;

-- Preço próprio onde o fator não resolve: moto e caminhão têm tabela à parte.
insert into produto_categoria_veiculo (produto_id, categoria_id, preco_venda, duracao_min)
select c.id, k.id, v.preco, v.minutos
  from (values ('S003', 'Moto', 45.00, 45), ('S002', 'Caminhão', 180.00, 100), ('S007', 'Moto', 500.00, 240)) v (codigo, categoria, preco, minutos)
  join cod c on c.codigo = v.codigo join categoria_veiculo k on k.descricao = v.categoria;

-- ------------------------------------------------------------ fichas técnicas (carro sedã)
create temp table f (codigo text, rendimento numeric, tempo int, modo text) on commit drop;
insert into f values
 ('P001', 10000, 5, E'Coloque a água primeiro e o shampoo depois, para não espumar.\nMisture devagar e identifique o galão com a data.'),
 ('P002',  4400, 5, E'Misture 400 ml de APC em 4 litros de água.\nGuarde em borrifador identificado.'),
 ('P003',  2200, 5, 'Misture 200 ml do concentrado em 2 litros de água.'),
 ('S001', 1, null, E'Enxágue de cima para baixo.\nAplique o shampoo, enxágue e seque.'),
 ('S002', 1, null, E'Desengraxe as rodas e enxágue.\nLave de cima para baixo e seque.\nAplique o pretinho nos pneus.'),
 ('S003', 1, null, E'Faça a lavagem externa.\nAspire bancos, tapetes e porta-malas.\nLimpe painel, portas e vidros.\nColoque o tapete de papel.'),
 ('S004', 1, null, E'Descontamine a pintura e as rodas.\nLave com dois baldes.\nLimpe frisos, emblemas, cofre das portas e interior.'),
 ('S005', 1, null, E'Aplique a cera em movimentos leves, uma peça por vez.\nEspere esfumar e retire com microfibra limpa.'),
 ('S006', 1, null, E'Descontamine e isole borrachas.\nCorte, refine e lustre, conferindo com a lanterna.'),
 ('S007', 1, null, E'Trabalhe com a pintura já polida e desengordurada.\nAplique em cruz, nivele e respeite a cura.'),
 ('S008', 1, null, E'Aspire a fundo.\nEscove bancos, teto e carpete com APC.\nExtraia e deixe ventilar.'),
 ('S009', 1, null, E'Limpe o couro e deixe secar.\nEspalhe o hidratante e retire o excesso.'),
 ('S010', 1, null, E'Proteja alternador e módulos.\nAplique o desengraxante com o motor frio e enxágue com pouca pressão.');
create temp table fi (codigo text, item text, quantidade numeric, perda numeric) on commit drop;
insert into fi values
 ('P001','I001',100,1), ('P002','I002',400,1), ('P003','I006',200,1),
 ('S001','P001',900,1.05), ('S001','I011',0.02,1),
 ('S002','P001',1300,1.05), ('S002','I005',60,1.1), ('S002','I004',50,1.1), ('S002','I011',0.03,1),
 ('S003','P001',1500,1.05), ('S003','I005',60,1.1), ('S003','I004',60,1.1), ('S003','P002',120,1.1), ('S003','P003',50,1.1), ('S003','I013',2,1), ('S003','I011',0.05,1),
 ('S004','P001',2200,1.05), ('S004','I009',120,1.1), ('S004','I005',120,1.1), ('S004','I004',80,1.1), ('S004','P002',350,1.1), ('S004','P003',90,1.1), ('S004','I013',2,1), ('S004','I011',0.2,1),
 ('S005','I003',45,1.1), ('S005','I011',0.1,1),
 ('S006','I007',180,1.1), ('S006','I009',150,1.1), ('S006','I012',0.8,1), ('S006','I011',0.6,1),
 ('S007','I008',25,1.05), ('S007','I011',1,1),
 ('S008','P002',1500,1.1), ('S008','P003',80,1.1), ('S008','I011',0.4,1),
 ('S009','I010',80,1.05), ('S009','I011',0.15,1),
 ('S010','I005',250,1.1), ('S010','P001',500,1), ('S010','I011',0.05,1);

-- Primeiro as soluções, porque os serviços usam o custo delas.
do $$
declare r record; adm bigint := (select min(id) from usuario); ficha bigint; total numeric;
begin
  for r in select f.*, p.id, p.tipo from f join produto p on p.codigo_referencia = f.codigo order by f.codigo loop
    insert into ficha_tecnica (produto_id, versao, rendimento, tempo_preparo, modo_preparo, usuario_id, criado_em) values (r.id, 1, r.rendimento, r.tempo, r.modo, adm, now() - interval '40 days') returning id into ficha;
    insert into ficha_tecnica_item (ficha_id, produto_id, quantidade, unidade_medida, fator_perda, custo, ordem)
    select ficha, p.id, fi.quantidade, p.unidade_medida, fi.perda, round(fi.quantidade * fi.perda * p.preco_custo, 4), row_number() over () from fi join produto p on p.codigo_referencia = fi.item where fi.codigo = r.codigo;
    select sum(custo) into total from ficha_tecnica_item where ficha_id = ficha;
    update ficha_tecnica set custo_total = total where id = ficha;
    update produto set preco_custo = round(total / r.rendimento, 6) where id = r.id;
  end loop;
end $$;

insert into combo_item (combo_id, etapa, etapa_descricao, produto_id, quantidade, valor_adicional)
select c.id, v.etapa, v.nome, p.id, 1, v.adicional
  from (values ('C001', 1, 'Lavagem', 'S003', 0), ('C001', 2, 'Acabamento', 'S005', 0), ('C001', 2, 'Acabamento', 'S009', 45),
               ('C002', 1, 'Externa', 'S004', 0), ('C002', 2, 'Interna', 'S008', 0)) v (combo, etapa, nome, item, adicional)
  join cod c on c.codigo = v.combo join cod p on p.codigo = v.item;
update produto p set preco_custo = x.custo from (select combo_id, sum(maior) as custo from (select i.combo_id, max(i.quantidade * q.preco_custo) as maior from combo_item i join produto q on q.id = i.produto_id group by i.combo_id, i.etapa) e group by combo_id) x where p.id = x.combo_id;

-- ------------------------------------------------------------ pessoas e veículos
create temp table c (n int, nome text, bairro text, lat numeric, lon numeric, peso int) on commit drop;
insert into c values
 (1,'Ana Beatriz Moraes','Cambuí',-22.8958,-47.0510,9), (2,'Bruno Tavares','Taquaral',-22.8752,-47.0524,8), (3,'Carla Nogueira','Centro',-22.9071,-47.0632,8), (4,'Diego Farias','Guanabara',-22.8903,-47.0725,7),
 (5,'Elisa Prado','Cambuí',-22.8971,-47.0498,7), (6,'Fábio Rezende','Bonfim',-22.8948,-47.0801,6), (7,'Gabriela Lins','Taquaral',-22.8731,-47.0561,6), (8,'Heitor Campos','Centro',-22.9042,-47.0587,6),
 (9,'Isabela Duarte','Nova Campinas',-22.8993,-47.0387,5), (10,'João Vitor Sales','Ponte Preta',-22.9182,-47.0489,5), (11,'Karina Bastos','Guanabara',-22.8891,-47.0702,5), (12,'Leandro Pires','Vila Industrial',-22.9137,-47.0761,4),
 (13,'Marina Couto','Cambuí',-22.8939,-47.0477,4), (14,'Nelson Queiroz','Centro',-22.9088,-47.0603,4), (15,'Olívia Ramos','Nova Campinas',-22.9012,-47.0369,3), (16,'Paulo Henrique Dias','Taquaral',-22.8767,-47.0499,3),
 (17,'Renata Vasques','Bonfim',-22.8963,-47.0787,3), (18,'Sérgio Matias','Ponte Preta',-22.9201,-47.0512,3), (19,'Tatiana Lopes','Guanabara',-22.8921,-47.0744,2), (20,'Ubiratan Costa','Vila Industrial',-22.9151,-47.0782,2),
 (21,'Vanessa Freire','Centro',-22.9059,-47.0651,2), (22,'Wagner Teles','Cambuí',-22.8982,-47.0521,2), (23,'Yasmin Rocha','Taquaral',-22.8743,-47.0537,0), (24,'Zeca Moreira','Nova Campinas',-22.9003,-47.0401,0);
insert into pessoa (natureza, nome, celular, email, endereco, numero, bairro, cep, cidade_id, latitude, longitude, criado_em)
select 'F', nome, '19900000' || lpad(n::text, 3, '0'), case when n % 3 = 0 then 'cliente' || n || '@exemplo.com.br' end, 'Rua Exemplo', (n * 10)::text, bairro, null, (select cidade_id from parametros_sistema), lat, lon, now() - interval '200 days' from c order by n;
insert into cliente (pessoa_id, observacao) select p.id, case c.n when 1 then 'Prefere aromatizante de lavanda.' when 9 then 'Não usar pretinho nos pneus.' end from c join pessoa p on p.nome = c.nome;
insert into pessoa (natureza, nome, documento, telefone, cidade_id) values
 ('J', 'Química Brilho Demonstração Ltda.', '11222333000181', '1930000001', (select cidade_id from parametros_sistema)), ('J', 'Acessórios Exemplo Ltda.', '11444777000161', '1930000002', (select cidade_id from parametros_sistema));
insert into fornecedor (pessoa_id) select id from pessoa where natureza = 'J';
insert into pessoa (natureza, nome, celular, cidade_id) values ('F', 'Rafael Motorista (exemplo)', '19900000101', (select cidade_id from parametros_sistema));
insert into entregador (pessoa_id, valor_corrida) select id, 12 from pessoa where nome like 'Rafael Motorista%';

create temp table carro (n int, cliente int, placa text, marca text, modelo text, cor text, ano int, categoria text) on commit drop;
insert into carro values
 (1,1,'DEM0A01','Chevrolet','Onix','Prata',2021,'Carro hatch'), (2,1,'DEM0A02','Jeep','Compass','Preto',2022,'SUV'), (3,2,'DEM0A03','Toyota','Corolla','Branco',2020,'Carro sedã'), (4,3,'DEM0A04','Hyundai','HB20','Vermelho',2019,'Carro hatch'),
 (5,4,'DEM0A05','Fiat','Strada','Branco',2023,'Caminhonete'), (6,5,'DEM0A06','Honda','HR-V','Cinza',2021,'SUV'), (7,6,'DEM0107','Volkswagen','Gol','Prata',2012,'Carro hatch'), (8,6,'DEM0A08','Honda','CG 160','Vermelha',2020,'Moto'),
 (9,7,'DEM0A09','Nissan','Kicks','Azul',2022,'SUV'), (10,8,'DEM0A10','Chevrolet','Cruze','Preto',2018,'Carro sedã'), (11,9,'DEM0A11','Toyota','Corolla Cross','Branco',2023,'SUV'), (12,10,'DEM0112','Fiat','Uno','Verde',2010,'Carro hatch'),
 (13,11,'DEM0A13','Volkswagen','T-Cross','Cinza',2021,'SUV'), (14,12,'DEM0A14','Renault','Master','Branca',2019,'Van ou furgão'), (15,12,'DEM0A15','Mercedes-Benz','Accelo 815','Branco',2017,'Caminhão'), (16,13,'DEM0A16','Peugeot','208','Azul',2022,'Carro hatch'),
 (17,14,'DEM0A17','Toyota','Hilux','Prata',2020,'Caminhonete'), (18,15,'DEM0A18','BMW','320i','Preto',2021,'Carro sedã'), (19,16,'DEM0A19','Yamaha','Fazer 250','Preta',2021,'Moto'), (20,17,'DEM0A20','Honda','Civic','Cinza',2019,'Carro sedã'),
 (21,18,'DEM0121','Ford','Ka','Branco',2014,'Carro hatch'), (22,19,'DEM0A22','Chevrolet','S10','Branca',2022,'Caminhonete'), (23,20,'DEM0A23','Fiat','Argo','Vermelho',2020,'Carro hatch'), (24,21,'DEM0A24','Hyundai','Creta','Prata',2022,'SUV'),
 (25,22,'DEM0A25','Volkswagen','Virtus','Preto',2021,'Carro sedã'), (26,23,'DEM0A26','Kia','Sportage','Branco',2020,'SUV'), (27,24,'DEM0A27','Fiat','Pulse','Cinza',2023,'Carro hatch');
insert into veiculo (categoria_id, placa, marca, modelo, cor, ano, criado_em)
select k.id, carro.placa, marca, modelo, cor, ano, now() - interval '200 days' from carro join categoria_veiculo k on k.descricao = carro.categoria order by n;
insert into cliente_veiculo (cliente_id, veiculo_id, desde) select p.id, v.id, now() - interval '200 days' from carro join c on c.n = carro.cliente join pessoa p on p.nome = c.nome join veiculo v on v.placa = carro.placa;
-- Um carro, dois responsáveis.
insert into cliente_veiculo (cliente_id, veiculo_id, desde) select (select id from pessoa where nome = 'Fábio Rezende'), id, now() - interval '100 days' from veiculo where placa = 'DEM0A09';

-- ------------------------------------------------------------ funções da simulação
create function pg_temp.mover(p bigint, t text, o text, q numeric, quando timestamptz, item bigint, prod bigint, nota bigint, mot text) returns numeric language plpgsql as $f$
declare saldo numeric; custo numeric;
begin
  update produto set estoque_atual = estoque_atual + case t when 'ENTRADA' then round(q, 4) else -round(q, 4) end where id = p returning estoque_atual, preco_custo into saldo, custo;
  insert into movimento_estoque (produto_id, tipo, origem, quantidade, saldo_apos, custo_unitario, motivo, venda_item_id, producao_id, nota_fiscal_id, usuario_id, criado_em)
  values (p, t, o, round(q, 4), saldo, custo, mot, item, prod, nota, (select min(id) from usuario), quando);
  return round(q, 4) * custo;
end $f$;

-- Faz uma solução quando o saldo ficou baixo.
create function pg_temp.preparar(cod_p text, quando timestamptz) returns void language plpgsql as $f$
declare p produto; f ficha_tecnica; i record; pr bigint; rend numeric;
begin
  select * into p from produto where codigo_referencia = cod_p;
  if p.estoque_atual >= p.estoque_minimo then return; end if;
  select * into f from ficha_tecnica where produto_id = p.id and ativo;
  rend := round((f.rendimento * (0.95 + random() * 0.05))::numeric, 0);
  insert into producao (ficha_id, produto_id, data_producao, validade, rendimento_previsto, rendimento_real, custo_total, usuario_id, criado_em)
  values (f.id, p.id, quando::date, quando::date + 15, f.rendimento, rend, f.custo_total, (select min(id) from usuario), quando) returning id into pr;
  for i in select produto_id, quantidade * fator_perda as q from ficha_tecnica_item where ficha_id = f.id order by produto_id loop perform pg_temp.mover(i.produto_id, 'SAIDA', 'PRODUCAO', i.q, quando, null, pr, null, null); end loop;
  perform pg_temp.mover(p.id, 'ENTRADA', 'PRODUCAO', rend, quando, null, pr, null, null);
end $f$;

-- Compra de insumos e mercadorias, com nota e conta a pagar.
create function pg_temp.comprar(fornecedor text, numero text, dia date, fator numeric, tipos text[]) returns void language plpgsql as $f$
declare n bigint; forn bigint := (select id from pessoa where nome like fornecedor || '%'); i record; total numeric := 0; seq int := 0; meio bigint := (select id from meio_pagamento where descricao like 'Boleto%'); conta bigint := (select id from conta_corrente where descricao = 'Conta bancária');
begin
  select round(sum(round(d.inicial * fator, 0) * d.custo), 2) into total from d where d.tipo = any(tipos) and d.inicial > 0;
  insert into nota_fiscal (origem, numero_nota, fornecedor_id, data_nota, data_recebimento, valor_total_produtos, valor_total_nota, usuario_id, criado_em)
  values ('MANUAL', numero, forn, dia - 2, dia, total, total, (select min(id) from usuario), dia + time '07:30') returning id into n;
  for i in select p.id, p.descricao, p.unidade_medida, round(d.inicial * fator, 0) as q, d.custo from d join produto p on p.codigo_referencia = d.codigo where d.tipo = any(tipos) and d.inicial > 0 order by p.id loop
    continue when i.q <= 0;
    seq := seq + 1;
    insert into nota_fiscal_item (nota_fiscal_id, numero_item, produto_id, descricao_fornecedor, unidade_compra, quantidade_compra, quantidade_recebida, qtde_embalagem, preco_compra, valor_total, custo_unitario)
    values (n, seq, i.id, i.descricao, i.unidade_medida, i.q, i.q, 1, i.custo, round(i.q * i.custo, 2), i.custo);
    perform pg_temp.mover(i.id, 'ENTRADA', 'COMPRA', i.q, dia + time '07:30', null, null, n, null);
  end loop;
  insert into titulo (tipo, favorecido, descricao, data_emissao, data_vencimento, data_pagamento, valor_bruto, valor_pago, meio_pagamento_id, conta_corrente_id, nota_fiscal_id, status, criado_em)
  select 'PAGAR', (select nome from pessoa where id = forn), 'Nota ' || numero, dia, dia + 21, case when dia + 21 < current_date then dia + 21 end, total, case when dia + 21 < current_date then total end, meio, conta, n,
         case when dia + 21 < current_date then 'QUITADO' else 'ABERTO' end, dia + time '07:30';
end $f$;

-- Lança um item com preço, tempo, baixa e custo.
create function pg_temp.lancar(v bigint, cod_p text, cat categoria_veiculo, quando timestamptz, opcoes text[]) returns int language plpgsql as $f$
declare p produto; e record; preco numeric; minutos int; item bigint; custo numeric := 0; adicional numeric := 0; parte record; folha record;
begin
  select * into p from produto where codigo_referencia = cod_p;
  select * into e from produto_categoria_veiculo where produto_id = p.id and categoria_id = cat.id;
  if p.tipo = 'COMBO' then
    select coalesce(sum(i.valor_adicional), 0), ceil(sum(coalesce(x.duracao_min, ceil(q.duracao_min * cat.fator_tempo)))) into adicional, minutos
      from combo_item i join produto q on q.id = i.produto_id left join produto_categoria_veiculo x on x.produto_id = q.id and x.categoria_id = cat.id where i.combo_id = p.id and q.codigo_referencia = any(opcoes);
  else minutos := case p.tipo when 'SERVICO' then coalesce(e.duracao_min, ceil(p.duracao_min * cat.fator_tempo)) else 0 end; end if;
  preco := case when p.tipo = 'MERCADORIA' or cat.fator_preco = 1 then coalesce(e.preco_venda, p.preco_venda) + adicional when e.preco_venda is not null then e.preco_venda + round(adicional * cat.fator_preco, 0) else round((p.preco_venda + adicional) * cat.fator_preco, 0) end;
  insert into venda_item (venda_id, produto_id, quantidade, preco_unitario, duracao_min, usuario_id, lancado_em) values (v, p.id, 1, preco, minutos, (select min(id) from usuario), quando) returning id into item;
  if p.tipo = 'MERCADORIA' then custo := pg_temp.mover(p.id, 'SAIDA', 'VENDA', 1, quando, item, null, null, null);
  else
    if p.tipo = 'COMBO' then insert into venda_item_escolha select item, i.produto_id, i.quantidade from combo_item i join produto q on q.id = i.produto_id where i.combo_id = p.id and q.codigo_referencia = any(opcoes); end if;
    for folha in select fi.produto_id, sum(fi.quantidade * fi.fator_perda / f.rendimento * case when q.unidade_medida = 'UN' then 1 else cat.fator_consumo end) as q
                   from ficha_tecnica f join ficha_tecnica_item fi on fi.ficha_id = f.id join produto q on q.id = fi.produto_id
                  where f.ativo and f.produto_id in (select p.id where p.tipo = 'SERVICO' union all select produto_id from venda_item_escolha where venda_item_id = item) group by 1 order by 1 loop
      custo := custo + pg_temp.mover(folha.produto_id, 'SAIDA', 'VENDA', folha.q, quando, item, null, null, null);
    end loop;
  end if;
  update venda_item set custo_unitario = round(custo, 6) where id = item;
  return minutos;
end $f$;

-- Recebe o saldo, com prazo, taxa e parcelas do meio.
create function pg_temp.receber(v bigint, cx bigint, dia date, quando timestamptz) returns void language plpgsql as $f$
declare m meio_pagamento; total numeric := (select total from vw_venda_valor where venda_id = v); s numeric := random(); n int; k int; valor numeric; venc date;
begin
  select * into m from meio_pagamento where descricao = case when s < 0.48 then 'Pix' when s < 0.64 then 'Dinheiro' when s < 0.80 then 'Cartão de débito' else 'Cartão de crédito' end;
  n := case when m.tipo = 'CARTAO_CREDITO' and total > 300 then 3 else 1 end;
  for k in 1..n loop
    valor := case when k < n then floor(total / n * 100) / 100 else total - floor(total / n * 100) / 100 * (n - 1) end;
    venc := dia + m.prazo_recebimento * k;
    insert into titulo (tipo, favorecido, descricao, data_emissao, data_vencimento, data_pagamento, parcela, total_parcelas, valor_bruto, taxa_cartao, valor_pago, meio_pagamento_id, conta_corrente_id, caixa_id, venda_id, status, criado_em)
    values ('RECEBER', m.descricao, 'Venda ' || v, dia, venc, case when m.prazo_recebimento = 0 or venc < current_date then venc end, k, n, valor, round(valor * m.taxa / 100, 2),
            case when m.prazo_recebimento = 0 or venc < current_date then valor end, m.id, m.conta_corrente_id, cx, v, case when m.prazo_recebimento = 0 or venc < current_date then 'QUITADO' else 'ABERTO' end, quando);
  end loop;
end $f$;

-- ------------------------------------------------------------ cinco semanas de trabalho
do $$
declare
  adm bigint := (select min(id) from usuario); hoje date := current_date; agora timestamptz := now(); motorista bigint := (select pessoa_id from entregador limit 1);
  d_atual date; h horario_funcionamento; relogio timestamptz; fim_dia timestamptz; chegada timestamptz; inicio timestamptz; pronto timestamptz; saida timestamptz;
  cx bigint; r record; cat categoria_veiculo; v bigint; minutos int; servico text; opcoes text[]; s numeric; origem text; ag bigint; leva text; boxe bigint; din numeric; n int := 0; taxa numeric; km numeric; carros_hoje int;
begin
  perform pg_temp.comprar('Química', '1021', hoje - 36, 1, array['INSUMO']);
  perform pg_temp.comprar('Acessórios', '884', hoje - 36, 1, array['MERCADORIA']);
  for d_atual in select x::date from generate_series(hoje - 35, hoje, interval '1 day') x loop
    select * into h from horario_funcionamento where horario_funcionamento.dia = extract(isodow from d_atual)::int;
    continue when h.abre is null;
    fim_dia := d_atual + h.fecha; relogio := d_atual + h.abre + interval '5 minutes';
    exit when relogio > agora - interval '3 hours' and d_atual = hoje;
    if d_atual = hoje - 14 or d_atual = hoje - 15 and extract(isodow from hoje - 14) = 7 then
      perform pg_temp.comprar('Química', '1187', d_atual, 0.35, array['INSUMO']); perform pg_temp.comprar('Acessórios', '921', d_atual, 0.15, array['MERCADORIA']);
    end if;
    insert into caixa (usuario_id, conta_corrente_id, aberto_em, valor_inicial) values (adm, (select id from conta_corrente where conta_caixa limit 1), d_atual + h.abre - interval '5 minutes', 100) returning id into cx;
    carros_hoje := 0;
    loop
      perform pg_temp.preparar('P001', relogio); perform pg_temp.preparar('P002', relogio); perform pg_temp.preparar('P003', relogio);
      -- quem vem mais tem mais chance; cada carro volta depois de alguns dias
      select ca.*, ve.id as veiculo_id, ve.categoria_id, p.id as cliente_id, c.lat, c.lon, c.bairro, p.endereco || ', ' || p.numero || ', ' || p.bairro as endereco into r
        from carro ca join c on c.n = ca.cliente join pessoa p on p.nome = c.nome join veiculo ve on ve.placa = ca.placa
       where c.peso > 0 and not exists (select 1 from venda x where x.veiculo_id = ve.id and x.aberta_em > relogio - interval '4 days')
         and not (ca.n in (4, 13) and d_atual > hoje - 24) order by -ln(random()) / c.peso limit 1;
      exit when r.n is null;
      select * into cat from categoria_veiculo where id = r.categoria_id;
      s := random(); opcoes := '{}';
      if cat.tipo = 'MOTO' then servico := case when s < 0.6 then 'S002' else 'S003' end;
      elsif cat.tipo = 'CAMINHAO' then servico := 'S002';
      else servico := case when s < 0.10 then 'S001' when s < 0.36 then 'S002' when s < 0.74 then 'S003' when s < 0.80 then 'S004' when s < 0.92 then 'C001' when s < 0.95 then 'S008' when s < 0.975 then 'C002' when s < 0.99 then 'S006' else 'S010' end; end if;
      if servico = 'C001' then opcoes := array['S003', case when random() < 0.7 then 'S005' else 'S009' end]; elsif servico = 'C002' then opcoes := array['S004', 'S008']; end if;
      select ceil(case when servico like 'C%' then (select sum(q.duracao_min) from produto q where q.codigo_referencia = any(opcoes)) else (select duracao_min from produto where codigo_referencia = servico) end * cat.fator_tempo) into minutos;
      exit when relogio + make_interval(mins => minutos + 10) > fim_dia or (d_atual = hoje and relogio + make_interval(mins => minutos + 15) > agora - interval '40 minutes') or (carros_hoje >= 7);
      if h.pausa_inicio is not null and relogio + make_interval(mins => minutos) > d_atual + h.pausa_inicio + interval '20 minutes' and relogio < d_atual + h.pausa_fim then
        -- serviço longo não cabe antes do almoço: tenta outro carro, ou almoça
        if relogio > d_atual + h.pausa_inicio - interval '50 minutes' or random() < 0.15 then relogio := d_atual + h.pausa_fim; end if;
        continue;
      end if;

      n := n + 1; carros_hoje := carros_hoje + 1; ag := null; leva := null; taxa := 0; km := null;
      inicio := relogio; chegada := inicio - make_interval(mins => (3 + random() * 22)::int);
      pronto := inicio + make_interval(secs => (minutos * 60 * (0.86 + random() * 0.36))::int);
      saida := pronto + make_interval(mins => (3 + random() * 30)::int);
      if random() < 0.38 then
        if random() < 0.38 then
          leva := case when random() < 0.7 then 'BUSCAR_E_ENTREGAR' else 'ENTREGAR' end;
          km := greatest(round((sqrt(power((r.lat + 22.9056) * 111, 2) + power((r.lon + 47.0608) * 102, 2)) * 1.3)::numeric, 1), 0.5);
          taxa := greatest(15, round(km * 2 * case leva when 'ENTREGAR' then 1 else 2 end * (2 + 60 / 25.0 * 0.30), 2));
        end if;
        insert into agendamento (cliente_id, veiculo_id, inicio, fim, minutos, status, leva_traz, distancia_km, taxa_leva_traz, usuario_id, criado_em)
        values (r.cliente_id, r.veiculo_id, date_trunc('hour', inicio), date_trunc('hour', inicio) + make_interval(mins => minutos + case when leva is null then 0 else 30 end), minutos + case when leva is null then 0 else 30 end, 'AGENDADO', leva, km, taxa, adm, inicio - make_interval(days => 1 + (random() * 4)::int)) returning id into ag;
      end if;
      boxe := (select id from box order by nome offset (n % 2) limit 1);
      insert into venda (cliente_id, veiculo_id, categoria_veiculo_id, box_id, usuario_id, etapa, taxa_leva_traz, aberta_em, prometida_para, iniciada_em, pronta_em, entregue_em)
      values (r.cliente_id, r.veiculo_id, cat.id, boxe, adm, 'ENTREGUE', taxa, chegada, inicio + make_interval(mins => minutos + 10), inicio, pronto, saida) returning id into v;
      perform pg_temp.lancar(v, servico, cat, chegada, opcoes);
      if random() < 0.16 then perform pg_temp.lancar(v, 'M001', cat, pronto, null); end if;
      if random() < 0.05 then perform pg_temp.lancar(v, 'M002', cat, pronto, null); end if;
      if random() < 0.14 then perform pg_temp.lancar(v, case when random() < 0.6 then 'M003' else 'M004' end, cat, pronto, null); end if;
      if random() < 0.03 then
        insert into venda_item (venda_id, produto_id, quantidade, preco_unitario, cancelado, usuario_id, lancado_em) select v, id, 1, preco_venda, true, adm, chegada from produto where codigo_referencia = 'S005';
      end if;
      if ag is not null then
        insert into agendamento_item (agendamento_id, produto_id, quantidade, preco_unitario, duracao_min, escolhas)
        select ag, i.produto_id, 1, i.preco_unitario, i.duracao_min, coalesce((select array_agg(produto_id) from venda_item_escolha e where e.venda_item_id = i.id), '{}') from venda_item i where i.venda_id = v order by i.id limit 1;
        update agendamento set status = 'CHEGOU', venda_id = v where id = ag;
      end if;
      origem := case when leva = 'BUSCAR_E_ENTREGAR' then 'BUSCA' when random() < 0.62 then 'CAMERA' when random() < 0.8 then 'DIGITADA' else 'CADASTRO' end;
      insert into checkin (veiculo_id, cliente_id, venda_id, agendamento_id, origem, placa_lida, confianca, quilometragem, avarias, usuario_id, criado_em)
      values (r.veiculo_id, r.cliente_id, v, ag, origem, case origem when 'CAMERA' then r.placa end, case origem when 'CAMERA' then round((91 + random() * 9)::numeric, 1) end,
              case when random() < 0.4 then 12000 + r.n * 2300 + (d_atual - (hoje - 35)) * 30 end, case when random() < 0.08 then 'Risco no para-choque traseiro' end, adm, chegada);
      if leva = 'BUSCAR_E_ENTREGAR' then
        insert into corrida (tipo, agendamento_id, venda_id, status, entregador_id, endereco, bairro, distancia_km, taxa, prometida_para, saiu_em, concluida_em, tentativas, repasse, custo_km, criado_em)
        values ('BUSCA', ag, v, 'CONCLUIDA', motorista, r.endereco, r.bairro, km * 2, round(taxa / 2, 2), chegada + make_interval(mins => (random() * 16)::int - 4), chegada - make_interval(mins => 10 + (km * 5)::int), chegada, 1, 12, 0.80, chegada - interval '1 day');
      end if;
      if leva is not null then
        insert into corrida (tipo, agendamento_id, venda_id, status, entregador_id, endereco, bairro, distancia_km, taxa, prometida_para, saiu_em, concluida_em, tentativas, repasse, custo_km, criado_em)
        values ('DEVOLUCAO', ag, v, 'CONCLUIDA', motorista, r.endereco, r.bairro, km * 2, taxa - case leva when 'ENTREGAR' then 0 else round(taxa / 2, 2) end, saida + make_interval(mins => (random() * 18)::int - 14), saida - make_interval(mins => 8 + (km * 5)::int), saida,
                case when random() < 0.1 then 2 else 1 end, 12, 0.80, chegada);
      end if;
      perform pg_temp.receber(v, cx, d_atual, saida);
      update venda set status = 'FECHADA', fechada_em = saida, valor_total = (select total from vw_venda_valor where venda_id = v) where id = v;
      -- intervalo entre carros: o movimento é maior no sábado
      relogio := pronto + make_interval(mins => (4 + random() * case when extract(isodow from d_atual) >= 5 then 14 else 55 end)::int);
    end loop;
    if d_atual < hoje then
      select 100 + coalesce(sum(t.valor_bruto), 0) into din from titulo t join meio_pagamento m on m.id = t.meio_pagamento_id where t.caixa_id = cx and m.tipo = 'DINHEIRO';
      update caixa set status = case when d_atual < hoje - 2 then 'CONCILIADO' else 'FECHADO' end, fechado_em = greatest(fim_dia, relogio) + interval '10 minutes', fechado_por = adm, valor_esperado = din, valor_informado = din + case when random() < 0.12 then -2 when random() < 0.05 then 5 else 0 end where id = cx;
    end if;
  end loop;

  -- faltas e desistências
  insert into agendamento (cliente_id, veiculo_id, inicio, fim, minutos, status, motivo, usuario_id, criado_em)
  select l.cliente_id, l.veiculo_id, q.dia + time '10:00', q.dia + time '11:10', 70, q.st, case q.st when 'CANCELADO' then 'Vai viajar' end, adm, q.dia - interval '2 days'
    from (values (hoje - 4, 'NAO_COMPARECEU', 'DEM0A23'), (hoje - 11, 'CANCELADO', 'DEM0A22'), (hoje - 19, 'NAO_COMPARECEU', 'DEM0121'), (hoje - 25, 'CANCELADO', 'DEM0A26')) q (dia, st, placa)
    join veiculo x on x.placa = q.placa join cliente_veiculo l on l.veiculo_id = x.id;
  insert into agendamento_item (agendamento_id, produto_id, quantidade, preco_unitario, duracao_min) select a.id, p.id, 1, 80, 70 from agendamento a cross join produto p where p.codigo_referencia = 'S003' and not exists (select 1 from agendamento_item i where i.agendamento_id = a.id);
end $$;
