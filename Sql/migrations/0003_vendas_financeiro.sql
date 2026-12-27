-- Caixa, ordens de serviço, títulos, notas de entrada e razão de estoque.

create table caixa (
    id                bigint generated always as identity primary key,
    usuario_id        bigint not null references usuario (id),
    conta_corrente_id bigint not null references conta_corrente (id),
    aberto_em         timestamptz not null default now(),
    fechado_em        timestamptz,
    fechado_por       bigint references usuario (id),
    valor_inicial     numeric(14, 2) not null check (valor_inicial >= 0),
    valor_informado   numeric(14, 2) check (valor_informado >= 0),    -- contagem no fechamento
    valor_esperado    numeric(14, 2),
    status            varchar(12) not null default 'ABERTO' check (status in ('ABERTO', 'FECHADO', 'CONCILIADO')),
    check ((status = 'ABERTO') = (fechado_em is null))
);
create unique index ux_caixa_aberto on caixa ((true)) where status = 'ABERTO';  -- um turno por vez
create index ix_caixa_aberto_em on caixa (aberto_em desc);

-- Ordem de serviço. O cliente é obrigatório: nenhuma venda existe sem ele.
-- Sem veículo é venda só de mercadoria, que não passa pela garagem.
create table venda (
    id               bigint generated always as identity primary key,
    cliente_id       bigint not null references cliente (pessoa_id),
    veiculo_id       bigint references veiculo (id),
    categoria_veiculo_id bigint references categoria_veiculo (id),   -- cópia: corrigir o cadastro não muda o preço cobrado
    box_id           bigint references box (id),
    usuario_id       bigint not null references usuario (id),
    status           varchar(10) not null default 'ABERTA' check (status in ('ABERTA', 'FECHADA', 'CANCELADA')),
    etapa            varchar(10) check (etapa in ('FILA', 'LAVANDO', 'PRONTO', 'ENTREGUE')),
    taxa_leva_traz   numeric(14, 2) not null default 0 check (taxa_leva_traz >= 0),
    valor_total      numeric(14, 2) not null default 0 check (valor_total >= 0),
    observacao       varchar(300),
    aberta_em        timestamptz not null default now(),             -- chegada do carro
    prometida_para   timestamptz,
    iniciada_em      timestamptz,
    pronta_em        timestamptz,
    entregue_em      timestamptz,
    fechada_em       timestamptz,
    motivo           varchar(200),
    check ((status = 'ABERTA') = (fechada_em is null)),
    check ((veiculo_id is null) = (etapa is null)),
    check ((veiculo_id is null) = (categoria_veiculo_id is null)),
    check (etapa is distinct from 'LAVANDO' or (box_id is not null and iniciada_em is not null)),
    check (etapa is distinct from 'PRONTO' or pronta_em is not null),
    check (etapa is distinct from 'ENTREGUE' or entregue_em is not null),
    check (status <> 'FECHADA' or etapa is null or etapa = 'ENTREGUE')
);
create unique index ux_venda_box_ocupado on venda (box_id) where status = 'ABERTA' and etapa = 'LAVANDO';
create unique index ux_venda_veiculo_aberta on venda (veiculo_id) where status = 'ABERTA' and etapa <> 'ENTREGUE';
create index ix_venda_aberta on venda (aberta_em) where status = 'ABERTA';
create index ix_venda_fechada_em on venda (fechada_em) where status = 'FECHADA';
create index ix_venda_cliente on venda (cliente_id, aberta_em desc);
create index ix_venda_veiculo on venda (veiculo_id) where veiculo_id is not null;

create table venda_item (
    id              bigint generated always as identity primary key,
    venda_id        bigint not null references venda (id),
    produto_id      bigint not null references produto (id),
    quantidade      numeric(14, 4) not null check (quantidade > 0),
    preco_unitario  numeric(14, 2) not null check (preco_unitario >= 0),
    custo_unitario  numeric(14, 6) not null default 0 check (custo_unitario >= 0),
    duracao_min     integer not null default 0 check (duracao_min >= 0),  -- prevista, por unidade, já na categoria do veículo
    observacao      varchar(200),
    cancelado       boolean not null default false,
    usuario_id      bigint not null references usuario (id),
    lancado_em      timestamptz not null default now()
);
create index ix_venda_item_venda on venda_item (venda_id);
create index ix_venda_item_produto on venda_item (produto_id) where not cancelado;

create table venda_item_escolha (
    venda_item_id bigint not null references venda_item (id) on delete cascade,
    produto_id    bigint not null references produto (id),
    quantidade    numeric(14, 4) not null check (quantidade > 0),   -- por unidade de combo
    primary key (venda_item_id, produto_id)
);
create index ix_venda_item_escolha_produto on venda_item_escolha (produto_id);

