#!/usr/bin/env bash
# Vida inteira de uma instalação, com Docker real: instalar, perder energia, reiniciar, copiar, restaurar, atualizar e desinstalar.
#   instalador/testes/ciclo.sh bash|pwsh
# Usa um projeto à parte (lavarapido-teste-inst) e o apaga no fim. REINICIAR_DOCKER=1 reinicia o serviço: só em máquina de teste.
set -euo pipefail
cd "$(dirname "$0")/../.."
TIPO=${1:-bash}
T=$(mktemp -d); export LAVARAPIDO_NOME=lavarapido-teste-inst LAVARAPIDO_SEM_NAVEGADOR=1; unset DISPLAY WAYLAND_DISPLAY
PASTA="$T/pasta com espaço"
certo() { echo "ok  $1"; }
errado() { echo "FALHOU  $1" >&2; exit 1; }
igual() { [ "$2" = "$3" ] && certo "$1" || errado "$1: esperado '$3', veio '$2'"; }
limpar() { docker compose -p "$LAVARAPIDO_NOME" down -v >/dev/null 2>&1 || true; docker volume rm "${LAVARAPIDO_NOME}_dados" "${LAVARAPIDO_NOME}_chaves" >/dev/null 2>&1 || true; docker image rm "$LAVARAPIDO_NOME/api" "$LAVARAPIDO_NOME/web" >/dev/null 2>&1 || true; rm -rf "$T"; }
trap limpar EXIT

mkdir "$T/LavaRapidoMRP-x"; git ls-files -co --exclude-standard | grep -v '^docs/\|^LavaRapidoMRP.Tests/' | tar -cf - -T - | tar -xf - -C "$T/LavaRapidoMRP-x"
if [ "$TIPO" = pwsh ]; then
  (cd "$T" && python3 -m zipfile -c pacote.zip LavaRapidoMRP-x); export LAVARAPIDO_PACOTE="$T/pacote.zip" LOCALAPPDATA="$T"
  instalar() { pwsh -NoProfile -File instalar.ps1 -Pasta "$PASTA" "$@"; }
  cf() { pwsh -NoProfile -File "$PASTA/app/instalador/lavarapido.ps1" "$@"; }
  LOCAL=-SoLocal DEMO=-Demo SENHA=-Senha SIM=-Sim SERVIDOR="-Modo servidor"
else
  tar -czf "$T/pacote.tar.gz" -C "$T" LavaRapidoMRP-x; export LAVARAPIDO_PACOTE="file://$T/pacote.tar.gz" DOCKER_CONFIG=${DOCKER_CONFIG:-$HOME/.docker}; mkdir "$T/casa"; export HOME="$T/casa"
  instalar() { bash -s -- --pasta "$PASTA" "$@" < instalar.sh; }
  cf() { "$HOME/.local/bin/$LAVARAPIDO_NOME" "$@"; }
  LOCAL=--so-local DEMO=--demo SENHA=--senha SIM=--sim SERVIDOR="--modo servidor"
fi
ler() { sed -n "s/^$1=//p" "$PASTA/.env"; }
sql() { docker exec "$LAVARAPIDO_NOME-db-1" psql -U lavarapido -d lavarapido -qAtc "$1"; }
marca() { sql "select count(*) from categoria where descricao = 'Marca do teste'"; }
tela() { curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:$(ler WEB_PORTA)/Entrar" || true; }

saida=$(instalar $DEMO $SENHA senha-do-teste-1); echo "$saida"
case "$saida" in *"instalado e no ar"*senha-do-teste-1*) certo "instala e mostra a senha" ;; *) errado "instalação" ;; esac
igual "tela no ar" "$(tela)" 200
igual "desktop aceita o celular" "$(docker port "$LAVARAPIDO_NOME-web-1" 8080 | head -1 | cut -d: -f1)" 0.0.0.0
igual "banco e API só neste computador" "$(docker port "$LAVARAPIDO_NOME-db-1" 5432 | cut -d: -f1) $(docker port "$LAVARAPIDO_NOME-api-1" 8080 | cut -d: -f1)" "127.0.0.1 127.0.0.1"
igual "o endereço do celular abre" "$(curl -s -o /dev/null -w '%{http_code}' "$(ler REDE_URL)/Entrar")" 200
case "$(cf celular)" in *"$(ler REDE_URL)"*) certo "mostra o endereço do celular" ;; *) errado "comando celular" ;; esac
sql "insert into categoria (descricao) values ('Marca do teste')"
vendas=$(sql 'select count(*) from venda'); [ "$vendas" -gt 100 ] || errado "demonstração vazia"

docker kill "$LAVARAPIDO_NOME-db-1" "$LAVARAPIDO_NOME-api-1" "$LAVARAPIDO_NOME-web-1" >/dev/null
cf iniciar; igual "dados depois da queda de energia" "$(marca) $(sql 'select count(*) from venda')" "1 $vendas"
[ -f "$PASTA/backups/lavarapido-$(date +%Y-%m-%d).dump" ] && certo "cópia do dia" || errado "cópia do dia"
if [ "${REINICIAR_DOCKER:-}" = 1 ]; then
  sudo systemctl restart docker
  for _ in $(seq 60); do [ "$(tela)" = 200 ] && break; sleep 2; done
  igual "volta sozinho quando o Docker reinicia" "$(tela) $(marca)" "200 1"
fi
cf parar; igual "desligado" "$(tela)" 000
cf; igual "ligado de novo" "$(tela) $(marca)" "200 1"

copia=$(cf backup | sed 's/^Cópia guardada em //' | tr -d '\r')
sql "delete from categoria where descricao = 'Marca do teste'; create table sobra (i int)"
cf restaurar "$copia" $SIM; igual "restaura a cópia inteira" "$(marca) $(sql "select to_regclass('sobra') is null") $(tela)" "1 t 200"
echo x > "$T/ruim.dump"; cf restaurar "$T/ruim.dump" $SIM && errado "aceitou cópia inválida" || igual "recusa cópia inválida" "$(marca)" 1

cf atualizar; igual "atualiza e mantém os dados" "$(tela) $(marca)" "200 1"
instalar $LOCAL >/dev/null; igual "opção só local" "$(docker port "$LAVARAPIDO_NOME-web-1" 8080 | cut -d: -f1)" 127.0.0.1
instalar $SERVIDOR; igual "modo servidor atende a rede" "$(docker port "$LAVARAPIDO_NOME-web-1" 8080 | head -1 | cut -d: -f1)" 0.0.0.0

cf desinstalar; docker volume inspect "${LAVARAPIDO_NOME}_dados" >/dev/null && certo "desinstala sem apagar o banco"
mv "$PASTA/.env" "$T/env"; saida=$(instalar 2>&1 || true)
case "$saida" in *"Já existe um banco"*) certo "não passa por cima de um banco sem as senhas" ;; *) errado "$saida" ;; esac
mv "$T/env" "$PASTA/.env"; instalar >/dev/null; igual "reinstala e encontra os dados" "$(tela) $(marca)" "200 1"
echo "Tudo certo ($TIPO)."
