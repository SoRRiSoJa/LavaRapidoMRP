-- Cadastros de base: localidades, pessoas, veículos, usuários, produtos, contas e parâmetros.

create extension if not exists pg_trgm;
create extension if not exists unaccent;

-- unaccent() é STABLE; a versão IMMUTABLE permite usá-la em índice de busca.
create function normalizar(texto text) returns text
    language sql immutable parallel safe strict
    as $$ select lower(public.unaccent('public.unaccent'::regdictionary, texto)) $$;

create table estado (
    uf   char(2) primary key,
    nome varchar(60) not null
);

create table cidade (
    id   integer primary key,              -- código IBGE: é o cMun da NF-e
    nome varchar(100) not null,
    uf   char(2) not null references estado (uf)
);
create index ix_cidade_uf_nome on cidade (uf, nome);

create table banco (
    id   integer primary key,              -- código de compensação
    nome varchar(120) not null
);

-- Supertipo de cliente, fornecedor e entregador.
create table pessoa (
    id                 bigint generated always as identity primary key,
    natureza           char(1) not null check (natureza in ('F', 'J')),
    nome               varchar(150) not null,       -- razão social quando PJ
    nome_fantasia      varchar(150),
    documento          varchar(14),                 -- CPF ou CNPJ (alfanumérico desde 2026), sem máscara
    inscricao_estadual varchar(20),
    celular            varchar(11) check (celular ~ '^[1-9][0-9]{9,10}$'),    -- DDD + número; é o WhatsApp
    telefone           varchar(11) check (telefone ~ '^[1-9][0-9]{9,10}$'),   -- residencial ou comercial
    email              varchar(150),
    endereco           varchar(150),
    numero             varchar(10),
    complemento        varchar(80),
    bairro             varchar(80),
    cep                varchar(8),
    cidade_id          integer references cidade (id),
    latitude           numeric(9, 6) check (latitude between -90 and 90),      -- vem do CEP; base do leva-e-traz
    longitude          numeric(9, 6) check (longitude between -180 and 180),
    anonimizada_em     timestamptz,
    criado_em          timestamptz not null default now(),
    atualizado_em      timestamptz not null default now(),
    check ((latitude is null) = (longitude is null))
);
create unique index ux_pessoa_documento on pessoa (documento) where documento is not null;
create index ix_pessoa_nome_busca on pessoa using gin (normalizar(nome) gin_trgm_ops);
create index ix_pessoa_cidade on pessoa (cidade_id);
create index ix_pessoa_celular on pessoa (celular) where celular is not null;

create table cliente (
    pessoa_id  bigint primary key references pessoa (id),
    observacao text,
    ativo      boolean not null default true
);

create table fornecedor (
    pessoa_id  bigint primary key references pessoa (id),
    observacao text,
    ativo      boolean not null default true
);

-- Quem busca e devolve carros. Não tem acesso ao sistema.
create table entregador (
    pessoa_id     bigint primary key references pessoa (id),
    valor_corrida numeric(14, 2) not null default 0 check (valor_corrida >= 0),
    observacao    text,
    ativo         boolean not null default true
);

create table usuario (
    id         bigint generated always as identity primary key,
    login      varchar(50) not null,
    senha_hash varchar(200) not null,
    nivel      varchar(20) not null check (nivel in ('ADMINISTRADOR', 'ATENDENTE')),
    ativo      boolean not null default true,
    criado_em  timestamptz not null default now()
);
create unique index ux_usuario_login on usuario (lower(login));

-- Tipo e tamanho do veículo mudam preço, tempo e consumo de produto. É cadastro: cada casa separa como quiser.
create table categoria_veiculo (
    id            bigint generated always as identity primary key,
    tipo          varchar(12) not null check (tipo in ('CARRO', 'MOTO', 'CAMINHONETE', 'VAN', 'CAMINHAO', 'OUTRO')),
    descricao     varchar(60) not null unique,
    ordem         smallint not null default 0,
    fator_preco   numeric(5, 2) not null default 1 check (fator_preco between 0.1 and 20),
    fator_consumo numeric(5, 2) not null default 1 check (fator_consumo between 0.1 and 20),
    fator_tempo   numeric(5, 2) not null default 1 check (fator_tempo between 0.1 and 20),
    ativo         boolean not null default true
);

create table veiculo (
    id           bigint generated always as identity primary key,
    categoria_id bigint not null references categoria_veiculo (id),
    placa        varchar(7) check (placa ~ '^[A-Z]{3}[0-9][A-Z0-9][0-9]{2}$'),  -- nula em veículo novo e depois da anonimização
    marca        varchar(40),
    modelo       varchar(80) not null,
    cor          varchar(30),
    ano          smallint check (ano between 1900 and 2100),
    observacao   varchar(200),
    ativo        boolean not null default true,
    criado_em    timestamptz not null default now()
);
create unique index ux_veiculo_placa on veiculo (placa) where placa is not null;
create index ix_veiculo_categoria on veiculo (categoria_id);