create table nota_fiscal (
    id                   bigint generated always as identity primary key,
    origem               varchar(6) not null check (origem in ('MANUAL', 'XML')),
    chave_acesso         varchar(44) unique,
    numero_nota          varchar(15) not null,
    serie                varchar(5) not null default '1',
    fornecedor_id        bigint not null references fornecedor (pessoa_id),
    data_pedido          date,
    data_nota            date not null,
    data_recebimento     date not null,
    base_calculo_icms    numeric(14, 2) not null default 0 check (base_calculo_icms >= 0),
    valor_icms           numeric(14, 2) not null default 0 check (valor_icms >= 0),
    base_icms_subst      numeric(14, 2) not null default 0 check (base_icms_subst >= 0),
    valor_icms_subst     numeric(14, 2) not null default 0 check (valor_icms_subst >= 0),
    valor_total_ipi      numeric(14, 2) not null default 0 check (valor_total_ipi >= 0),
    outras_despesas      numeric(14, 2) not null default 0 check (outras_despesas >= 0), -- inclui frete e seguro
    desconto             numeric(14, 2) not null default 0 check (desconto >= 0),
    valor_total_produtos numeric(14, 2) not null check (valor_total_produtos >= 0),
    valor_total_nota     numeric(14, 2) not null check (valor_total_nota >= 0),
    observacao           text,
    usuario_id           bigint not null references usuario (id),
    criado_em            timestamptz not null default now(),
    unique (fornecedor_id, serie, numero_nota)
);
create index ix_nota_fiscal_recebimento on nota_fiscal (data_recebimento desc);

create table nota_fiscal_item (
    id                   bigint generated always as identity primary key,
    nota_fiscal_id       bigint not null references nota_fiscal (id) on delete cascade,
    numero_item          integer not null,
    produto_id           bigint not null references produto (id),
    codigo_fornecedor    varchar(60),
    descricao_fornecedor varchar(200),
    unidade_compra       varchar(10) not null,
    quantidade_compra    numeric(14, 4) not null check (quantidade_compra > 0),
    quantidade_recebida  numeric(14, 4) not null check (quantidade_recebida >= 0),
    qtde_embalagem       numeric(14, 4) not null check (qtde_embalagem > 0), -- unidades de estoque por unidade de compra
    preco_compra         numeric(16, 6) not null check (preco_compra >= 0),
    valor_ipi            numeric(14, 2) not null default 0 check (valor_ipi >= 0),
    valor_icms_subst     numeric(14, 2) not null default 0 check (valor_icms_subst >= 0),
    outras_despesas      numeric(14, 2) not null default 0 check (outras_despesas >= 0),
    desconto             numeric(14, 2) not null default 0 check (desconto >= 0),
    valor_total          numeric(14, 2) not null check (valor_total >= 0),
    custo_unitario       numeric(14, 6) not null check (custo_unitario >= 0),
    unique (nota_fiscal_id, numero_item)
);
create index ix_nota_item_produto on nota_fiscal_item (produto_id);

-- Vínculo aprendido: código do item no fornecedor -> produto e conversão de embalagem.
create table fornecedor_produto (
    fornecedor_id     bigint not null references fornecedor (pessoa_id),
    codigo_fornecedor varchar(60) not null,
    unidade_compra    varchar(10) not null,
    produto_id        bigint not null references produto (id),
    qtde_embalagem    numeric(14, 4) not null check (qtde_embalagem > 0),
    atualizado_em     timestamptz not null default now(),
    primary key (fornecedor_id, codigo_fornecedor, unidade_compra)
);
create index ix_fornecedor_produto_produto on fornecedor_produto (produto_id);

