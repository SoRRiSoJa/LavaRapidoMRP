-- Ficha técnica com nome próprio (tipo FICHA): escrita uma vez e usada por vários serviços.
-- Um serviço a usa como item da ficha dele ou, por tipo de veículo, em produto_categoria_veiculo.ficha_id.

alter table produto drop constraint produto_tipo_check;
alter table produto add constraint produto_tipo_check check (tipo in ('INSUMO', 'MERCADORIA', 'PRE_PREPARO', 'SERVICO', 'COMBO', 'FICHA'));
alter table produto add constraint produto_ficha_check check (tipo <> 'FICHA' or (estoque_atual = 0 and preco_venda = 0 and unidade_medida = 'UN'));
create unique index ux_produto_ficha_nome on produto (normalizar(descricao)) where tipo = 'FICHA' and ativo;

alter table produto_categoria_veiculo add column ficha_id bigint references produto (id);
alter table produto_categoria_veiculo drop constraint produto_categoria_veiculo_check;
alter table produto_categoria_veiculo add constraint produto_categoria_veiculo_check check (preco_venda is not null or duracao_min is not null or ficha_id is not null);
create index ix_produto_categoria_veiculo_ficha on produto_categoria_veiculo (ficha_id) where ficha_id is not null;
