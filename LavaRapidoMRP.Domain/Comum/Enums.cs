namespace LavaRapidoMRP.Domain.Comum;

// Os nomes são gravados no banco em maiúsculas (ver CHECKs em Sql/migrations).
#pragma warning disable CA1707
public enum NivelAcesso { ADMINISTRADOR, ATENDENTE }
public enum TipoProduto { INSUMO, MERCADORIA, PRE_PREPARO, SERVICO, COMBO, FICHA }
public enum SituacaoTributaria { NAO_INCIDENTE, SERVICO, SUBSTITUICAO_TRIBUTARIA, ISENTO, TRIBUTADO }
public enum TipoMeioPagamento { DINHEIRO, PIX, CARTAO_DEBITO, CARTAO_CREDITO, CHEQUE }
public enum TipoChavePix { CPF, CNPJ, CELULAR, EMAIL, ALEATORIA }
public enum TipoTitulo { PAGAR, RECEBER }
public enum StatusTitulo { ABERTO, QUITADO, CANCELADO }
public enum TipoVeiculo { CARRO, MOTO, CAMINHONETE, VAN, CAMINHAO, OUTRO }
public enum OrigemCheckIn { CAMERA, DIGITADA, BUSCA, CADASTRO }
public enum StatusVenda { ABERTA, FECHADA, CANCELADA }
public enum EtapaServico { FILA, LAVANDO, PRONTO, ENTREGUE }
public enum StatusAgendamento { AGENDADO, CONFIRMADO, CHEGOU, CANCELADO, NAO_COMPARECEU }
public enum ModoLevaTraz { BUSCAR, ENTREGAR, BUSCAR_E_ENTREGAR }
public enum TipoCorrida { BUSCA, DEVOLUCAO }
public enum StatusCorrida { PENDENTE, EM_ROTA, CONCLUIDA, FALHOU, CANCELADA }
public enum TipoMovimentoCaixa { SANGRIA, SUPRIMENTO }
public enum TipoMovimentoEstoque { ENTRADA, SAIDA }
public enum OrigemMovimento { COMPRA, PRODUCAO, VENDA, ESTORNO, AJUSTE }
#pragma warning restore CA1707
