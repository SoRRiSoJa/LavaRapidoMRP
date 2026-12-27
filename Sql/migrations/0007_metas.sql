-- Metas do painel BSC, uma por indicador. A do gasto com produtos continua em parametros_sistema.insumos_alvo.
create table meta_indicador (
    indicador     varchar(20) primary key check (indicador in ('FATURAMENTO', 'CONTAS_COBERTAS', 'TICKET', 'RETORNO', 'CLIENTES_NOVOS', 'NO_PRAZO', 'TEMPO_BOX', 'ESPERA', 'CUSTO_CONHECIDO', 'AGENDADOS', 'EXTRAS')),
    valor         numeric(14, 2) not null check (valor > 0),
    usuario_id    bigint not null references usuario (id),
    atualizado_em timestamptz not null default now()
);
create index ix_meta_indicador_usuario on meta_indicador (usuario_id);
