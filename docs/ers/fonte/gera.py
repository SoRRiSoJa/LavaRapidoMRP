import sys,re,json,subprocess,base64,os,html as H
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from casos import UC; from regras import RN,RNF,RF
B=os.path.dirname(os.path.abspath(__file__))+'/'; O=B+'saida/'; PJ=B+'../../../LavaRapidoMRP.Web/wwwroot/'
pag=json.load(open(O+'pag.json')) if os.path.exists(O+'pag.json') else {}
e=H.escape
toc=[]; corpo=[]; nfig=[0]; ntab=[0]
def w(s): corpo.append(s)
def h(n,num,t,cls=''):
    toc.append((n,num,t)); w(f'<h{n} class="{cls}" id="s{num.replace(".","-").replace(" ","")}"><span>{num}</span> {e(t)}</h{n}>')
def p(*ts):
    for t in ts: w(f'<p>{t}</p>')
def ul(its,tag='ul'): w(f'<{tag}>'+''.join(f'<li>{i}</li>' for i in its)+f'</{tag}>')
def tab(cab,lin,cls='',leg=None,larg=None):
    c=''
    if leg: ntab[0]+=1; c=f'<caption>Tabela {ntab[0]}. {leg}</caption>'
    cg='<colgroup>'+''.join(f'<col style="width:{x}%">' for x in larg)+'</colgroup>' if larg else ''
    w(f'<table class="{cls}">{c}{cg}<thead><tr>'+''.join(f'<th>{x}</th>' for x in cab)+'</tr></thead><tbody>'+''.join('<tr>'+''.join(f'<td>{x}</td>' for x in l)+'</tr>' for l in lin)+'</tbody></table>')
def fig(conteudo,leg,cls=''):
    nfig[0]+=1; w(f'<figure class="{cls}">{conteudo}<figcaption>Figura {nfig[0]}. {leg}</figcaption></figure>')
def img(n): return f'<img src="telas/{n}.png" alt="">'
def dot(src):
    r=subprocess.run(['dot','-Tsvg'],input=src,text=True,capture_output=True); assert r.returncode==0,r.stderr
    s=r.stdout[r.stdout.index('<svg'):]; return re.sub(r'<title>.*?</title>','',s)
F='fontname="Public Sans"'
# ---------- esquema real
cols={}
for l in open(B+'colunas.txt'):
    t,c,ty,tam,nul=l.rstrip('\n').split('|'); cols.setdefault(t,[]).append([c,ty,tam,nul])
pk,fk,dom={}, {}, {}
for l in open(B+'regras.txt'):
    t,k,c,ref,d=l.rstrip('\n').split('|',4)
    if k=='p': pk.setdefault(t,set()).add(c)
    if k=='f': fk.setdefault(t,{})[c]=ref
    if k=='c':
        m=re.findall(r"'([A-Z_]+)'::character varying",d)
        if m and 'ANY' in d and '<> ALL' not in d: dom.setdefault(t,{})[c]=m
def tipo(ty,tam):
    return {'character varying':f'varchar({tam})','character':f'char({tam})','numeric':f'numeric({tam})','timestamp with time zone':'timestamptz','integer':'integer'}.get(ty,ty)
def er(tabs,extra=(),dirr='LR'):
    s=f'digraph{{rankdir={dirr};bgcolor="transparent";nodesep=0.28;ranksep=0.75;node[shape=plain,{F},fontsize=10];edge[{F},color="#52646b",dir=both,arrowhead=crow,arrowtail=tee,arrowsize=.7];'
    for t in list(tabs)+list(extra):
        fora=t in extra; cor='#84939a' if fora else '#0b5c85'
        mostra=[] if fora else [c for c in cols[t] if c[0] in pk.get(t,()) or c[0] in fk.get(t,{}) or c[0] in DEST.get(t,())]
        s+=f'"{t}"[label=<<table border="1" color="#84939a" cellborder="0" cellspacing="0" cellpadding="3" bgcolor="white"><tr><td bgcolor="{cor}" align="left"><font color="white"><b> {t} </b></font></td></tr>'
        for c in mostra: s+=f'<tr><td align="left"> {c[0]}{" <b>PK</b>" if c[0] in pk.get(t,()) else ""}{" <b>FK</b>" if c[0] in fk.get(t,{}) else ""} </td></tr>'
        s+='</table>>];'
    vis=set()
    for t in list(tabs)+[x for x in extra if x=='produto' and 'grupo' in tabs]:
        for c,r in fk.get(t,{}).items():
            if r in tabs or r in extra:
                if (t,r,c) in vis: continue
                vis.add((t,r,c)); um = pk.get(t)=={c}
                s+=f'"{r}"->"{t}"[{"arrowhead=tee" if um else ""}];'
    return dot(s+'}')
