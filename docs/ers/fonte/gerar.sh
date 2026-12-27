#!/usr/bin/env bash
# Gera saida/ers.pdf. Precisa de Python 3, Graphviz (dot), Poppler (pdftotext) e Google Chrome.
# O Chrome em Flatpak é o padrão. Para usar outro: CHROME=google-chrome docs/ers/fonte/gerar.sh
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
CHROME=${CHROME:-flatpak run --filesystem=$PWD/saida com.google.Chrome}
for x in python3 dot pdftotext; do command -v "$x" >/dev/null || { echo "Falta instalar: $x" >&2; exit 1; }; done
rm -rf saida; mkdir -p saida/site
cp -r telas ../../../LavaRapidoMRP.Web/wwwroot/fontes ../../../LavaRapidoMRP.Web/wwwroot/icone.svg saida/site/
# Três passadas: a primeira descobre as páginas do sumário, as outras confirmam.
for _ in 1 2 3; do
  python3 -B gera.py
  $CHROME --headless=new --user-data-dir="$PWD/saida/perfil" --no-first-run --no-pdf-header-footer --print-to-pdf="$PWD/saida/ers.pdf" "file://$PWD/saida/site/ers.html" 2>/dev/null
  pdftotext -layout saida/ers.pdf saida/p.txt
  python3 -B paginas.py
done
echo "Pronto: $PWD/saida/ers.pdf"
