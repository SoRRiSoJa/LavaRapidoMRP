# Arquitetura

```
celular e computador ──► Web (Razor Pages) ──HTTP──► API ──► Application ──► Domain
                                                      │           ▲
                                                      └► Infrastructure ──► PostgreSQL
```

O Web referencia o projeto Application só para usar os mesmos DTOs. Ele não registra handlers nem tem acesso ao banco.

## Caminho de um comando

1. O controller traduz a requisição em um comando do MediatR.
2. `ValidacaoBehavior` roda os validators do FluentValidation.
3. `TransacaoBehavior` abre a transação. Se o comando implementa `IIdempotente`, grava a chave na mesma transação; chave repetida devolve 409.
4. O handler carrega as entidades com `FOR UPDATE`, aplica as regras do domínio e grava pelos repositórios.
5. `Result` com sucesso confirma a transação. Falha desfaz tudo e vira `ProblemDetails`, com um código estável.

Consultas pulam os passos 3 e 4 e leem DTOs direto com Dapper.

## Padrões e onde estão

| Padrão | Onde |
|---|---|
| CQRS, vertical slices | `LavaRapidoMRP.Application/<área>`: comando, validator, handler e DTO juntos |
| Repository e Unit of Work | Interfaces na Application, implementação com Dapper na Infrastructure |
| Result | `LavaRapidoMRP.Domain/Comum`. Exceção é só para o inesperado |
| Options | JWT, CEP, seed e privacidade, validadas na subida |
| Outbox | `outbox_mensagem` é gravada junto com a mudança e processada em segundo plano, com nova tentativa |
| Inbox | `inbox_mensagem` evita consumir um evento duas vezes; `nfe_importacao` faz o mesmo com notas |
| Idempotência | `chave_idempotencia`, enviada pelo Web em entradas, pagamentos, agendamentos e acertos |
| Retry | Leituras do Web repetem em falha transitória. Gravações não: poderiam duplicar |

## Leitura da placa

1. `site.js` reduz a foto no aparelho e a envia. Na rede local não há HTTPS, e sem ele o navegador não abre a câmera ao vivo; por isso a tela usa o seletor de arquivo com `capture`, que abre a câmera do sistema.
2. `Infrastructure/Placas/LeitorPlaca.cs` localiza a placa com um modelo YOLO e lê os caracteres com um segundo modelo. Os dois rodam no ONNX Runtime, sem GPU e sem internet.
3. `Domain` confere o formato antigo ou Mercosul. Corrige no máximo um caractere, e só quando a posição pede letra e veio um número parecido, ou o contrário.
4. A resposta traz a placa e a certeza. Nada é gravado até a pessoa confirmar, e a foto é descartada.

## Consistência

- Produtos são travados sempre em ordem de id. Dois pedidos disputando a última unidade: um vende, o outro recebe “saldo insuficiente”.
- `movimento_estoque` guarda cada entrada e saída com o saldo resultante. O cancelamento devolve o que aqueles movimentos tiraram, mesmo que a ficha tenha mudado.
- Agendamentos concorrentes são serializados: quatro pedidos simultâneos no mesmo horário ocupam uma vaga só.
- Quando o custo de um insumo muda, `CustoProdutoAlterado` recalcula as fichas e os combos que dependem dele.

## Agenda

A regra trabalha em hora local, e o banco guarda UTC. O cálculo percorre o expediente dia a dia: pula a pausa, os dias fechados e os bloqueios. Um horário é oferecido se, em todo o intervalo, há menos trabalhos do que a casa atende ao mesmo tempo.

## Conexões HTTP

Toda chamada HTTP é uma interface Refit.

| Contrato | Fala com | Onde |
|---|---|---|
| `ILavaRapidoMRPApi` | a API do sistema | `LavaRapidoMRP.Web/Api` |
| `ICepApi` | AwesomeAPI (CEP e coordenada) | `LavaRapidoMRP.Infrastructure/Enderecos` |

`ClienteWebTests` confere se cada método do contrato existe na API. Uma integração nova segue o mesmo caminho: interface Refit na Infrastructure, atrás de uma interface da Application, com tempo limite.

## Segurança

- Senhas com PBKDF2 e sal por usuário. JWT assinado com HMAC-SHA256, válido por 10 horas.
- A cada requisição a API confere se o usuário segue ativo e com o mesmo nível.
- No Web, o token fica em cookie `HttpOnly` cifrado; os formulários têm antiforgery, e a página usa Content-Security-Policy.
- Tentativas de entrada são limitadas por minuto.
- Banco e API só escutam em `127.0.0.1`. Só as telas atendem a rede.
- A NF-e é lida sem DTD nem entidades externas.

## Testes

- **Unidade:** composição, agenda, placa, leva e traz e painel, com Bogus.
- **Integração:** API e Web de verdade sobre um PostgreSQL criado pelo Testcontainers. O CEP é sempre simulado.
- **Telas:** todas abrem com a base de demonstração, com o banco vazio e no nível atendente.
- **Instalador:** `instalador/testes/ciclo.sh`, com Docker real.
