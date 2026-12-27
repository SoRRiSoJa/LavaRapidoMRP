# Modelo de dados

Os scripts em `Sql/migrations` são a referência. O dicionário completo está no apêndice C da [ERS](ers/ERS-LavaRapidoMRP-1.3.pdf).

```mermaid
erDiagram
    pessoa ||--o| cliente : ""
    pessoa ||--o| fornecedor : ""
    pessoa ||--o| entregador : ""
    cliente ||--o{ cliente_veiculo : ""
    veiculo ||--o{ cliente_veiculo : "de quem é, e quando"
    categoria_veiculo ||--o{ veiculo : "tipo"
    categoria_veiculo ||--o{ produto_categoria_veiculo : ""
    produto ||--o{ produto_categoria_veiculo : "exceção de preço ou tempo"
    veiculo ||--o{ checkin : ""
    checkin |o--|| venda : ""
    cliente ||--o{ venda : ""
    box ||--o{ venda : ""
    venda ||--o{ venda_item : ""
    venda_item ||--o{ venda_item_escolha : "combo"
    venda ||--o{ titulo : "a receber"
    agendamento ||--|{ agendamento_item : ""
    agendamento |o--o| venda : "chegou"
    venda ||--o{ corrida : ""
    agendamento ||--o{ corrida : ""
    entregador ||--o{ corrida : ""
    categoria ||--o{ grupo : ""
    grupo ||--o{ produto : ""
    produto ||--o{ ficha_tecnica : "versões"
    ficha_tecnica ||--|{ ficha_tecnica_item : ""
    produto ||--o{ producao : "pré-preparo"
    produto ||--o{ combo_item : "opções"
    produto ||--o{ movimento_estoque : ""
    fornecedor ||--o{ nota_fiscal : ""
    nota_fiscal ||--|{ nota_fiscal_item : ""
    nota_fiscal ||--o{ titulo : "a pagar"
    fornecedor ||--o{ fornecedor_produto : "ligação aprendida"
```

## Por que é assim

- **`cliente_veiculo` com `desde` e `ate`.** O carro da família tem vários donos, e o carro vendido muda de dono. Encerrar o vínculo, em vez de apagar, mantém a história.
- **`venda.categoria_veiculo_id`.** O tipo fica gravado no atendimento. Mudar o cadastro do veículo depois não altera relatórios antigos.
- **`checkin` separado de `venda`.** Guarda como a placa entrou (câmera, digitada, busca ou cadastro), a certeza da leitura, a quilometragem e as avarias. Venda de balcão não tem entrada.
- **Tipo de veículo é tabela, não lista fixa.** A casa cria “Moto grande” ou “Micro-ônibus” sem mexer no programa.
- **`agendamento_item.preco_unitario`.** É o preço combinado, que vale na chegada.
- **`corrida`** liga-se ao agendamento, à venda ou aos dois: a busca nasce antes de a venda existir.
- **`ficha_tecnica`** é única para serviços e soluções diluídas, versionada e recursiva.
- **Ficha com nome** é um `produto` do tipo `FICHA`, sem saldo e sem preço. Assim ela usa as mesmas versões e a mesma conta das outras fichas. `produto_categoria_veiculo.ficha_id` diz qual vale para um serviço em um tipo de veículo.
- **`movimento_estoque`** é o razão do estoque. Ajuste é um movimento, e o estorno se apoia nele.
- **`meta_indicador`** guarda só a meta. Os valores do painel BSC são calculados na hora, e por isso valem também para meses passados.
- **`parametros_sistema.pix_*`** guarda só a chave, o tipo e o nome de quem recebe. O código Pix é montado na hora, com o saldo do momento, e não é gravado.
- **`titulo`** reúne contas a pagar e a receber.
- **`pessoa`** é comum a cliente, fornecedor e motorista. Celular (WhatsApp) e telefone residencial são colunas dela.

## Scripts

| Pasta | Conteúdo |
|---|---|
| `Sql/migrations` | Estrutura, em ordem. Script aplicado não se edita: o sistema confere o hash |
| `Sql/seeds` | Estados e cidades, bancos e cadastros básicos. Rodam em toda instalação |
| `Sql/seeds/demo` | Dados fictícios. Só com `DEMO=true` e banco novo |

A API aplica tudo na subida e registra em `schema_migration`.
