#!/bin/bash
# Instalação no macOS de verdade (bash 3.2), com o Docker simulado. Roda no GitHub.
set -euo pipefail
cd "$(dirname "$0")/../.."
T=$(mktemp -d); mkdir -p "$T/bin" "$T/site" "$T/LavaRapidoMRP-x" "$T/casa/pasta"
export DOCKER_FALSO_LOG="$T/docker.log" HOME="$T/casa" LAVARAPIDO_PACOTE="file://$T/pacote.tar.gz"
printf '#!/bin/bash\nexec python3 "%s" "$@"\n' "$PWD/instalador/testes/docker_falso.py" > "$T/bin/docker"
printf '#!/bin/bash\necho "$@" >> "%s/open.log"\n' "$T" > "$T/bin/open"
chmod +x "$T/bin/"*; export PATH="$T/bin:$PATH"
echo ok > "$T/site/Entrar"; python3 -m http.server 5490 --bind 127.0.0.1 --directory "$T/site" >/dev/null 2>&1 & trap 'kill %1' EXIT
cp -R instalar.sh instalador docker-compose.yml "$T/LavaRapidoMRP-x"; tar -czf "$T/pacote.tar.gz" -C "$T" LavaRapidoMRP-x
conferir() { local n=$1; shift; "$@" && echo "ok  $n" || { echo "FALHOU  $n" >&2; exit 1; }; }
printf 'COMPOSE_PROJECT_NAME=lavarapido\nWEB_PORTA=5490\nADMIN_SENHA=x\n' > "$HOME/pasta/.env"
DOCKER_FALSO_VOLUME=1 /bin/bash -s -- --pasta "$HOME/pasta" < instalar.sh
conferir "cópia antes de atualizar" ls "$HOME/pasta/backups/"lavarapido-antes-de-atualizar-*.dump
conferir "atalho válido" plutil -lint "$HOME/Applications/LavaRapidoMRP.app/Contents/Info.plist"
"$HOME/Applications/LavaRapidoMRP.app/Contents/MacOS/LavaRapidoMRP"
conferir "o ícone abre o navegador" grep -q "http://localhost:5490" "$T/open.log"
conferir "cópia do dia" test -f "$HOME/pasta/backups/lavarapido-$(date +%Y-%m-%d).dump"
"$HOME/.local/bin/lavarapido" situacao
"$HOME/.local/bin/lavarapido" desinstalar
conferir "desinstala" test ! -e "$HOME/Applications/LavaRapidoMRP.app" -a -f "$HOME/pasta/.env"
echo "Tudo certo (macOS)."
