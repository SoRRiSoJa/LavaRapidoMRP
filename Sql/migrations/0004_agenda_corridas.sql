-- Agendamento, check-in e leva-e-traz.

create table agendamento (
    id              bigint generated always as identity primary key,
    cliente_id      bigint not null references cliente (pessoa_id),
    veiculo_id      bigint not null references veiculo (id),
    inicio          timestamptz not null,           -- com busca, é a hora de sair para buscar
    fim             timestamptz not null,           -- serviço e deslocamento somados, dentro do expediente
    minutos         integer not null check (minutos > 0),
    status          varchar(15) not null default 'AGENDADO' check (status in ('AGENDADO', 'CONFIRMADO', 'CHEGOU', 'CANCELADO', 'NAO_COMPARECEU')),
    leva_traz       varchar(20) check (leva_traz in ('BUSCAR', 'ENTREGAR', 'BUSCAR_E_ENTREGAR')),
    distancia_km    numeric(6, 2) check (distancia_km > 0),   -- só de ida, pelas ruas
    taxa_leva_traz  numeric(14, 2) not null default 0 check (taxa_leva_traz >= 0),
    observacao      varchar(300),
    motivo          varchar(200),
    venda_id        bigint unique references venda (id),
    usuario_id      bigint not null references usuario (id),
    criado_em       timestamptz not null default now(),
    check (fim > inicio),
    check ((status = 'CHEGOU') = (venda_id is not null)),
    check ((leva_traz is null) = (distancia_km is null)),
    check (leva_traz is not null or taxa_leva_traz = 0)
);
create index ix_agendamento_inicio on agendamento (inicio);
create index ix_agendamento_cliente on agendamento (cliente_id);
create index ix_agendamento_veiculo on agendamento (veiculo_id);

create table agendamento_item (
    id             bigint generated always as identity primary key,
    agendamento_id bigint not null references agendamento (id) on delete cascade,
    produto_id     bigint not null references produto (id),
    quantidade     numeric(14, 4) not null check (quantidade > 0),
    preco_unitario numeric(14, 2) not null check (preco_unitario >= 0),   -- preço combinado: vale na chegada
    duracao_min    integer not null check (duracao_min >= 0),
    escolhas       bigint[] not null default '{}'                         -- opções do combo
);
create index ix_agendamento_item on agendamento_item (agendamento_id);
create index ix_agendamento_item_produto on agendamento_item (produto_id);

-- Entrada do veículo na loja. A placa é digitada ou lida de uma foto; a foto não é guardada.
create table checkin (
    id             bigint generated always as identity primary key,
    veiculo_id     bigint not null references veiculo (id),
    cliente_id     bigint not null references cliente (pessoa_id),
    venda_id       bigint not null unique references venda (id),
    agendamento_id bigint references agendamento (id),
    origem         varchar(10) not null check (origem in ('CAMERA', 'DIGITADA', 'BUSCA', 'CADASTRO')),   -- BUSCA: chegou pelo leva-e-traz; CADASTRO: escolhido na ficha do cliente
    placa_lida     varchar(10),                                      -- o que a câmera leu, antes da conferência
    confianca      numeric(5, 2) check (confianca between 0 and 100),
    quilometragem  integer check (quilometragem between 0 and 9999999),
    avarias        varchar(500),                                     -- riscos e amassados vistos na chegada
    usuario_id     bigint not null references usuario (id),
    criado_em      timestamptz not null default now(),
    check (origem = 'CAMERA' or (placa_lida is null and confianca is null))
);
create index ix_checkin_veiculo on checkin (veiculo_id, criado_em desc);
create index ix_checkin_cliente on checkin (cliente_id);
create index ix_checkin_criado_em on checkin (criado_em);
create index ix_checkin_agendamento on checkin (agendamento_id) where agendamento_id is not null;

-- Uma linha por viagem de ida e volta: buscar o carro ou devolvê-lo.
create table corrida (
    id             bigint generated always as identity primary key,
    tipo           varchar(10) not null check (tipo in ('BUSCA', 'DEVOLUCAO')),
    agendamento_id bigint references agendamento (id),
    venda_id       bigint references venda (id),
    status         varchar(10) not null default 'PENDENTE' check (status in ('PENDENTE', 'EM_ROTA', 'CONCLUIDA', 'FALHOU', 'CANCELADA')),
    entregador_id  bigint references entregador (pessoa_id),               -- nulo: quem dirige é a própria equipe
    endereco       varchar(300) not null,                                  -- cópia: mudar o cadastro não muda a corrida
    bairro         varchar(80),
    distancia_km   numeric(6, 2) not null check (distancia_km > 0),        -- rodada: ida e volta
    taxa           numeric(14, 2) not null default 0 check (taxa >= 0),    -- parte da taxa cobrada do cliente
    prometida_para timestamptz not null,
    saiu_em        timestamptz,
    concluida_em   timestamptz,
    tentativas     integer not null default 0,
    repasse        numeric(14, 2) not null default 0 check (repasse >= 0),
    custo_km       numeric(14, 2) not null default 0 check (custo_km >= 0),
    titulo_id      bigint references titulo (id),                          -- conta a pagar do acerto com o entregador
    motivo         varchar(200),
    anonimizada_em timestamptz,
    criado_em      timestamptz not null default now(),
    check (agendamento_id is not null or venda_id is not null),
    check (status not in ('EM_ROTA', 'CONCLUIDA') or saiu_em is not null),
    check ((status in ('CONCLUIDA', 'CANCELADA')) = (concluida_em is not null)),
    check (titulo_id is null or status = 'CONCLUIDA')
);
create index ix_corrida_andamento on corrida (prometida_para) where status in ('PENDENTE', 'EM_ROTA', 'FALHOU');
create index ix_corrida_concluida on corrida (concluida_em) where concluida_em is not null;
create index ix_corrida_agendamento on corrida (agendamento_id) where agendamento_id is not null;
create index ix_corrida_venda on corrida (venda_id) where venda_id is not null;
create index ix_corrida_entregador on corrida (entregador_id) where entregador_id is not null;
create index ix_corrida_acertar on corrida (entregador_id) where status = 'CONCLUIDA' and titulo_id is null and repasse > 0;
create index ix_corrida_titulo on corrida (titulo_id) where titulo_id is not null;
