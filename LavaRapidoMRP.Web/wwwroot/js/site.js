"use strict";
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
const moeda = v => v.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
const numero = v => v.toLocaleString("pt-BR", { maximumFractionDigits: 4 });
const campoNumero = v => v.toLocaleString("pt-BR", { maximumFractionDigits: 4, useGrouping: false });

/** Mesma regra do servidor: vírgula é decimal; ponto só é milhar quando separa grupos de três dígitos. */
function ler(texto) {
    let t = (texto ?? "").replace(/R\$|\s/g, "");
    if (t.includes(",") || /^-?\d{1,3}(\.\d{3})+$/.test(t)) t = t.replaceAll(".", "").replace(",", ".");
    const v = Number(t);
    return t !== "" && Number.isFinite(v) ? v : 0;
}
function el(tag, props = {}, ...filhos) {
    const e = Object.assign(document.createElement(tag), props);
    e.append(...filhos);
    return e;
}
function abrir(d) { if (d && !d.open) d.showModal(); }

/* Geral */
const botaoMenu = $("[data-menu]");
function alternarMenu(aberto) {
    $("#menu").classList.toggle("aberto", aberto);
    botaoMenu.setAttribute("aria-expanded", aberto);
    if (aberto) $("#menu li a").focus(); else botaoMenu.focus();
}
botaoMenu?.addEventListener("click", () => alternarMenu(!$("#menu").classList.contains("aberto")));
$("[data-fechar-menu]")?.addEventListener("click", () => alternarMenu(false));
$("#menu")?.addEventListener("keydown", e => { if (e.key === "Escape" && e.currentTarget.classList.contains("aberto")) alternarMenu(false); });
$(".abas [aria-current]")?.scrollIntoView({ block: "nearest", inline: "center" });
document.addEventListener("click", e => {
    const alvo = e.target.closest("[data-dialogo], [data-fechar], [data-imprimir], [data-confirmar]");
    if (!alvo) return;
    if (alvo.dataset.confirmar && !confirm(alvo.dataset.confirmar)) e.preventDefault();
    if (alvo.dataset.dialogo) abrir(document.getElementById(alvo.dataset.dialogo));
    if ("fechar" in alvo.dataset) alvo.closest("dialog").close();
    if ("imprimir" in alvo.dataset) print();
});
$$("dialog[data-aberto=sim]").forEach(abrir);
// Evita o envio duplo; o valor do botão já foi coletado quando este código roda.
document.addEventListener("submit", e => {
    if (e.defaultPrevented || e.target.method !== "post") return;
    setTimeout(() => $$("button", e.target).forEach(b => b.disabled = true));
});
addEventListener("pageshow", e => { if (e.persisted) location.reload(); });

/* Dica dos gráficos. Escuta o documento: o painel troca os gráficos ao se atualizar */
const dica = document.body.appendChild(el("div", { id: "dica", hidden: true }));
function mostrarDica(g, x, y) {
    dica.textContent = g.dataset.dica;
    dica.hidden = false;
    dica.style.left = Math.min(Math.max(x - dica.offsetWidth / 2, 8), innerWidth - dica.offsetWidth - 8) + "px";
    dica.style.top = Math.max(y - dica.offsetHeight - 12, 8) + "px";
}
document.addEventListener("pointermove", e => {
    const g = e.target.closest?.("[data-dica]");
    if (g) mostrarDica(g, e.clientX, e.clientY); else if (!document.activeElement?.closest("[data-dica]")) dica.hidden = true;
});
document.addEventListener("focusin", e => {
    const g = e.target.closest("[data-dica]");
    if (!g) return void (dica.hidden = true);
    const r = g.getBoundingClientRect();
    mostrarDica(g, r.left + r.width / 2, r.top + 24);
});
document.addEventListener("focusout", () => dica.hidden = true);

/* Troca um trecho da página pela versão nova do servidor, sem atrapalhar quem está usando.
   Elemento com id recupera o foco depois da troca; sem id, a troca espera. */
