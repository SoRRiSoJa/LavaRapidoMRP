# Instalação detalhada

Para instalar pela primeira vez, siga o [README](../README.md#instalar). Aqui estão os detalhes.

## O que acontece com os dados ao desligar o computador

O banco fica em um volume do Docker (`lavarapido_dados`), gravado no disco. Desligar, reiniciar ou atualizar não mexe nele. Se faltar energia, o PostgreSQL recupera sozinho tudo o que já estava confirmado.

O que **apaga** os dados: `docker compose down -v`, `docker volume rm`, a limpeza de volumes, **Clean / Purge data** ou a desinstalação do Docker Desktop, e um disco com defeito. Por isso existe a cópia diária: guarde-a também fora do computador.

## O que o instalador faz

1. Confere os parâmetros e instala o Docker, se faltar (pergunta antes).
2. Baixa a versão do GitHub e monta as imagens.
3. Cria senhas aleatórias, escolhe portas livres e liga o sistema.
4. No modo desktop, cria o ícone. Nos dois modos, cria o comando `lavarapido`.

| | Linux e macOS | Windows |
|---|---|---|
| Pasta | `~/.local/share/lavarapido` (como root, `/opt/lavarapido`) | `%LOCALAPPDATA%\LavaRapidoMRP` |
| Senhas e opções | `.env`, nessa pasta | igual |
| Cópias do banco | `backups`, nessa pasta | igual |

| Opção | No Windows | Para quê |
|---|---|---|
| `--modo desktop` ou `servidor` | `-Modo` | `desktop` é o padrão |
| `--demo` | `-Demo` | Lava-rápido de exemplo, só em instalação nova |
| `--so-local` | `-SoLocal` | Não aceita outros aparelhos da rede. O celular deixa de funcionar |
| `--senha` | `-Senha` | Senha do `admin`, só em instalação nova |
| `--porta` | `-Porta` | Porta das telas. Padrão: 5290 |
| `--dominio` | `-Dominio` | Servidor: endereço com HTTPS |
| `--backups` | `-Backups` | Pasta das cópias do banco |
| `--pasta` | `-Pasta` | Pasta da instalação |
| `--versao` | `-Versao` | Branch ou tag do GitHub. Padrão: `prd` |
| `--sim` | `-Sim` | Não pergunta nada |

No Linux e no macOS, as opções vão no fim da linha:

```bash
curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/LavaRapidoMRP/prd/instalar.sh | bash -s -- --demo --porta 8000
```

No Windows, use esta forma:

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/SoRRiSoJa/LavaRapidoMRP/prd/instalar.ps1))) -Demo -Porta 8000
```

Rodar o instalador de novo atualiza o programa e nunca apaga dados.

## O celular na rede da loja

A instalação padrão atende os aparelhos da mesma rede. `lavarapido celular` mostra o endereço e o código. O endereço é descoberto a cada início, porque o roteador pode trocá-lo; para fixá-lo, reserve um IP para o computador no roteador.

- **Não abre no celular:** libere a porta no firewall. No Fedora: `sudo firewall-cmd --add-port=5290/tcp --permanent && sudo firewall-cmd --reload`. No Windows, permita o Docker em redes privadas.
- **Segurança:** nessa rede não há HTTPS. Use um Wi-Fi da equipe, separado do oferecido aos clientes.
- **Usar fora da loja:** instale em um servidor com domínio, como abaixo. Não abra a porta 5290 para a internet.

## Em um servidor

Para uma máquina com Linux, na empresa ou na nuvem. O sistema liga sozinho com o servidor e não abre navegador.

**Na nuvem, use sempre um domínio.** Sem ele não há HTTPS, e senhas passam em texto claro. Aponte o domínio para o servidor, libere as portas 80 e 443 e rode:

```bash
curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/LavaRapidoMRP/prd/instalar.sh | sudo bash -s -- \
  --modo servidor --dominio gestao.meulavarapido.com.br --sim
```

O certificado é obtido e renovado sozinho, e a porta 5290 deixa de atender a rede. Este caminho ainda não foi testado com um domínio real.

**Na rede da empresa**, `--modo servidor` sozinho atende em `http://IP-DO-SERVIDOR:5290`.

No servidor não há ícone, então agende a cópia diária com `sudo crontab -e`:

```
0 4 * * * /usr/local/bin/lavarapido backup
```

