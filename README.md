# LavaRapidoMRP

Sistema de gestão para lava-rápido e estética automotiva. Feito para quem toca a casa sozinho: o dia inteiro pelo **celular**, e o computador para estoque, contas e indicadores. Roda no seu próprio computador, sem mensalidade.

<p align="center">
  <img src="docs/imagens/m-entrada.png" width="24%" alt="Entrada pela placa">
  <img src="docs/imagens/m-conhecida.png" width="24%" alt="Carro reconhecido, com o dono e os serviços">
  <img src="docs/imagens/m-garagem.png" width="24%" alt="Garagem com os carros na fila, no box e prontos">
  <img src="docs/imagens/m-hoje.png" width="24%" alt="Indicadores do dia">
</p>

[Instalar](#instalar) · [Usar no celular](#usar-no-celular) · [Primeira lavagem](#primeira-lavagem) · [Guia de uso](docs/guia-de-uso.md) · [Problemas comuns](#problemas-comuns)

## O que ele faz

- **Entrada pela placa.** Fotografe ou digite. O sistema reconhece o carro, o dono e as visitas anteriores.
- **Clientes e veículos.** Um cliente com vários carros, um carro com vários clientes. Carro, moto, SUV, caminhonete, van, caminhão ou o tipo que você criar.
- **Preço e tempo por tipo de veículo**, calculados a partir de um preço base.
- **Pix no recibo.** QR Code e copia e cola com o valor, na tela, no papel ou no WhatsApp do cliente.
- **Garagem.** Quem está na fila, no box e pronto, com a hora prometida e o aviso pelo WhatsApp já escrito.
- **Agenda.** Mostra só os horários em que o serviço cabe.
- **Leva e traz.** Preço por distância, tempo, movimento do dia e frequência do cliente, a partir do seu mínimo.
- **Fichas técnicas, diluições e combos.** Quanto cada lavagem gasta, quanto custa e quanto sobra.
- **Estoque e notas.** A lavagem baixa os produtos; o XML da nota dá a entrada.
- **Caixa e contas** a pagar e a receber.
- **Painel BSC.** Metas do mês em finanças, clientes, processos e aprendizado, e por onde começar quando algo sai do caminho.
- **Hoje.** Faturamento, tempo no box, gasto com produtos, agenda, corridas e o que precisa de atenção.

<details>
<summary><b>Ver mais telas</b></summary>

| | |
|---|---|
| ![Painel](docs/imagens/painel.png) Hoje, no computador | ![Preços](docs/imagens/precos.png) Preços e tempos por tipo |
| ![Ficha técnica](docs/imagens/ficha.png) Ficha técnica | ![NF-e](docs/imagens/nfe.png) Conferência da nota |
| ![Veículo](docs/imagens/veiculo.png) Veículo e quem o traz | ![Leva e traz](docs/imagens/rel-levatraz.png) Indicadores do leva e traz |

<p align="center">
  <img src="docs/imagens/m-atendimento.png" width="24%" alt="Atendimento">
  <img src="docs/imagens/m-pagar.png" width="24%" alt="Recebimento">
  <img src="docs/imagens/m-horarios.png" width="24%" alt="Horários livres">
  <img src="docs/imagens/m-corridas.png" width="24%" alt="Corridas do leva e traz">
</p>
</details>

As imagens usam a base de demonstração. Nomes, placas e valores são fictícios.

## Instalar

Cole uma linha. Ela instala o que falta, baixa a versão mais nova e termina mostrando como abrir e com qual senha entrar.

**Linux ou macOS** (no Terminal):

```bash
curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/LavaRapidoMRP/prd/instalar.sh | bash
```

**Windows** (no PowerShell):

```powershell
irm https://raw.githubusercontent.com/SoRRiSoJa/LavaRapidoMRP/prd/instalar.ps1 | iex
```

Quer ver com dados de exemplo antes? No Linux e no macOS, termine a linha com `| bash -s -- --demo`. A demonstração só entra em instalação nova, e [sair dela](docs/instalacao.md#sair-da-demonstração) apaga os dados.

A primeira instalação baixa alguns gigabytes. O Docker, que o programa usa por baixo, é instalado se faltar, depois de perguntar.

> **O que já foi testado:** Linux, do começo ao fim. Em Windows e macOS, o instalador foi verificado de forma automática com o Docker simulado, e não em um computador real.

### Todo dia

Abra pelo ícone **LavaRapidoMRP**, ou digite `lavarapido` no terminal. O sistema liga e o navegador abre.
No fim do dia, desligue o computador normalmente. **Os dados ficam guardados**, e há uma cópia automática por dia.

| Comando | O que faz |
|---|---|
| `lavarapido` | Liga e abre no navegador |
| `lavarapido celular` | Mostra o endereço para o celular |
| `lavarapido backup` | Guarda uma cópia agora |
| `lavarapido atualizar` | Instala a versão mais nova, com cópia antes |
| `lavarapido ajuda` | Lista os outros |

Servidor próprio, nuvem, portas e instalação manual: [instalação detalhada](docs/instalacao.md).

## Usar no celular

1. Ligue o celular no **mesmo Wi-Fi** do computador.
2. No computador, abra **Usar no celular** no menu.
3. Aponte a câmera do celular para o código e entre com seu usuário.
4. No menu do navegador, escolha **Adicionar à tela inicial**.

O computador precisa ficar ligado enquanto você usa o celular.

## Primeira lavagem

1. **Caixa:** abra o turno com o troco da gaveta.
2. **Ajustes > Horários** e **Boxes:** confira o expediente e as vagas.
3. **Serviços > Preços e tempos:** crie um serviço, com preço e duração para um carro sedã. O sistema calcula os outros tipos.
4. **Entrada:** fotografe a placa, informe nome e celular do cliente e escolha o serviço.
5. **Garagem:** toque em **Iniciar**, depois em **Carro pronto**. Avise pelo WhatsApp.
6. **Receber:** escolha a forma de pagamento e marque que o cliente está levando o carro.

Fichas técnicas e estoque podem esperar. Sem eles, o serviço é vendido e só não aparece quanto custou. O [guia de uso](docs/guia-de-uso.md) continua daqui.

## Problemas comuns

| O que acontece | O que fazer |
|---|---|
| O celular não abre o endereço | Confira se está no mesmo Wi-Fi, não na rede de visitantes. Rode `lavarapido celular`: o endereço pode ter mudado. Se persistir, libere a porta 5290 no firewall |
| A placa não é lida | Chegue mais perto, de frente e sem reflexo. Se não der, digite |
| “Abra o caixa” ao receber | O turno não foi aberto. Toque em **Caixa** |
| Serviço recusado por falta de produto | O estoque da ficha acabou. Registre a nota, o pré-preparo ou um ajuste |
| O CEP não preenche o endereço | Sem internet ou CEP novo. Digite o endereço |
| Esqueci a senha do `admin` | Outro administrador troca em **Ajustes > Usuários**. Por isso, crie dois |
| Outro problema | `lavarapido registros` mostra as mensagens do sistema |

## Documentação

| Documento | Para quem |
|---|---|
| [Guia de uso](docs/guia-de-uso.md) | Quem usa |
| [Instalação detalhada](docs/instalacao.md) | Quem instala |
| [LGPD](docs/lgpd.md) | Quem responde pela casa |
| [ERS 1.3, em PDF](docs/ers/ERS-LavaRapidoMRP-1.3.pdf) | Requisitos, regras, telas e dicionário de dados |
| [Arquitetura](docs/arquitetura.md), [modelo de dados](docs/modelo-de-dados.md), [rastreabilidade](docs/rastreabilidade.md) | Quem desenvolve |
| [CLAUDE.md](CLAUDE.md) | Plano, decisões e convenções |

## Desenvolvimento

.NET 11, PostgreSQL 19, Dapper, MediatR, FluentValidation, Refit, Serilog, xUnit e Bogus.

```bash
git clone -b test https://github.com/SoRRiSoJa/LavaRapidoMRP.git && cd LavaRapidoMRP
cp .env.example .env             # troque as senhas
docker compose up -d --build     # telas em localhost:5290, Swagger em localhost:5280/swagger
dotnet test                      # precisa do Docker
```

`main` tem só a estrutura, `test` recebe o desenvolvimento e `prd` é a versão publicada, atualizada por pull request.

## Créditos

A leitura de placas usa modelos de [fast-plate-ocr](https://github.com/ankandrew/fast-plate-ocr) e [open-image-models](https://github.com/ankandrew/open-image-models), licença MIT. Ícones [Lucide](https://lucide.dev) e fonte Public Sans.
Este repositório ainda não tem uma licença definida.