function atualizarSozinho(alvo) {
    setInterval(async () => {
        const foco = alvo.contains(document.activeElement) ? document.activeElement : null;
        if (document.hidden || $("dialog[open]") || (foco && !foco.id) || $("details[open], input:checked", alvo)) return;
        try {
            const r = await fetch(location.href);
            if (!r.ok || r.redirected) return;
            const novo = new DOMParser().parseFromString(await r.text(), "text/html").getElementById(alvo.id);
            if (!novo) return;
            alvo.replaceChildren(...novo.childNodes);
            if (foco) document.getElementById(foco.id)?.focus({ preventScroll: true });
            alvo.dispatchEvent(new Event("atualizado", { bubbles: true }));
        } catch { /* sem rede: tenta na próxima */ }
    }, alvo.dataset.atualizar * 1000);
}
$$("[data-atualizar]").forEach(atualizarSozinho);

/* Linhas que se repetem (produtos da ficha, parcelas) */
$$("[data-editor]").forEach(editor => {
    const linhas = $("[data-linhas]", editor), modelo = $("template[data-modelo]", editor);
    let proximo = $$("[data-linha]", linhas).length;
    $("[data-adicionar]", editor).addEventListener("click", () => {
        const caixa = document.createElement("tbody");
        caixa.innerHTML = modelo.innerHTML.replaceAll("__i__", `n${proximo++}`);
        const nova = caixa.firstElementChild;
        linhas.append(nova);
        $("select, input:not([type=hidden])", nova)?.focus();
        editor.dispatchEvent(new Event("input", { bubbles: true }));
    });
    linhas.addEventListener("click", e => {
        if (!e.target.closest("[data-remover]")) return;
        e.target.closest("[data-linha]").remove();
        editor.dispatchEvent(new Event("input", { bubbles: true }));
    });
});

/* Estado e cidade */
$$("[data-uf]").forEach(uf => uf.addEventListener("change", async () => {
    const cidade = document.getElementById(uf.dataset.uf);
    cidade.replaceChildren(new Option("Escolha", ""));
    if (!uf.value) return;
    const lista = await (await fetch(`/Apoio?handler=Cidades&uf=${uf.value}`)).json();
    cidade.append(...lista.map(c => new Option(c.nome, c.id)));
}));

/* Serviço: preço que alcança a margem, em reais inteiros para cima */
$("[data-margem-alvo]")?.addEventListener("input", e => {
    const margem = ler(e.target.value);
    $$("[data-custo-tipo]").forEach(c => { c.textContent = margem > 0 && margem < 100 ? moeda(Math.ceil(Number(c.dataset.custoTipo) / (1 - margem / 100))) : "–"; });
});

