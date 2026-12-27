# Rastreabilidade

Liga cada requisito da [ERS 1.3](ers/ERS-LavaRapidoMRP-1.3.pdf) ao caso de uso, à tela e à rota da API (todas começam em `/api/v1`). Gerado de `docs/ers/fonte/regras.py`.

| Requisito | Situação | Casos de uso | Tela | Rota |
|---|---|---|---|---|
| **RF_B1** Manter fornecedores | Adaptado | UC34 | Estoque > Fornecedores | `/fornecedores` |
| **RF_B2** Manter clientes, com endereço preenchido pelo CEP | Adaptado | UC06, UC21 | Clientes | `/clientes`, `/ceps/{cep}` |
| **RF_B3** Manter motoristas do leva e traz | Adaptado | UC34 | Ajustes > Motoristas | `/entregadores` |
| **RF_B4** Manter contas correntes | Adaptado | UC34 | Ajustes > Contas correntes | `/contas-correntes` |
| **RF_B5** Manter formas de pagamento | Adaptado | UC34 | Ajustes > Formas de pagamento | `/meios-pagamento` |
| **RF_B6** Manter serviços e produtos, com duração e preço por tipo de veículo | Adaptado | UC24 | Serviços > Preços e tempos; Estoque > Produtos | `/produtos` |
| **RF_B7** Manter grupos e categorias | Adaptado | UC34 | Ajustes > Grupos e categorias | `/grupos`, `/categorias` |
| **RF_B8** Manter tipos de veículo: moto, carro, SUV, caminhonete, van, caminhão e outros | Novo | UC23 | Ajustes > Tipos de veículo | `/categorias-veiculo` |
| **RF_B9** Manter veículos e ligá-los a um ou mais clientes | Novo | UC22 | Clientes > Veículos | `/veiculos` |
| **RF_B10** Manter boxes | Novo | UC34 | Ajustes > Boxes | `/boxes` |
| **RF_B11** Manter usuários e níveis de acesso | Adaptado | UC35 | Ajustes > Usuários | `/usuarios` |
| **RF_B12** Manter dados do estabelecimento, chave Pix, meta de gasto e valor da hora | Adaptado | UC34 | Ajustes > Estabelecimento | `/parametros` |
| **RF_F1** Lançar contas a pagar | Adaptado | UC31 | Financeiro > A pagar | `/titulos` |
| **RF_F2** Lançar contas a receber | Adaptado | UC31 | Financeiro > A receber | `/titulos` |
| **RF_F3** Quitar contas a receber | Adaptado | UC31 | Financeiro > A receber | `/titulos/{id}/quitar` |
| **RF_F4** Quitar contas a pagar | Adaptado | UC31 | Financeiro > A pagar | `/titulos/{id}/quitar` |
| **RF_F5** Registrar pré-preparo: diluição e mistura de produtos | Adaptado | UC26 | Serviços > Pré-preparo | `/producoes` |
| **RF_F6** Definir a ficha técnica de serviços e soluções | Adaptado | UC25 | Serviços > Fichas técnicas | `/fichas-tecnicas` |
| **RF_F7** Definir combos com etapas e opções | Adaptado | UC27 | Serviços > Combos | `/combos` |
| **RF_F8** Receber nota digitada | Adaptado | UC29 | Estoque > Notas de entrada > Digitar nota | `/notas` |
| **RF_F9** Dar entrada no veículo pela placa, lida da foto ou digitada | Novo | UC05 | Entrada | `/check-ins` |
| **RF_F10** Acompanhar o carro na fila, no box, pronto e entregue | Novo | UC08, UC11 | Garagem | `/garagem`, `/vendas/{id}/iniciar` |
| **RF_F11** Alterar serviços e produtos de um atendimento | Adaptado | UC09 | Garagem > atendimento | `/vendas/{id}/itens` |
| **RF_F12** Receber pagamento, total ou em partes, com troco e parcelas | Adaptado | UC10 | Garagem > atendimento > Receber | `/vendas/{id}/pagamentos` |
| **RF_F13** Exigir cliente em toda venda | Novo | UC05, UC06, UC07 | Entrada; Venda sem carro | `/check-ins`, `/vendas` |
| **RF_F14** Cancelar atendimento | Adaptado | UC12 | Garagem > atendimento | `/vendas/{id}/cancelar` |
| **RF_F15** Vender produtos sem carro na loja | Novo | UC07 | Garagem > Venda sem carro | `/vendas` |
| **RF_F16** Mostrar recibo e avisar o cliente pelo WhatsApp | Novo | UC08, UC11 | Garagem > atendimento | `/vendas/{id}` |
| **RF_F17** Agendar serviço pelo tempo que ele leva | Novo | UC13 | Agenda > Agendar | `/agenda/horarios`, `/agenda/agendamentos` |
| **RF_F18** Definir expediente, carros ao mesmo tempo e dias fechados | Novo | UC16 | Ajustes > Horários | `/agenda/configuracao` |
| **RF_F19** Confirmar, remarcar, cancelar e registrar falta | Novo | UC14, UC15 | Agenda > agendamento | `/agenda/agendamentos/{id}` |
| **RF_F20** Abrir, suprir e sangrar caixa | Adaptado | UC02, UC03 | Caixa | `/caixa` |
| **RF_F21** Fechar e conferir caixa | Adaptado | UC04 | Caixa | `/caixa/fechar` |
| **RF_F22** Combinar leva e traz com o cliente | Novo | UC17 | Agenda > Agendar; atendimento | `/leva-e-traz/orcamento` |
| **RF_F23** Calcular o preço do leva e traz | Novo | UC17, UC20 | Ajustes > Preço do leva e traz | `/leva-e-traz/regras` |
| **RF_F24** Registrar saída, conclusão e falha das corridas | Novo | UC18 | Leva e traz | `/leva-e-traz/corridas` |
| **RF_F25** Atualizar estoque | Adaptado | UC05, UC09, UC26, UC28 | automático | – |
| **RF_F26** Ajustar estoque | Adaptado | UC30 | Estoque > Saldos | `/estoque/ajustes` |
| **RF_F27** Acertar as corridas com o motorista | Novo | UC19 | Leva e traz > Acerto | `/leva-e-traz/entregadores/{id}/acerto` |
| **RF_F28** Gerar contas a pagar | Adaptado | UC19, UC28, UC29 | automático | – |
| **RF_F29** Gerar contas a receber | Adaptado | UC10 | automático | – |
| **RF_F30** Receber nota pelo XML da NF-e | Adaptado | UC28 | Estoque > Notas de entrada | `/notas/importacoes` |
| **RF_F31** Recalcular custos quando um insumo muda de preço | Adaptado | UC26, UC28 | automático | – |
| **RF_F32** Autenticar usuários | Adaptado | UC01 | Entrar | `/auth/login` |
| **RF_F33** Conectar o celular por código QR | Novo | UC37 | Usar no celular | – |
| **RF_F34** Criar fichas com nome, usá-las em vários serviços e ver custo e preço por tipo de veículo | Novo | UC25 | Serviços > Fichas técnicas | `/fichas-tecnicas` |
| **RF_F44** Publicar aviso de privacidade | Adaptado | UC36 | Privacidade | `/privacidade/aviso` |
| **RF_F45** Atender pedidos sobre dados pessoais | Adaptado | UC36 | Ajustes > Privacidade; cadastro do cliente | `/privacidade` |
| **RF_F35** Cobrar por Pix, com QR Code e copia e cola no recibo e no WhatsApp | Novo | UC39 | Garagem > atendimento > Receber; Recibo | `/vendas/{id}/pix` |
| **RF_F40** Emitir nota de serviço ou cupom fiscal | Adiado | – | – | – |
| **RF_F41** Receber por máquina de cartão integrada | Adiado | – | – | – |
| **RF_F42** Conciliar com o extrato do banco | Adiado | – | – | – |
| **RF_F43** Agendamento feito pelo próprio cliente | Adiado | – | – | – |
| **RF_S1** Ranking de serviços e produtos | Adaptado | UC33 | Relatórios > Serviços e produtos | `/relatorios/ranking` |
| **RF_S2** Fluxo de caixa | Adaptado | UC33 | Relatórios > Fluxo de caixa | `/relatorios/fluxo-caixa` |
| **RF_S3** Clientes por bairro | Adaptado | UC33 | Relatórios > Clientes por bairro | `/relatorios/mapa-clientes` |
| **RF_S4** Faturamento | Adaptado | UC33 | Relatórios > Faturamento | `/relatorios/faturamento` |
| **RF_S5** Contas a pagar | Adaptado | UC31 | Financeiro > A pagar | `/titulos` |
| **RF_S6** Contas a receber | Adaptado | UC31 | Financeiro > A receber | `/titulos` |
| **RF_S7** Fichas técnicas com custo, mão de obra e sobra | Adaptado | UC25 | Serviços > Fichas técnicas | `/fichas-tecnicas` |
| **RF_S8** Histórico de pré-preparos | Adaptado | UC26 | Serviços > Pré-preparo | `/producoes` |
| **RF_S9** Painel de indicadores | Novo | UC32 | Hoje | `/relatorios/painel` |
| **RF_S10** Movimento por tipo de veículo | Novo | UC33 | Relatórios > Tipos de veículo | `/relatorios/veiculos` |
| **RF_S11** Indicadores do leva e traz e dos motoristas | Novo | UC33 | Relatórios > Leva e traz | `/relatorios/leva-e-traz` |
| **RF_S12** Histórico de entradas e de visitas por placa | Novo | UC08, UC22 | Garagem > Histórico; veículo | `/check-ins`, `/veiculos/{id}` |
| **RF_S13** Painel BSC, com metas do mês nas quatro perspectivas | Novo | UC38 | Painel BSC | `/relatorios/bsc` |