DEST={'pessoa':('nome','celular','telefone','email','cep'),'produto':('descricao','tipo','preco_venda','preco_custo','duracao_min','estoque_atual'),'grupo':('descricao',),'categoria':('descricao',),'usuario':('login','nivel'),
'veiculo':('placa','modelo','cor'),'categoria_veiculo':('descricao','fator_preco','fator_consumo','fator_tempo'),'produto_categoria_veiculo':('preco_venda','duracao_min'),'cliente_veiculo':('desde','ate'),'checkin':('origem','placa_lida','confianca','quilometragem','avarias'),
'ficha_tecnica':('versao','rendimento','custo_total'),'ficha_tecnica_item':('quantidade','fator_perda'),'producao':('data_producao','rendimento_real','custo_total'),'combo_item':('etapa','valor_adicional'),'movimento_estoque':('tipo','origem','quantidade'),
'venda':('status','etapa','prometida_para','taxa_leva_traz'),'venda_item':('quantidade','preco_unitario','duracao_min'),'caixa':('status','valor_inicial'),'caixa_movimento':('tipo','valor'),'titulo':('tipo','status','data_vencimento','valor_bruto'),'meio_pagamento':('descricao','prazo_recebimento','taxa'),'conta_corrente':('descricao','conta_caixa'),
'nota_fiscal':('chave_acesso','numero_nota'),'nota_fiscal_item':('quantidade_recebida','custo_unitario'),'fornecedor_produto':('codigo_fornecedor','qtde_embalagem'),'nfe_importacao':('chave_acesso','status'),'agendamento':('inicio','fim','status','leva_traz'),'agendamento_item':('preco_unitario',),'horario_funcionamento':('dia','abre','fecha'),
'corrida':('tipo','status','distancia_km','taxa','tentativas','repasse'),'entregador':('valor_corrida',),'box':('nome',),'cidade':('nome',)}
# ---------- casos de uso
def ucd(atores_e,atores_d,ovais,ligE,ligD,ocultos=(),inc=(),titulo='',gen=False):
    n=len(ovais); passo=46; alt=n*passo+58; W=720; ox=300 if ocultos else 360
    s=f'<svg viewBox="0 0 {W} {alt}" class="ucd"><rect x="130" y="8" width="460" height="{alt-16}" rx="10" fill="#fff" stroke="#84939a"/><text x="360" y="30" text-anchor="middle" font-weight="700" font-size="13">{titulo}</text>'
    y=lambda i:62+i*passo
    def ator(x,yy,nome): return f'<g stroke="#17252a" stroke-width="1.6" fill="none"><circle cx="{x}" cy="{yy-26}" r="8"/><path d="M{x} {yy-18}v22M{x-13} {yy-10}h26M{x} {yy+4}l-11 16M{x} {yy+4}l11 16"/></g><text x="{x}" y="{yy+36}" text-anchor="middle" font-size="12" font-weight="600">{nome}</text>'
    pos={}
    for lado,(ats,x) in {'e':(atores_e,60),'d':(atores_d,660)}.items():
        for k,a in enumerate(ats): pos[a]=(x,int(alt*(k+1)/(len(ats)+1)))
    for a,l in ligE.items():
        for i in l: s+=f'<line x1="{pos[a][0]+18}" y1="{pos[a][1]-6}" x2="{ox-112}" y2="{y(i)}" stroke="#84939a"/>'
    for a,l in ligD.items():
        for i in l: s+=f'<line x1="{pos[a][0]-18}" y1="{pos[a][1]-6}" x2="{ox+112}" y2="{y(i)}" stroke="#84939a"/>'
    oy={}
    for k,(nome) in enumerate(ocultos): oy[k]=int(62+(n-1)*passo*(k+1)/(len(ocultos)+1))
    for i,k in inc: s+=f'<line x1="{ox+110}" y1="{y(i)}" x2="452" y2="{oy[k]}" stroke="#0b5c85" stroke-dasharray="4 3"/>'
    for i,(uid,nome) in enumerate(ovais): s+=f'<ellipse cx="{ox}" cy="{y(i)}" rx="114" ry="19" fill="#dcebf3" stroke="#0b5c85"/><text x="{ox}" y="{y(i)+4}" text-anchor="middle" font-size="10.5">{uid} {nome}</text>'
    for k,nome in enumerate(ocultos):
        a,b=nome; s+=f'<ellipse cx="516" cy="{oy[k]}" rx="66" ry="24" fill="#fdf0d0" stroke="#6b4700" stroke-dasharray="4 3"/><text x="516" y="{oy[k]-2}" text-anchor="middle" font-size="10">{a}</text><text x="516" y="{oy[k]+11}" text-anchor="middle" font-size="10">{b}</text>'
    for a,(x,yy) in pos.items(): s+=ator(x,yy,a)
    return s+'</svg>'
nm={u['id']:u['nome'] for u in UC}
def ov(ids,ab={}): return [(i,e(ab.get(i,nm[i]))) for i in ids]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'texto.py')).read())
# ---------- montagem
def linhatoc(n,num,t):
    return f'<li class="n{n}"><a href="#s{num.replace(".","-").replace(" ","")}"><span class="t">{num} &nbsp;{e(t)}</span><span class="pt"></span><span class="pg">{pag.get(num,"")}</span></a></li>'
css=open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'ers.css')).read()
svg=open(PJ+'icone.svg').read()
capa=f'''<section class="capa"><div class="faixa"><img src="icone.svg" alt=""><b>LavaRapidoMRP</b></div>
<div class="tit"><p class="doc">Especificação de Requisitos de Software</p><h1>LavaRapidoMRP</h1><p class="sub">Sistema de gestão para lava-rápido e estética automotiva</p></div>
<dl><div><dt>Versão do documento</dt><dd>1.3</dd></div><div><dt>Data</dt><dd>27 de dezembro de 2026</dd></div><div><dt>Responsável</dt><dd>SoRRiSoJa</dd></div><div><dt>Modelo</dt><dd>ERS do CashFood, versão 2.3</dd></div></dl></section>'''
sumario='<section class="sumario"><h2 class="semnum">Sumário</h2><ol>'+''.join(linhatoc(*t) for t in toc if t[0]<=3)+'</ol></section>'
doc=f'<!DOCTYPE html><html lang="pt-BR"><head><meta charset="utf-8"><title>LavaRapidoMRP: Especificação de Requisitos de Software, versão 1.3</title><style>{css}</style></head><body>{capa}{HIST}{sumario}{"".join(corpo)}</body></html>'
open(O+'site/ers.html','w').write(doc); json.dump(toc,open(O+'toc.json','w'))
print(len(doc),'bytes',nfig[0],'figuras',ntab[0],'tabelas',len(UC),'UC')