/* Ficha técnica: custo na hora */
const ficha = $("[data-ficha]");
if (ficha) {
    // Fator para a unidade base de cada grandeza.
    const un = { KG: ["massa", 1e6], G: ["massa", 1e3], MG: ["massa", 1], L: ["volume", 1e3], ML: ["volume", 1], CM: ["comprimento", 1], UN: ["contagem", 1] };
    const custo = v => v > 0 && v < .1 ? "R$ " + v.toLocaleString("pt-BR", { minimumFractionDigits: 4, maximumFractionDigits: 4 }) : moeda(v);
    const calcular = () => {
        let total = 0;
        const erros = [];
        $$("[data-linha]", ficha).forEach(l => {
            const o = $("[data-ingrediente]", l).selectedOptions[0], saida = $("[data-custo-linha]", l);
            if (!o?.value) { saida.textContent = "–"; return; }
            const de = un[$("[data-un]", l).value], para = un[o.dataset.unidade];
            if (de[0] !== para[0]) { saida.textContent = "–"; erros.push(o.text); return; }
            const v = ler($("[data-qtd]", l).value) * (ler($("[data-fator]", l).value) || 1) * de[1] / para[1] * Number(o.dataset.custo);
            total += v;
            saida.textContent = custo(v);
        });
        const rende = ler($("#Rendimento").value), unitario = rende > 0 ? total / rende : 0, obra = Number($("[data-obra]", ficha)?.dataset.obra ?? 0), preco = Number(ficha.dataset.preco), alvo = Number(ficha.dataset.cmv);
        const por = (s, t) => { const e = $(s, ficha); if (e) e.textContent = t; };
        por("[data-total]", moeda(total));
        por("[data-unitario]", unitario ? custo(unitario) : "–");
        por("[data-margem]", preco ? moeda(preco - unitario - obra) : "–");
        por("[data-cmv-atual]", preco ? (unitario / preco * 100).toLocaleString("pt-BR", { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + "%" : "–");
        por("[data-sugerido]", unitario && alvo ? moeda(unitario / (alvo / 100)) : "–");
        const aviso = $("[data-aviso]", ficha);
        aviso.hidden = !erros.length;
        aviso.textContent = `Unidade incompatível com o estoque: ${erros.join(", ")}.`;
    };
    ficha.addEventListener("input", e => {
        // Trocou o produto: sugere uma unidade da mesma grandeza do estoque.
        if (e.target.matches?.("[data-ingrediente]")) {
            const u = $("[data-un]", e.target.closest("[data-linha]")), estoque = e.target.selectedOptions[0].dataset.unidade;
            if (estoque && un[u.value][0] !== un[estoque][0]) u.value = { KG: "G", L: "ML" }[estoque] ?? estoque;
        }
        calcular();
    });
    calcular();
}

/* Produção */
const producao = $("[data-producao]");
if (producao) {
    const receita = $("select", producao), previsto = $("#Dados_RendimentoPrevisto"), real = $("#Dados_RendimentoReal");
    const preencher = () => {
        const o = receita.selectedOptions[0];
        if (o?.value) previsto.value = real.value = o.dataset.rendimento;
    };
    receita.addEventListener("change", preencher);
    if (ler(previsto.value) === 0) { previsto.value = real.value = ""; preencher(); }
}

/* Estoque e títulos */
document.addEventListener("click", e => {
    const a = e.target.closest("[data-ajustar]"), q = e.target.closest("[data-quitar]");
    if (a) {
        const d = $("#dlg-ajuste");
        $("[data-texto]", d).textContent = `${a.dataset.produto}. O sistema mostra ${a.dataset.saldo} ${a.dataset.un}.`;
        $("[name=produtoId]", d).value = a.dataset.ajustar;
        $("[name=novoSaldo]", d).value = "";
        abrir(d);
    }
    if (q) {
        const d = $("#dlg-quitar"), valor = $("[name='dados.ValorPago']", d);
        $("[data-texto]", d).textContent = q.dataset.titulo;
        $("[name='dados.Id']", d).value = q.dataset.quitar;
        $$("[data-soma]", d).forEach(i => i.value = "0");
        const base = ler(q.dataset.valor);
        valor.value = q.dataset.valor;
        $$("[data-soma]", d).forEach(i => i.oninput = () => valor.value = campoNumero(Math.round($$("[data-soma]", d).reduce((s, x) => s + ler(x.value) * Number(x.dataset.soma), base) * 100) / 100));
        abrir(d);
    }
});

/* Conferência da NF-e */
$$("[data-item-nota]").forEach(item => {
    const vinculo = $("[data-vinculo]", item), novo = $("[data-novo]", item);
    const atualizar = () => {
        const existente = !!vinculo.value;
        novo.hidden = existente;
        $$("input, select", novo).forEach(c => c.disabled = existente);
        const un = existente ? vinculo.selectedOptions[0].dataset.un : $("[data-nova-un]", item).selectedOptions[0].text;
        $("[data-un-estoque]", item).textContent = un;
        $("[data-entra]", item).textContent = `Entram ${numero(ler($("[data-embalagem]", item).value) * ler($("[data-recebida]", item).value))} ${un} no estoque.`
            // CX, FD, PCT: embalagem quase nunca contém uma unidade só.
            + (item.dataset.embalado && ler($("[data-embalagem]", item).value) === 1 ? ` Confira: 1 ${item.dataset.unCompra} contém só 1 ${un}?` : "");
    };
    item.addEventListener("input", atualizar);
    atualizar();
});

/* Placa: só letras e números, em maiúsculas */
document.addEventListener("input", e => {
    if (!e.target.matches?.("[data-placa]")) return;
    const c = e.target, fim = c.selectionStart, limpo = c.value.toUpperCase().replace(/[^A-Z0-9-]/g, "");
    if (limpo !== c.value) { c.value = limpo; c.setSelectionRange(fim, fim); }
});

/* Foto da placa: reduz no aparelho, para a leitura ser rápida mesmo em Wi-Fi fraco */
const fotoPlaca = $("[data-foto-placa]");
if (fotoPlaca) {
    const arquivo = $("input[type=file]", fotoPlaca);
    const reduzir = async original => {
        const url = URL.createObjectURL(original);
        try {
            const img = el("img", { src: url });
            await img.decode();
            const escala = Math.min(1, 1600 / Math.max(img.naturalWidth, img.naturalHeight));
            const tela = el("canvas", { width: Math.round(img.naturalWidth * escala), height: Math.round(img.naturalHeight * escala) });
            tela.getContext("2d").drawImage(img, 0, 0, tela.width, tela.height);
            const blob = await new Promise(r => tela.toBlob(r, "image/jpeg", .88));
            const caixa = new DataTransfer();
            caixa.items.add(new File([blob], "placa.jpg", { type: "image/jpeg" }));
            arquivo.files = caixa.files;
        } catch { /* formato que o navegador não abre: vai a foto original */ }
        finally { URL.revokeObjectURL(url); }
    };
    arquivo.addEventListener("change", async () => {
        if (!arquivo.files.length) return;
        $("[data-lendo]", fotoPlaca).hidden = false;
        $(".disparo", fotoPlaca).hidden = true;
        await reduzir(arquivo.files[0]);
        fotoPlaca.submit();
    });
}

/* Endereço pelo CEP. A posição no mapa vem junto e serve para o preço do leva e traz. */
$$("[data-cep]").forEach(cep => {
    const area = cep.closest("[data-endereco]"), campo = n => document.getElementById(`${cep.dataset.cep}_${n}`);
    let ultimo = cep.value.replace(/\D/g, "");
    cep.addEventListener("input", async () => {
        const n = cep.value.replace(/\D/g, "");
        if (n.length !== 8 || n === ultimo) return;
        ultimo = n;
        const r = await fetch(`/Apoio?handler=Cep&cep=${n}`).then(r => r.ok ? r.json() : null).catch(() => null);
        if (n !== ultimo) return;
        for (const [seletor, v] of [["[data-lat]", r?.latitude], ["[data-lon]", r?.longitude]]) $(seletor, area).value = v == null ? "" : String(v).replace(".", ",");
        if (!r) return;
        for (const [nome, v] of [["Endereco", r.endereco], ["Bairro", r.bairro]]) if (v) campo(nome).value = v;
        if (r.uf) {
            const uf = campo("Uf"), cidade = campo("CidadeId");
            uf.value = r.uf;
            const lista = await (await fetch(`/Apoio?handler=Cidades&uf=${r.uf}`)).json();
            cidade.replaceChildren(new Option("Escolha", ""), ...lista.map(c => new Option(c.nome, c.id)));
            cidade.value = r.cidadeId ?? lista.find(c => semAcento(c.nome) === semAcento(r.cidade ?? ""))?.id ?? "";
        }
        campo("Numero").focus();
    });
});
function semAcento(t) { return t.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase(); }
function esperar(f, ms) { let t; return (...a) => { clearTimeout(t); t = setTimeout(() => f(...a), ms); }; }

/* Quem é o cliente: procura no cadastro ou cadastra com nome e celular */
$$("[data-quem]").forEach(quem => {
    const id = $("[data-cliente-id]", quem), nome = $("[data-cliente-nome]", quem), busca = $("#busca-cliente"), lista = $("[data-resultados]", quem), novo = $("[data-cliente-novo]", quem);
    const mostrar = modo => {
        $("[data-escolhido]", quem).hidden = modo !== "escolhido";
        $("[data-buscar]", quem).hidden = modo !== "buscar";
        if (novo) { novo.hidden = modo !== "novo"; $$("input", novo).forEach(i => { i.disabled = modo !== "novo"; i.required = modo === "novo"; }); }
    };
    const escolher = (i, n) => {
        id.value = i ?? ""; nome.value = n ?? "";
        $("[data-nome]", quem).textContent = n ?? "";
        mostrar(i ? "escolhido" : "buscar");
        quem.dispatchEvent(new CustomEvent("cliente", { bubbles: true, detail: i ? Number(i) : null }));
    };
    const procurar = esperar(async () => {
        const t = busca.value.trim();
        if (t.length < 2) return lista.replaceChildren();
        const achados = await (await fetch(`/Apoio?handler=Clientes&busca=${encodeURIComponent(t)}`)).json();
        if (busca.value.trim() !== t) return;
        lista.replaceChildren(...achados.map(c => {
            const b = el("button", { type: "button" }, el("span", {}, el("strong", { textContent: c.nome }), el("small", { textContent: [c.celular, c.veiculos].filter(Boolean).join(", ") })));
            b.addEventListener("click", () => { lista.replaceChildren(); busca.value = ""; escolher(c.id, c.nome); });
            return el("li", {}, b);
        }));
        if (!achados.length) lista.append(el("li", { className: "vazio", textContent: "Ninguém com esse nome, celular ou placa." }));
    }, 250);
    busca.addEventListener("input", procurar);
    busca.addEventListener("keydown", e => { if (e.key === "Enter") { e.preventDefault(); $("button", lista)?.click(); } });
    $("[data-trocar]", quem).addEventListener("click", () => {
        $$("[data-donos] input").forEach(r => r.checked = false);
        escolher(null); busca.focus();
    });
    $("[data-novo-cliente]", quem)?.addEventListener("click", () => {
        escolher(null); mostrar("novo");
        // O que já foi digitado na busca vira nome ou celular.
        const t = busca.value.trim(), alvo = /^[\d\s()+-]{8,}$/.test(t) ? "#novo-celular" : "#novo-nome";
        if (t) $(alvo).value = t;
        $(t && alvo === "#novo-nome" ? "#novo-celular" : "#novo-nome").focus();
    });
    $("[data-voltar-busca]", quem)?.addEventListener("click", () => { escolher(null); busca.focus(); });
    $$("[data-donos] input").forEach(r => r.addEventListener("change", () => escolher(r.value, r.dataset.nome)));
    mostrar(id.value ? "escolhido" : $("#novo-nome")?.value ? "novo" : "buscar");
});

/* Serviços e mercadorias com o preço do tipo de veículo */
const duracao = m => m < 60 ? `${m} min` : `${Math.floor(m / 60)}h${m % 60 ? String(m % 60).padStart(2, "0") : ""}`;
$$("[data-catalogo]").forEach(cat => {
    const form = cat.closest("form"), guardado = $("[data-itens]", cat), lista = $("[data-lista]", cat), estado = $("[data-estado]", cat), busca = $("input[type=search]", cat), d = $("[data-combo]", cat);
    const resumo = $("[data-resumo]", form), soMercadoria = !!cat.dataset.soMercadoria;
    let produtos = [], escolhidos = [];
    try { escolhidos = JSON.parse(guardado.value || "[]"); } catch { /* recomeça vazio */ }

    const preco = i => {
        const p = produtos.find(x => x.produtoId === i.produtoId);
        if (!p) return { valor: 0, minutos: 0, texto: "" };
        const opcoes = (i.escolhas ?? []).map((id, n) => p.etapas[n]?.opcoes.find(o => o.produtoId === id)).filter(Boolean);
        return { valor: (p.preco + opcoes.reduce((s, o) => s + o.adicional, 0)) * i.quantidade, minutos: (p.etapas.length ? opcoes.reduce((s, o) => s + o.duracaoMin, 0) : p.duracaoMin) * i.quantidade, texto: opcoes.map(o => o.produto).join(", ") };
    };
    const mudar = () => {
        guardado.value = JSON.stringify(escolhidos);
        const contas = escolhidos.map(preco), minutos = contas.reduce((s, c) => s + c.minutos, 0);
        $("[data-total]", resumo).textContent = moeda(contas.reduce((s, c) => s + c.valor, 0));
        $("[data-tempo]", resumo).textContent = !escolhidos.length ? (soMercadoria ? "nenhum item" : "nenhum serviço") : [`${escolhidos.length} ${escolhidos.length === 1 ? "item" : "itens"}`, minutos ? duracao(minutos) : ""].filter(Boolean).join(", ");
        desenhar();
        cat.dispatchEvent(new Event("itens", { bubbles: true }));
    };
    const somar = (p, q) => {
        const i = escolhidos.find(x => x.produtoId === p.produtoId);
        if (!i) escolhidos.push({ produtoId: p.produtoId, quantidade: 1 }); else if ((i.quantidade += q) < 1) escolhidos.splice(escolhidos.indexOf(i), 1);
        mudar();
    };
    const combo = p => {
        $("h2", d).textContent = p.descricao;
        $("[data-etapas]", d).replaceChildren(...p.etapas.map(e => el("fieldset", { className: "opcoes" }, el("legend", { textContent: e.descricao }), ...e.opcoes.map((o, k) => {
            const r = el("input", { type: "radio", name: `etapa-${e.etapa}`, value: o.produtoId, defaultChecked: k === 0 });
            return el("label", {}, r, ` ${o.produto}${o.adicional > 0 ? ` (+ ${moeda(o.adicional)})` : ""}`);
        }))));
        $("[data-escolher]", d).onclick = () => {
            escolhidos.push({ produtoId: p.produtoId, quantidade: 1, escolhas: $$("input:checked", d).map(r => Number(r.value)) });
            d.close(); mudar();
        };
        abrir(d);
    };
    const linha = p => {
        const i = escolhidos.find(x => x.produtoId === p.produtoId), conta = i && preco(i), falta = p.saldo !== null && p.saldo < 1;
        const detalhe = [conta?.texto, p.duracaoMin && !p.etapas.length ? duracao(p.duracaoMin) : "", p.etapas.length && !i ? "monte escolhendo as etapas" : "", falta ? "sem estoque" : ""].filter(Boolean).join(", ");
        const valor = el("span", { className: "valor", textContent: moeda(i ? conta.valor : p.preco) });
        const b = el("button", { type: "button", className: "item", disabled: falta && !i }, el("span", { className: "marca-item", ariaHidden: "true" }), el("span", { className: "descricao" }, el("strong", { textContent: p.descricao }), ...(detalhe ? [el("small", { textContent: detalhe })] : [])), valor);
        b.dataset.produto = p.produtoId;
        b.setAttribute("aria-pressed", !!i);
        b.addEventListener("click", () => {
            if (i) { escolhidos.splice(escolhidos.indexOf(i), 1); mudar(); }
            else if (p.etapas.length) combo(p); else somar(p, 1);
        });
        const li = el("li", {}, b);
        if (i && p.tipo === "MERCADORIA") {
            const passo = (q, rotulo, sinal) => { const x = el("button", { type: "button", textContent: sinal, ariaLabel: `${rotulo} ${p.descricao}`, disabled: q > 0 && p.saldo !== null && i.quantidade >= p.saldo }); x.addEventListener("click", () => somar(p, q)); return x; };
            li.append(el("div", { className: "passo" }, passo(-1, "Diminuir", "−"), el("output", { textContent: i.quantidade }), passo(1, "Aumentar", "+")));
        }
        return li;
    };
    const desenhar = () => {
        const t = semAcento(busca.value.trim()), foco = document.activeElement?.dataset?.produto;
        const visiveis = produtos.filter(p => !t || semAcento(p.descricao).includes(t) || p.codigo.toLowerCase().startsWith(t));
        const grupos = new Map();
        visiveis.forEach(p => grupos.set(p.grupo, [...(grupos.get(p.grupo) ?? []), p]));
        lista.replaceChildren(...[...grupos].map(([g, itens]) => el("section", {}, el("h3", { textContent: g }), el("ul", { className: "escolha-itens" }, ...itens.map(linha)))));
        if (foco) $(`[data-produto="${foco}"]`, lista)?.focus({ preventScroll: true });
        if (produtos.length) { estado.hidden = visiveis.length > 0; estado.textContent = "Nada com esse nome."; }
    };
    const carregar = async categoria => {
        if (!categoria && !soMercadoria) { produtos = []; estado.hidden = false; estado.textContent = "Escolha o tipo de veículo para ver os preços."; return mudar(); }
        const todos = await fetch(`/Apoio?handler=Catalogo${categoria ? `&categoria=${categoria}` : ""}`).then(r => r.ok ? r.json() : null).catch(() => null);
        if (!todos) { estado.hidden = false; estado.textContent = "Não consegui buscar os preços. Confira a conexão e recarregue a página."; return; }
        produtos = todos.filter(p => !soMercadoria || p.tipo === "MERCADORIA");
        escolhidos = escolhidos.filter(i => produtos.some(p => p.produtoId === i.produtoId));
        mudar();
    };
    busca.addEventListener("input", desenhar);
    busca.addEventListener("keydown", e => { if (e.key === "Enter") e.preventDefault(); });
    // Mudou o tipo do veículo: mudam preços e tempos, a escolha continua.
    form.addEventListener("change", e => { if (e.target.matches("select[data-categoria]")) carregar(e.target.value); });
    if (cat.dataset.categoria || soMercadoria) carregar(cat.dataset.categoria);
    form.addEventListener("submit", e => {
        if (escolhidos.length || !(soMercadoria || form.hasAttribute("data-agendar") || cat.closest("dialog"))) return;
        e.preventDefault(); alert("Escolha pelo menos um item da lista.");
    }, true);
});

/* Agendar: carros do cliente, preço do leva e traz e horários livres */
const agendar = $("[data-agendar]");
if (agendar) {
    const veiculoId = $("[data-veiculo-id]"), lista = $("[data-veiculos]"), novo = $("[data-veiculo-novo]"), categoria = $("select[data-categoria]"), caixa = $("[data-horarios]"), orcamento = $("[data-orcamento]");
    const usar = v => {
        veiculoId.value = v?.id ?? "";
        novo.hidden = !!v;
        $$("input", novo).forEach(i => i.disabled = !!v);
        if (v) { categoria.value = v.categoriaId; categoria.dispatchEvent(new Event("change", { bubbles: true })); }
    };
    const carros = async cliente => {
        const achados = cliente ? await (await fetch(`/Apoio?handler=Veiculos&cliente=${cliente}`)).json() : [];
        lista.hidden = !achados.length;
        const opcao = (texto, v, marcado) => {
            const r = el("input", { type: "radio", name: "carro", checked: marcado });
            r.addEventListener("change", () => usar(v));
            return el("label", {}, r, ` ${texto}`);
        };
        const atual = achados.find(v => String(v.id) === veiculoId.value) ?? achados[0];
        lista.replaceChildren($("legend", lista), ...achados.map(v => opcao(`${v.modelo} ${v.placa}`, v, v === atual)), ...(achados.length ? [opcao("Outro carro", null, false)] : []));
        usar(atual);
    };
    let pedido = 0;
    const buscar = esperar(async () => {
        const vez = ++pedido, marcado = $("[name=Inicio]:checked", caixa)?.value;
        const r = await fetch("?handler=Horarios", { method: "POST", body: new FormData(agendar) }).then(r => r.json()).catch(() => ({ erro: "Não consegui buscar os horários. Confira a conexão." }));
        if (vez !== pedido) return;
        orcamento.hidden = !r.levaTraz && !r.avisoLevaTraz;
        orcamento.textContent = r.avisoLevaTraz ?? (r.levaTraz ? `Leva e traz: ${moeda(r.levaTraz.taxa)}, ${numero(r.levaTraz.kmRodados)} km rodados em ${duracao(r.levaTraz.minutos)}${r.levaTraz.noMinimo ? " (valor mínimo)" : ""}.` : "");
        if (r.erro || !r.horarios.length) return caixa.replaceChildren(el("p", { className: "vazio", textContent: r.erro ?? "Não cabe neste dia. Tente outro ou marque um encaixe." }));
        caixa.replaceChildren(el("fieldset", { className: "opcoes horas" }, el("legend", { textContent: `Horários livres para ${duracao(r.minutos)} de trabalho` }), ...r.horarios.map(h => {
            const i = el("input", { type: "radio", name: "Inicio", value: h, defaultChecked: h === marcado });
            return el("label", {}, i, new Date(h).toLocaleTimeString("pt-BR", { hour: "2-digit", minute: "2-digit" }));
        })));
    }, 350);
    agendar.addEventListener("cliente", e => carros(e.detail).then(buscar));
    agendar.addEventListener("itens", buscar);
    agendar.addEventListener("change", e => {
        if (e.target.name === "Leva.Modo") $("[data-distancia]").hidden = !e.target.value;
        if (["Dia", "Leva.Modo", "Leva.DistanciaKm"].includes(e.target.name)) buscar();
    });
    $("[data-distancia]").hidden = !$("[name='Leva.Modo']:checked")?.value;
    const inicial = $("[data-cliente-id]", agendar).value;
    if (inicial) carros(inicial); 
}

/* Recebimento */
const pagamento = $("[data-pagamento]");
if (pagamento) {
    const saldo = Number(pagamento.closest("dialog").dataset.saldo);
    const atualizar = () => {
        const meio = $("[name=meioId]:checked", pagamento), valor = $("#pg-valor"), cobrar = ler(valor.value);
        valor.setCustomValidity(cobrar <= 0 ? "Informe o valor." : cobrar > saldo ? `Falta receber ${moeda(saldo)}. Para dar troco, use o campo Dinheiro recebido.` : "");
        $("[data-cobrar]", pagamento).textContent = moeda(cobrar);
        const dinheiro = !!meio?.dataset.dinheiro, entregue = $("#pg-entregue"), dado = ler(entregue.value);
        $("[data-dinheiro-campo]").hidden = !dinheiro;
        if (!dinheiro) entregue.value = "";
        $("[data-troco]").textContent = !dinheiro || !dado ? "" : dado >= cobrar ? `, troco de ${moeda(dado - cobrar)}` : `, faltam ${moeda(cobrar - dado)}`;
        const max = Number(meio?.dataset.parcelas ?? 1), parcelas = $("#pg-parcelas");
        $("[data-parcelas-campo]").hidden = max < 2;
        if (parcelas.length !== max) parcelas.replaceChildren(...Array.from({ length: max }, (_, n) => new Option(n ? `${n + 1} vezes` : "À vista", n + 1)));
    };
    // O QR Code acompanha o valor digitado; só a última resposta vale.
    const quadro = $("[data-pix-quadro]", pagamento);
    let mostrado = null, espera;
    const pix = () => {
        const cobrar = ler($("#pg-valor").value), ativo = !!$("[name=meioId]:checked", pagamento)?.dataset.pix && cobrar > 0 && cobrar <= saldo;
        const pedido = ativo ? cobrar.toFixed(2) : null;
        if (pedido === mostrado) return;
        mostrado = pedido;
        clearTimeout(espera);
        quadro.hidden = !ativo;
        quadro.replaceChildren();
        if (!ativo) return;
        espera = setTimeout(async () => {
            let html = null;
            try { const r = await fetch(`${quadro.dataset.pixQuadro}&valor=${pedido}`); if (r.ok && !r.redirected) html = await r.text(); } catch { /* sem rede: mostra o aviso */ }
            if (mostrado !== pedido) return;
            if (html === null) { quadro.textContent = "Não foi possível montar o QR Code. Confira a conexão e escolha o Pix de novo."; mostrado = null; } else quadro.innerHTML = html;
        }, 300);
    };
    pagamento.addEventListener("input", () => { atualizar(); pix(); });
    atualizar();
    pix();
}

/* Copiar. Sem HTTPS, que é o caso na rede da loja, o navegador só aceita o jeito antigo. */
document.addEventListener("click", async e => {
    const b = e.target.closest("[data-copiar]");
    if (!b) return;
    const campo = document.getElementById(b.dataset.copiar);
    let ok = false;
    try { await navigator.clipboard.writeText(campo.value); ok = true; }
    catch { campo.focus(); campo.select(); ok = document.execCommand("copy"); }
    b.textContent = ok ? "Copiado" : "Selecione e copie";
    setTimeout(() => b.textContent = "Copiar código", 2500);
});

/* Corrida que não deu certo */
document.addEventListener("click", e => {
    const b = e.target.closest("[data-falhar]");
    if (!b) return;
    const d = $("#dlg-falhar");
    $("[name=id]", d).value = b.dataset.falhar;
    abrir(d);
});
