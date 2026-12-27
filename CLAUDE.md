# LavaRapidoMRP — plano de implementação e guia do repositório

Gestão para lava-rápido e estética automotiva, em C#/.NET 11. Nasceu do CashFood (`SoRRiSoJa/CashFood`), de onde vêm fichas técnicas, pré-preparo, combos, estoque, NF-e, caixa e financeiro.
**Contexto que decide tudo:** a casa é tocada por uma pessoa só, com o celular na mão. O computador serve para estoque, contas e indicadores. Tela do dia a dia se desenha primeiro em 390 pontos.

## Decisões

| Tema | Decisão | Motivo |
|---|---|---|
| Ponto de partida | Adaptar o código do CashFood | Mesma composição de produto e mesmo modelo de instalação |
| MediatR | 12.5.0, fixado | Última versão Apache 2.0; da 13 em diante a licença é comercial. Não atualizar sem decidir isso |
| Banco | PostgreSQL 19, SQL puro em `Sql/`, embarcado e aplicado na subida da API | Scripts legíveis e versionados, sem EF |
| Frontend | Razor Pages consumindo a API por HTTP | O Web nunca acessa o banco |
| HTTP | Refit para toda conexão | Decisão do dono do projeto. Não usar `HttpClient` direto |
| Placa | Modelos ONNX (MIT) no próprio servidor | Sem custo, sem internet e sem enviar foto a terceiros |
| Câmera | `<input type="file" capture>`, sem câmera ao vivo | Na rede local não há HTTPS, e o navegador só libera a câmera ao vivo com ele |
| Implantação | Desktop por padrão, servidor por parâmetro | O celular precisa da rede: o Web escuta em `0.0.0.0`; banco e API, só em `127.0.0.1` |
| Portas | Web 5290, API 5280, banco 5434 | Convive com o CashFood no mesmo computador |

## Escopo (códigos da ERS, `docs/ers`)

- **Cadastros** RF_B1 a B12: fornecedores, clientes, motoristas, contas, formas de pagamento, produtos, grupos, tipos de veículo, veículos, boxes, usuários e estabelecimento
- **Entrada e garagem** RF_F9 a F16, F35 · **Agenda** RF_F17 a F19 · **Caixa** RF_F20, F21 · **Leva e traz** RF_F22 a F24, F27
- **Serviços** RF_F5 a F7, F31, F34 · **Estoque e compras** RF_F8, F25, F26, F30 · **Financeiro** RF_F1 a F4, F28, F29
- **Acesso, celular e LGPD** RF_F32, F33, F44, F45 · **Saídas** RF_S1 a S13, com o painel Hoje em S9 e o BSC em S13
- **Adiado** RF_F40 a F43: nota de serviço, máquina de cartão, conciliação bancária e agendamento pelo cliente
- **Sem SEFAZ**: a NF-e entra só pelo XML enviado pela pessoa

## Regras de negócio centrais

**Venda.** Toda venda tem cliente (`cliente_obrigatorio`); serviço e combo exigem veículo (`veiculo_obrigatorio`). FILA → LAVANDO → PRONTO → ENTREGUE.
Encerra com saldo zero e carro entregue; entregar sem receber é permitido. Pagamento exige caixa aberto, um por vez.

**Pix.** Estático, montado em `Domain/Financeiro/Pix.cs` com o saldo ou a parte cobrada; txid `***`. Não há aviso do banco: mostrar ou enviar o código nunca registra pagamento. A chave é de `parametros_sistema`.

**Veículo.** Cliente e veículo são N:N em `cliente_veiculo`, com período. Placa é única: cadastrar de novo atualiza e liga. Tipo é tabela (`categoria_veiculo`), com fatores de preço, gasto e tempo; `produto_categoria_veiculo` é a exceção por serviço.
Preço = exceção ou (base × fator) arredondado para reais. Mercadoria tem preço único.

**Placa.** A leitura sugere, a pessoa confere. Correção automática de no máximo um caractere. A foto nunca é gravada.

**Ficha e estoque.** Consumo = quantidade × `fator_perda` × fator do tipo de veículo. INSUMO, MERCADORIA e PRE_PREPARO baixam do próprio saldo; SERVICO e COMBO explodem.
Ficha com nome (`TipoProduto.FICHA`, ex.: LAVAGEM-HATCH-PEQUENO) serve a vários serviços: escolhida por tipo de veículo em `produto_categoria_veiculo.ficha_id`, vale exata, sem fator; como item da ficha do serviço, segue o fator.
A baixa é no lançamento (confirmado pelo dono em 27/12/2026). Cancelar na fila estorna o que foi **de fato movimentado**; depois de iniciado, não estorna. Saldo insuficiente recusa tudo.
`preco_custo` é a média ponderada; mudou, `CustoProdutoAlterado` no outbox recalcula quem depende. Mão de obra é informativa e não entra no estoque.