-- Contas a pagar e a receber.
create table titulo (
    id                bigint generated always as identity primary key,
    tipo              varchar(8) not null check (tipo in ('PAGAR', 'RECEBER')),
    favorecido        varchar(150) not null,
    descricao         varchar(200) not null,
    observacao        text,
    data_emissao      date not null,
    data_vencimento   date not null,
    data_pagamento    date,
    parcela           integer not null default 1 check (parcela > 0),
    total_parcelas    integer not null default 1,
    valor_bruto       numeric(14, 2) not null check (valor_bruto > 0),
    encargos          numeric(14, 2) not null default 0 check (encargos >= 0),
    desconto          numeric(14, 2) not null default 0 check (desconto >= 0),
    acrescimo         numeric(14, 2) not null default 0 check (acrescimo >= 0),
    taxa_cartao       numeric(14, 2) not null default 0 check (taxa_cartao >= 0),
    valor_pago        numeric(14, 2) check (valor_pago >= 0),
    meio_pagamento_id bigint not null references meio_pagamento (id),
    conta_corrente_id bigint not null references conta_corrente (id),
    caixa_id          bigint references caixa (id),
    venda_id          bigint references venda (id),
    nota_fiscal_id    bigint references nota_fiscal (id),
    status            varchar(10) not null default 'ABERTO' check (status in ('ABERTO', 'QUITADO', 'CANCELADO')),
    criado_em         timestamptz not null default now(),
    check (parcela <= total_parcelas),
    check (desconto < valor_bruto + encargos + acrescimo),
    check ((status = 'QUITADO') = (data_pagamento is not null and valor_pago is not null))
);
create index ix_titulo_vencimento on titulo (tipo, data_vencimento) where status = 'ABERTO';
create index ix_titulo_pagamento on titulo (conta_corrente_id, data_pagamento) where status = 'QUITADO';
create index ix_titulo_venda on titulo (venda_id) where venda_id is not null;
create index ix_titulo_caixa on titulo (caixa_id) where caixa_id is not null;
create index ix_titulo_nota on titulo (nota_fiscal_id) where nota_fiscal_id is not null;
create index ix_titulo_meio on titulo (meio_pagamento_id);

create table caixa_movimento (
    id         bigint generated always as identity primary key,
    caixa_id   bigint not null references caixa (id),
    tipo       varchar(10) not null check (tipo in ('SANGRIA', 'SUPRIMENTO')),
    valor      numeric(14, 2) not null check (valor > 0),
    observacao varchar(200) not null,
    titulo_id  bigint references titulo (id),
    usuario_id bigint not null references usuario (id),
    data       timestamptz not null default now()
);
create index ix_caixa_movimento_caixa on caixa_movimento (caixa_id);

-- Razão do estoque: toda variação de saldo tem uma linha aqui.
create table movimento_estoque (
    id             bigint generated always as identity primary key,
    produto_id     bigint not null references produto (id),
    tipo           varchar(7) not null check (tipo in ('ENTRADA', 'SAIDA')),
    origem         varchar(12) not null check (origem in ('COMPRA', 'PRODUCAO', 'VENDA', 'ESTORNO', 'AJUSTE')),
    quantidade     numeric(16, 4) not null check (quantidade > 0),
    saldo_apos     numeric(16, 4) not null check (saldo_apos >= 0),
    custo_unitario numeric(14, 6) not null default 0,
    motivo         varchar(200),
    venda_item_id  bigint references venda_item (id),
    producao_id    bigint references producao (id),
    nota_fiscal_id bigint references nota_fiscal (id),
    usuario_id     bigint not null references usuario (id),
    criado_em      timestamptz not null default now(),
    check (origem <> 'AJUSTE' or motivo is not null)
);
create index ix_movimento_produto on movimento_estoque (produto_id, id desc);
create index ix_movimento_venda_item on movimento_estoque (venda_item_id) where venda_item_id is not null;
create index ix_movimento_producao on movimento_estoque (producao_id) where producao_id is not null;
create index ix_movimento_nota on movimento_estoque (nota_fiscal_id) where nota_fiscal_id is not null;

create view vw_saldo_conta as
select c.id as conta_corrente_id,
       c.saldo_inicial + coalesce(sum(
           case t.tipo when 'RECEBER' then t.valor_pago - t.taxa_cartao else -t.valor_pago end), 0) as saldo
  from conta_corrente c
  left join titulo t on t.conta_corrente_id = c.id and t.status = 'QUITADO'
 group by c.id;

create index ix_venda_item_cancelado on venda_item (lancado_em) where cancelado;
create index ix_movimento_criado_em on movimento_estoque (criado_em);

-- Quanto vale, quanto já entrou e quanto tempo pede cada venda. Item cancelado não conta.
create view vw_venda_valor as
select v.id as venda_id, v.taxa_leva_traz + coalesce(i.total, 0) as total, coalesce(i.custo, 0) as custo, coalesce(i.minutos, 0)::int as minutos, i.servicos,
       coalesce((select sum(t.valor_bruto) from titulo t where t.venda_id = v.id and t.status <> 'CANCELADO'), 0) as recebido
  from venda v
  left join lateral (
      select sum(round(x.quantidade * x.preco_unitario, 2)) as total, sum(x.quantidade * x.custo_unitario) as custo, sum(ceil(x.quantidade * x.duracao_min)) as minutos,
             string_agg(p.descricao, ', ' order by x.id) as servicos
        from venda_item x join produto p on p.id = x.produto_id where x.venda_id = v.id and not x.cancelado
  ) i on true;
