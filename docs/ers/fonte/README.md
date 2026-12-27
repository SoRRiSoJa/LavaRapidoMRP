# Fonte da ERS

O PDF em `docs/ers` é gerado a partir desta pasta.

| Arquivo | Conteúdo |
|---|---|
| `texto.py` | Texto dos capítulos, histórico, figuras e apêndices |
| `casos.py` | Casos de uso. Novos entram no fim, para não mudar a numeração |
| `regras.py` | Requisitos funcionais, regras de negócio e requisitos não funcionais |
| `gera.py` | Monta o HTML, os diagramas e o dicionário. A versão e a data da capa ficam aqui |
| `ers.css` | Aparência. A versão do rodapé fica aqui |
| `telas/` | Imagens do capítulo 5, com dados fictícios |
| `colunas.txt`, `regras.txt` | Estrutura do banco usada no dicionário |

Para gerar: `docs/ers/fonte/gerar.sh`. Precisa de Python 3, Graphviz, Poppler e Google Chrome. O resultado fica em `saida/ers.pdf`, que o git ignora; confira e copie para `docs/ers/`.

Depois de uma migration que mude tabelas, com o sistema no ar:

```bash
cd docs/ers/fonte
for t in colunas regras; do docker exec -i lavarapido-db-1 psql -U lavarapido -d lavarapido -At < $t.sql > $t.txt; done
```

Tabela nova precisa de uma descrição no apêndice C de `texto.py`; sem ela, a geração para e mostra o nome que falta.