-- Um cliente tem vários veículos, e um veículo pode ter mais de um responsável (casal, empresa).
-- Carro vendido: o vínculo antigo termina, o histórico fica.
create table cliente_veiculo (
    cliente_id bigint not null references cliente (pessoa_id),
    veiculo_id bigint not null references veiculo (id),
    desde      timestamptz not null default now(),
    ate        timestamptz,
    primary key (cliente_id, veiculo_id),
    check (ate is null or ate >= desde)
);
create index ix_cliente_veiculo_veiculo on cliente_veiculo (veiculo_id) where ate is null;

create table categoria (
    id        bigint generated always as identity primary key,
    descricao varchar(80) not null unique
);

create table grupo (
    id           bigint generated always as identity primary key,
    descricao    varchar(80) not null,
    categoria_id bigint not null references categoria (id),
    unique (categoria_id, descricao)
);

-- Código automático quando o usuário não informa um.
create sequence produto_codigo_seq start 1001;

create table produto (
    id                bigint generated always as identity primary key,
    codigo_referencia varchar(30) not null unique,
    descricao         varchar(150) not null,
    gtin              varchar(14),
    tipo              varchar(20) not null check (tipo in ('INSUMO', 'MERCADORIA', 'PRE_PREPARO', 'SERVICO', 'COMBO')),
    unidade_medida    varchar(4) not null check (unidade_medida in ('KG', 'G', 'MG', 'L', 'ML', 'CM', 'UN')),
    qtde_embalagem    numeric(14, 4) not null default 1 check (qtde_embalagem > 0),
    ncm               varchar(8),
    duracao_min       integer not null default 0 check (duracao_min between 0 and 14400),  -- na categoria de referência
    preco_custo       numeric(14, 6) not null default 0 check (preco_custo >= 0),  -- médio, por unidade_medida
    preco_venda       numeric(14, 2) not null default 0 check (preco_venda >= 0),
    estoque_atual     numeric(16, 4) not null default 0 check (estoque_atual >= 0),
    estoque_minimo    numeric(16, 4) not null default 0 check (estoque_minimo >= 0),
    grupo_id          bigint not null references grupo (id),
    ativo             boolean not null default true,
    criado_em         timestamptz not null default now(),
    atualizado_em     timestamptz not null default now(),
    -- serviço e combo não têm saldo: a venda explode a composição
    check (tipo not in ('SERVICO', 'COMBO') or estoque_atual = 0),
    check (tipo <> 'SERVICO' or duracao_min > 0),
    check (tipo = 'SERVICO' or duracao_min = 0)
);
create index ix_produto_descricao_busca on produto using gin (normalizar(descricao) gin_trgm_ops);
create index ix_produto_grupo on produto (grupo_id);
create index ix_produto_tipo_descricao on produto (tipo, descricao) where ativo;
create index ix_produto_gtin on produto (gtin) where gtin is not null;
create index ix_produto_estoque_baixo on produto (id) where ativo and estoque_atual < estoque_minimo;

-- Exceção à regra da categoria: preço ou tempo próprios. Sem linha, vale o valor de base × fator.
create table produto_categoria_veiculo (
    produto_id   bigint not null references produto (id) on delete cascade,
    categoria_id bigint not null references categoria_veiculo (id),
    preco_venda  numeric(14, 2) check (preco_venda > 0),
    duracao_min  integer check (duracao_min between 1 and 14400),
    primary key (produto_id, categoria_id),
    check (preco_venda is not null or duracao_min is not null)
);
create index ix_produto_categoria_veiculo on produto_categoria_veiculo (categoria_id);

-- 1:1 com produto. Códigos em texto: como número perderiam o zero à esquerda.
create table produto_tributacao (
    produto_id          bigint primary key references produto (id) on delete cascade,
    percentual_pis      numeric(7, 4) not null default 0 check (percentual_pis >= 0),
    cst_pis             varchar(3),
    cfop                varchar(4),
    cst_cofins          varchar(3),
    percentual_cofins   numeric(7, 4) not null default 0 check (percentual_cofins >= 0),
    csosn               varchar(4),
    aliquota_csosn      numeric(7, 4) not null default 0 check (aliquota_csosn >= 0),
    cest                varchar(7),
    aliquota_icms       numeric(7, 4) not null default 0 check (aliquota_icms >= 0),
    aliquota_federal    numeric(7, 4) not null default 0 check (aliquota_federal >= 0),
    aliquota_estadual   numeric(7, 4) not null default 0 check (aliquota_estadual >= 0),
    aliquota_municipal  numeric(7, 4) not null default 0 check (aliquota_municipal >= 0),
    situacao_tributaria varchar(30) not null default 'TRIBUTADO'
        check (situacao_tributaria in ('NAO_INCIDENTE', 'SERVICO', 'SUBSTITUICAO_TRIBUTARIA', 'ISENTO', 'TRIBUTADO'))
);

