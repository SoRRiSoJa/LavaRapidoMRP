-- Chave Pix da casa. Com ela, o recibo ganha QR Code e copia e cola.
alter table parametros_sistema
    add column pix_tipo  varchar(10) check (pix_tipo in ('CPF', 'CNPJ', 'CELULAR', 'EMAIL', 'ALEATORIA')),
    add column pix_chave varchar(77),   -- sempre no formato do Banco Central: celular com +55, documento sem pontuação
    add column pix_nome  varchar(25),   -- quem recebe; vazio usa o nome fantasia
    add constraint ck_parametros_pix check ((pix_tipo is null) = (pix_chave is null));