## Regras e testes

| Tema | Testes |
|---|---|
| Composição, custo, fator do veículo, estorno (RN07, RN11 a RN16) | `Unidade/ComposicaoTests`, `Integracao/ApiTests` |
| Placa, agenda e leva e traz (RN03, RN04, RN17 a RN23) | `Unidade/LavaRapidoTests`, `Integracao/AgendaTests` |
| Venda, garagem, caixa e notas (RN01, RN02, RN06, RN09, RN10, RN24 a RN27) | `Integracao/ApiTests` |
| Painel (RN28 a RN32) | `Unidade/PainelTests`, `Integracao/TelasTests` |
| Dados pessoais (RN33, RN34) | `Integracao/PrivacidadeTests` |
| Telas e contrato do Web | `Integracao/TelasTests`, `Integracao/ClienteWebTests` |

## Casos de uso

- UC01 Entrar no sistema
- UC02 Abrir caixa
- UC03 Suprir ou sangrar caixa
- UC04 Fechar e conferir caixa
- UC05 Dar entrada no veículo
- UC06 Identificar cliente na venda
- UC07 Vender sem carro
- UC08 Acompanhar a garagem
- UC09 Alterar itens do atendimento
- UC10 Receber pagamento
- UC11 Entregar o carro
- UC12 Cancelar atendimento
- UC13 Agendar serviço
- UC14 Confirmar, remarcar ou cancelar agendamento
- UC15 Receber carro agendado
- UC16 Configurar agenda
- UC17 Combinar leva e traz
- UC18 Fazer corrida
- UC19 Acertar com motorista
- UC20 Configurar preço do leva e traz
- UC21 Manter clientes
- UC22 Manter veículos e vínculos
- UC23 Manter tipos de veículo
- UC24 Manter serviços e produtos
- UC25 Definir ficha técnica
- UC26 Registrar pré-preparo
- UC27 Definir combo
- UC28 Receber nota pelo XML
- UC29 Digitar nota
- UC30 Ajustar estoque
- UC31 Lançar e quitar contas
- UC32 Consultar o painel
- UC33 Consultar relatórios
- UC34 Manter cadastros de apoio
- UC35 Manter usuários
- UC36 Atender pedido do titular
- UC37 Usar no celular
- UC38 Definir e acompanhar metas
- UC39 Cobrar por Pix