create table conta_corrente (
    id            bigint generated always as identity primary key,
    descricao     varchar(80) not null unique,
    agencia       varchar(10),
    conta         varchar(20),
    banco_id      integer references banco (id),
    conta_caixa   boolean not null default false,
    saldo_inicial numeric(14, 2) not null default 0,
    ativo         boolean not null default true
);

create table meio_pagamento (
    id                bigint generated always as identity primary key,
    descricao         varchar(80) not null unique,
    tipo              varchar(20) not null
                      check (tipo in ('DINHEIRO', 'PIX', 'CARTAO_DEBITO', 'CARTAO_CREDITO', 'CHEQUE')),
    prazo_recebimento integer not null default 0 check (prazo_recebimento >= 0),  -- dias
    max_parcelas      integer not null default 1 check (max_parcelas between 1 and 24),
    taxa              numeric(7, 4) not null default 0 check (taxa >= 0 and taxa < 100),
    conta_corrente_id bigint not null references conta_corrente (id),
    ativo             boolean not null default true,
    check (tipo <> 'DINHEIRO' or (prazo_recebimento = 0 and max_parcelas = 1))
);
create index ix_meio_pagamento_conta on meio_pagamento (conta_corrente_id);

-- Vaga de trabalho na garagem.
create table box (
    id    bigint generated always as identity primary key,
    nome  varchar(40) not null unique,
    ativo boolean not null default true
);

-- Linha única com os dados do estabelecimento, a agenda e o preço do leva-e-traz.
create table parametros_sistema (
    id                 smallint primary key default 1 check (id = 1),
    razao_social       varchar(150) not null,
    nome_fantasia      varchar(150) not null,
    cnpj               varchar(14),
    inscricao_estadual varchar(20),
    email              varchar(150),
    telefone           varchar(20),
    endereco           varchar(150),
    numero             varchar(10),
    complemento        varchar(80),
    bairro             varchar(80),
    cep                varchar(8),
    cidade_id          integer references cidade (id),
    latitude           numeric(9, 6) check (latitude between -90 and 90),
    longitude          numeric(9, 6) check (longitude between -180 and 180),
    logo               bytea,
    insumos_alvo       numeric(5, 2) not null default 15 check (insumos_alvo > 0 and insumos_alvo < 100),
    custo_hora         numeric(14, 2) not null default 0 check (custo_hora >= 0),   -- mão de obra, para a margem do serviço
    -- agenda
    simultaneos        integer not null default 1 check (simultaneos between 1 and 20),
    passo_agenda       integer not null default 30 check (passo_agenda in (10, 15, 20, 30, 60)),
    -- leva-e-traz
    lt_minimo              numeric(14, 2) not null default 15 check (lt_minimo >= 0),
    lt_valor_km            numeric(14, 2) not null default 2 check (lt_valor_km >= 0),
    lt_valor_minuto        numeric(14, 2) not null default 0.30 check (lt_valor_minuto >= 0),
    lt_custo_km            numeric(14, 2) not null default 0.80 check (lt_custo_km >= 0),        -- combustível e desgaste
    lt_velocidade          integer not null default 25 check (lt_velocidade between 5 and 100),  -- km/h na cidade
    lt_fator_rota          numeric(4, 2) not null default 1.30 check (lt_fator_rota between 1 and 3), -- ruas ÷ linha reta
    lt_raio_km             numeric(5, 1) not null default 15 check (lt_raio_km > 0),
    lt_ocupacao_alta       integer not null default 80 check (lt_ocupacao_alta between 1 and 100),
    lt_acrescimo_alta      numeric(5, 2) not null default 20 check (lt_acrescimo_alta between 0 and 200),
    lt_ocupacao_baixa      integer not null default 30 check (lt_ocupacao_baixa between 0 and 100),
    lt_desconto_baixa      numeric(5, 2) not null default 10 check (lt_desconto_baixa between 0 and 90),
    lt_desconto_visita     numeric(5, 2) not null default 3 check (lt_desconto_visita between 0 and 90),
    lt_desconto_visita_max numeric(5, 2) not null default 15 check (lt_desconto_visita_max between 0 and 90),
    check ((latitude is null) = (longitude is null)),
    check (lt_ocupacao_baixa < lt_ocupacao_alta)
);

-- 1 é segunda-feira. Sem abertura, o dia é fechado.
create table horario_funcionamento (
    dia          smallint primary key check (dia between 1 and 7),
    abre         time,
    fecha        time,
    pausa_inicio time,
    pausa_fim    time,
    check ((abre is null) = (fecha is null)),
    check (abre is null or abre < fecha),
    check ((pausa_inicio is null) = (pausa_fim is null)),
    check (pausa_inicio is null or (abre < pausa_inicio and pausa_inicio < pausa_fim and pausa_fim < fecha))
);

-- Feriado ou folga: a agenda não oferece horários.
create table agenda_bloqueio (
    data   date primary key,
    motivo varchar(80) not null
);