## Sair da demonstração

⚠️ Isto **apaga todos os dados** do banco atual, para começar vazio. Na pasta da instalação, troque para `DEMO=false` no `.env` e rode:

```bash
docker compose --project-directory app --env-file .env down
docker volume rm lavarapido_dados
lavarapido
```

A senha do `admin` volta a ser a do `.env`.

## Backup, restauração e troca de computador

```bash
lavarapido backup                 # guarda uma cópia agora e mostra onde
lavarapido restaurar ARQUIVO      # troca o banco atual pelo da cópia
```

A restauração confere o arquivo, guarda uma cópia do banco atual e só então faz a troca. Se falhar, o banco atual continua como estava. As cópias têm dados pessoais: guarde-as em lugar protegido. Uma cópia antiga traz de volta o que foi [eliminado pela LGPD](lgpd.md).

Para trocar de computador: copie o arquivo do backup, instale no novo e restaure.

## Atualização e remoção

`lavarapido atualizar` guarda uma cópia do banco, baixa a versão nova e a monta antes de trocar. Se a montagem falhar, a anterior continua funcionando.

`lavarapido desinstalar` remove o programa e mantém os dados e o `.env`. Reinstalar continua de onde parou.

## Instalação manual com Docker

Requisitos: Git e Docker com o plugin Compose 2.24 ou mais novo.

```bash
git clone -b prd https://github.com/SoRRiSoJa/LavaRapidoMRP.git && cd LavaRapidoMRP
cp .env.example .env
openssl rand -hex 32         # rode uma vez para cada segredo e cole no .env
docker compose up -d --build
docker compose ps            # db e api devem aparecer como healthy
```

Abra http://localhost:5290 e entre como `admin`. A API aplica as migrations e os seeds antes de aceitar conexões.

| Variável | Para quê |
|---|---|
| `DB_SENHA` | Senha do PostgreSQL. Só vale na criação do volume |
| `JWT_CHAVE` | Assina os acessos. Mínimo de 32 caracteres; trocar encerra todas as sessões |
| `ADMIN_SENHA` | Senha inicial do `admin`. Só é usada na primeira subida |
| `DEMO` | `true` carrega cinco semanas de dados fictícios, só com o banco novo |
| `SWAGGER` | `false` desliga a documentação interativa da API |
| `WEB_PORTA`, `API_PORTA`, `DB_PORTA` | Portas no computador: 5290, 5280 e 5434 |
| `WEB_ENDERECO` | `0.0.0.0` atende a rede; `127.0.0.1`, só este computador |
| `REDE_URL` | Endereço mostrado em **Usar no celular**, como `http://192.168.0.10:5290` |
| `DOMINIO`, `ATRAS_DE_PROXY` | HTTPS. Use com `WEB_ENDERECO=127.0.0.1` e `docker compose --profile internet up -d` |
| `DIAS_ENDERECO` | Dias até apagar o endereço das corridas. Padrão: 180 |

`docker compose down` para tudo e mantém os dados. Com `-v`, apaga o banco.

## Desenvolvimento sem Docker para a aplicação

Requer o SDK do .NET 11. O banco continua no Compose.

```bash
docker compose up -d db
export ConnectionStrings__LavaRapidoMRP="Host=localhost;Port=5434;Database=lavarapido;Username=lavarapido;Password=<DB_SENHA>"
export Jwt__Chave="<JWT_CHAVE>" Seed__AdminSenha="<ADMIN_SENHA>"
dotnet run --project LavaRapidoMRP.API      # http://localhost:5280
dotnet run --project LavaRapidoMRP.Web      # em outro terminal, http://localhost:5290
```

## Problemas comuns

| Sintoma | Causa provável |
|---|---|
| `defina DB_SENHA no arquivo .env` | Falta o `.env` |
| API reinicia com erro de senha do banco | `DB_SENHA` mudou depois que o volume foi criado. Volte a senha antiga |
| O instalador para e diz que achou um banco sem as senhas | O `.env` original não está na pasta. Traga-o de volta; nada foi alterado |
| API não sobe e acusa hash de migration | Um script já aplicado foi editado. Desfaça a edição e crie uma migration nova |
| “O servidor não respondeu” | A API ainda está subindo ou caiu: `lavarapido registros` |
| Porta em uso | Troque `WEB_PORTA`, `API_PORTA` ou `DB_PORTA` no `.env` |