**Agenda.** Hora local na regra, UTC no banco. O trabalho não corre na pausa nem com a loja fechada; o que cabe em um dia termina nele. Encaixe ignora só o conflito. O preço agendado vale na chegada.

**Leva e traz.** Linha reta × 1,3; ida e volta por corrida; ocupação do dia e visitas em 90 dias ajustam; nunca abaixo do mínimo. Concluir a busca faz a entrada; a devolução só sai com o carro pronto. O acerto gera título a pagar.

**NF-e XML.** Guardado em `nfe_importacao` (chave única). Na confirmação, os valores fiscais são **relidos do XML**; da pessoa vêm só vínculo, conversão e recebido.

**Painel.** A comparação recua semanas inteiras e para na mesma hora; sem histórico completo, não compara. Tempos ignoram serviço com menos de 3 minutos.

**Painel BSC.** Hoje é operação; BSC é o mês contra a meta. Indicadores, sentido e causas ficam em `Domain/Indicadores/Bsc.cs`; textos, em `Web/Pages/Bsc`. O que acumula é cobrado pelos dias abertos completos. Só entra indicador que não peça digitação extra. A meta de gasto é `parametros_sistema.insumos_alvo`.

**Dados pessoais (`docs/lgpd.md`).** Campo pessoal novo só com finalidade; entra também em `ExportarAsync` e `AnonimizarAsync`. Endereço de corrida some em 180 dias. Eliminar anonimiza e preserva a venda.

## Arquitetura

```
LavaRapidoMRP.Domain          entidades, enums, cálculos, Result — sem dependências
LavaRapidoMRP.Application     slices por funcionalidade (comando/consulta, validator, handler), DTOs, interfaces
LavaRapidoMRP.Infrastructure  Dapper, UnitOfWork, migrator, leitor de NF-e, leitor de placa, CEP, outbox/inbox, JWT
LavaRapidoMRP.API             controllers, middleware, Swagger, composition root
LavaRapidoMRP.Web             Razor Pages + contrato Refit da API (`Api/`)
LavaRapidoMRP.Tests           xUnit + Bogus; integração com Testcontainers
Sql/migrations, Sql/seeds     instalador/   docs/
```

Convenções:
- Falha de negócio esperada é `Result`, não exceção.
- Comando que grava implementa `ICommand<T>`: o `TransacaoBehavior` só confirma se o Result for sucesso. O que não pode repetir implementa `IIdempotente`.
- Mapeamento Entity ↔ DTO manual. **Sem AutoMapper e sem EF Core.**
- Produtos alterados em estoque são travados em ordem de id (`FOR UPDATE`).
- Migration aplicada não se edita; cria-se outra. O migrator confere o hash. Tabela nova entra no dicionário da ERS (`docs/ers/fonte/README.md`).
- `TelasTests` abre todas as telas. Página nova com parâmetro na rota precisa de um endereço em `exemplos`.
- Teste nunca chama serviço externo: use as versões falsas em `Dados/`.
- Domínio em português; banco em snake_case. Texto de tela usa a palavra do ofício, sem termo técnico.
- Tela nova: conferir em 390 e em 1.280 pontos, sem rolagem lateral. Skill de design usada: `taste-skill` (instalação local, em `.claude/skills`, fora do git).

## Instalador

`instalar.sh`/`instalar.ps1` são baixados de `prd` e rodados por `curl | bash` e `irm | iex`; `instalador/lavarapido` e `instalador/lavarapido.ps1` são o comando do dia a dia. Mudou um, mude o par.
- Bash compatível com o 3.2 (macOS). PowerShell compatível com o 5.1: `instalar.ps1` sem BOM e sem `exit`; os outros `.ps1` com BOM.
- Rodar de novo atualiza e nunca apaga dados. Banco sem o `.env` dele: recusar, não criar outro por cima.
- O endereço da rede (`REDE_URL`) é recalculado a cada início, porque o roteador pode trocá-lo.
- `instalador/testes/ciclo.sh bash|pwsh` testa a vida inteira com Docker real; o GitHub também testa em Windows e macOS, com Docker simulado.

## Etapas

1. Estrutura, branches e plano ✔
2. Banco: migrations, índices e seeds ✔
3. Domain: composição, agenda, placa, leva e traz ✔
4. Application e Infrastructure ✔
5. API ✔
6. Web, primeiro no celular ✔
7. Testes de unidade, integração e telas ✔
8. Instalador e verificação automática ✔
9. ERS e documentação ✔
10. Publicação no GitHub

## Git

`main` só tem a estrutura. Todo desenvolvimento em `test`. `prd` recebe apenas merge/PR de `test`, nunca commit direto.

## Comandos

```bash
docker compose up -d --build     # web 5290, api 5280 (Swagger em /swagger), db 5434
dotnet build
dotnet test                      # a integração precisa do Docker
instalador/testes/ciclo.sh bash  # vida inteira do instalador
docs/ers/fonte/gerar.sh          # PDF da ERS
```
