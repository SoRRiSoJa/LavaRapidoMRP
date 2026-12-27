-- Chave de exemplo do manual do Banco Central: não pertence a ninguém e nenhum banco conclui o pagamento.
update parametros_sistema set pix_tipo = 'ALEATORIA', pix_chave = '123e4567-e12b-12d1-a456-426655440000' where pix_chave is null;
