using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.Estoque;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Cadastros;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LavaRapidoMRP.Web.Pages;

public sealed class ProdutosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public TipoProduto? Tipo { get; set; }
    [BindProperty(SupportsGet = true)] public long? Grupo { get; set; }
    [BindProperty(SupportsGet = true)] public bool Inativos { get; set; }
    public Pagina<ProdutoResumo> Lista { get; private set; } = null!;
    public List<SelectListItem> Grupos { get; private set; } = [];

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Lista = await Api.ProdutosAsync(Busca, Tipo is { } t ? [t] : null, Grupo, Inativos, false, Math.Max(pagina, 1), 50, ct);
        Grupos = Opcoes(await Api.GruposAsync(ct), g => g.Id, g => g.Descricao);
    }
}

public sealed class ProdutoEditarModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    [BindProperty] public ProdutoDados Dados { get; set; } = new();
    /// <summary>Preço e tempo próprios por tipo de veículo; em branco, valem os fatores.</summary>
    [BindProperty] public List<ExcecaoForm> Excecoes { get; set; } = [];
    public IReadOnlyList<CategoriaVeiculoDto> Categorias { get; private set; } = [];
    public List<SelectListItem> Grupos { get; private set; } = [];

    public sealed class ExcecaoForm
    {
        public long CategoriaId { get; set; }
        public decimal? PrecoVenda { get; set; }
        public int? DuracaoMin { get; set; }
        public long? FichaId { get; set; }
    }

    /// <summary>Fichas com nome já preenchidas, para escolher por tipo de veículo.</summary>
    public IReadOnlyList<FichaResumo> Fichas { get; private set; } = [];
    public IReadOnlyList<CustoPorTipo> Custos { get; private set; } = [];

    public async Task OnGetAsync(TipoProduto? tipo, CancellationToken ct)
    {
        Dados = Id is null ? new ProdutoDados { Tipo = tipo ?? TipoProduto.INSUMO, UnidadeMedida = UnidadeMedida.UN } : await Api.ProdutoAsync(Id.Value, ct);
        Excecoes = [.. Dados.Excecoes.Select(e => new ExcecaoForm { CategoriaId = e.CategoriaId, PrecoVenda = e.PrecoVenda, DuracaoMin = e.DuracaoMin, FichaId = e.FichaId })];
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            Dados.Excecoes = [.. Excecoes.Where(e => e.PrecoVenda is not null || e.DuracaoMin is not null || e.FichaId is not null).Select(e => new ExcecaoCategoria(e.CategoriaId, e.PrecoVenda, e.DuracaoMin, e.FichaId))];
            var salvo = await Tentar(Id is { } id ? Api.AlterarProdutoAsync(id, Dados, ct) : Api.CriarProdutoAsync(Dados, ct));
            if (Aceitar(salvo))
            {
                Avisar($"{Dados.Descricao} salvo.");
                // Produto novo que precisa de composição segue direto para ela.
                var lista = Dados.Tipo is TipoProduto.SERVICO or TipoProduto.COMBO ? "/Servicos" : "/Produtos";
                return Redirect(Id is not null ? Dados.Tipo == TipoProduto.SERVICO && Dados.Ativo ? $"/Produtos/Editar/{Id}" : lista : Dados.Tipo switch
                {
                    TipoProduto.PRE_PREPARO or TipoProduto.SERVICO => $"/Servicos/Ficha/{salvo.Valor}",
                    TipoProduto.COMBO => $"/Servicos/Combo/{salvo.Valor}",
                    _ => lista
                });
            }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Grupos = Opcoes(await Api.GruposAsync(ct), g => g.Id, g => $"{g.Categoria}: {g.Descricao}");
        Categorias = [.. (await Api.CategoriasVeiculoAsync(ct)).Where(c => c.Ativo)];
        if (Dados.Tipo != TipoProduto.SERVICO) return;
        Fichas = [.. (await Api.FichasAsync(null, TipoProduto.FICHA, ct)).Where(f => f.Itens > 0)];
        // Só o que já está gravado tem custo; a tela avisa para salvar antes de conferir.
        if (Id is { } id) Custos = await OuNulo(Api.CustosPorTipoAsync(id, ct)) ?? [];
    }
}

/// <summary>Tabela de preços e tempos, com o valor de cada tipo de veículo.</summary>
public sealed class TabelaPrecosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Tipo { get; set; }
    public IReadOnlyList<CategoriaVeiculoDto> Categorias { get; private set; } = [];
    public IReadOnlyList<ItemCatalogo> Itens { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Categorias = [.. (await Api.CategoriasVeiculoAsync(ct)).Where(c => c.Ativo)];
        Tipo ??= (Categorias.FirstOrDefault(c => c.FatorPreco == 1) ?? Categorias.FirstOrDefault())?.Id;
        Itens = [.. (await Api.CatalogoAsync(Tipo, ct)).Where(i => i.Tipo is TipoProduto.SERVICO or TipoProduto.COMBO)];
    }
}

public sealed class FichasModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public TipoProduto? Tipo { get; set; }
    public IReadOnlyList<FichaResumo> Lista { get; private set; } = [];
    public decimal InsumosAlvo { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Lista = await Api.FichasAsync(Busca, Tipo, ct);
        InsumosAlvo = (await Api.ParametrosAsync(ct)).InsumosAlvo;
    }

    public async Task<IActionResult> OnPostCriarAsync(string? nome, long? copiarDe, CancellationToken ct)
    {
        var criada = await Tentar(Api.CriarFichaAsync(new CriarFicha(nome ?? "", copiarDe), ct));
        return Concluir(criada, "Ficha criada.", criada.Sucesso ? $"/Servicos/Ficha/{criada.Valor}" : "/Servicos/Fichas");
    }
}

public sealed class FichaModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    [BindProperty] public decimal Rendimento { get; set; }
    [BindProperty] public int? TempoPreparo { get; set; }
    [BindProperty] public string? ModoPreparo { get; set; }
    [BindProperty] public List<FichaItemEntrada> Itens { get; set; } = [];
    public ProdutoDados Produto { get; private set; } = null!;
    public FichaDto? Vigente { get; private set; }
    public IReadOnlyList<ProdutoResumo> Componentes { get; private set; } = [];
    public decimal InsumosAlvo { get; private set; }
    public decimal CustoHora { get; private set; }
    [BindProperty] public string? Nome { get; set; }
    public string? UsadaEm { get; private set; }
    public bool ComNome => Produto.Tipo == TipoProduto.FICHA;

    public async Task OnGetAsync(CancellationToken ct)
    {
        await CarregarAsync(ct);
        Nome = Produto.Descricao;
        Rendimento = Vigente?.Rendimento ?? 1;
        (TempoPreparo, ModoPreparo) = (Vigente?.TempoPreparo, Vigente?.ModoPreparo);
        Itens = Vigente?.Itens.Select(i => new FichaItemEntrada(i.ProdutoId, i.Quantidade, i.UnidadeMedida, i.FatorPerda)).ToList() ?? [];
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarFichaAsync(Id, new SalvarFicha(Id, Rendimento, TempoPreparo, ModoPreparo, Itens), ct))))
        {
            Avisar("Nova versão da ficha salva.");
            return Redirect($"/Servicos/Ficha/{Id}");
        }
        await CarregarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostRenomearAsync(CancellationToken ct) => Concluir(await Tentar(Api.RenomearFichaAsync(Id, new RenomearFicha(Id, Nome ?? ""), ct)), "Nome alterado.", $"/Servicos/Ficha/{Id}");

    public async Task<IActionResult> OnPostExcluirAsync(CancellationToken ct)
    {
        var r = await Tentar(Api.ExcluirFichaAsync(Id, ct));
        return Concluir(r, "Ficha excluída.", r.Sucesso ? "/Servicos/Fichas" : $"/Servicos/Ficha/{Id}");
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Produto = await Api.ProdutoAsync(Id, ct);
        Vigente = await OuNulo(Api.FichaAsync(Id, ct));
        Componentes = [.. (await Api.TodosProdutosAsync([TipoProduto.FICHA, TipoProduto.PRE_PREPARO, TipoProduto.INSUMO, TipoProduto.MERCADORIA, TipoProduto.SERVICO], ct)).Where(p => p.Id != Id && (p.Tipo != TipoProduto.FICHA || p.TemComposicao))
            .OrderBy(p => p.Tipo switch { TipoProduto.FICHA => 0, TipoProduto.PRE_PREPARO => 1, TipoProduto.INSUMO => 2, TipoProduto.MERCADORIA => 3, _ => 4 })];
        if (ComNome) UsadaEm = (await Api.FichasAsync(null, TipoProduto.FICHA, ct)).FirstOrDefault(f => f.ProdutoId == Id)?.UsadaEm;
        var casa = await Api.ParametrosAsync(ct);
        (InsumosAlvo, CustoHora) = (casa.InsumosAlvo, casa.CustoHora);
    }
}

public sealed class ProducaoModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public RegistrarProducao Dados { get; set; } = null!;
    public IReadOnlyList<FichaResumo> Preparos { get; private set; } = [];
    public Pagina<ProducaoDto> Lista { get; private set; } = null!;

    public Task OnGetAsync(int pagina, long? produto, CancellationToken ct)
    {
        Dados = new RegistrarProducao(produto ?? 0, 0, 0, Formatos.Hoje, null, null, Guid.NewGuid());
        return CarregarAsync(pagina, ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.ProduzirAsync(Dados, ct))))
        {
            Avisar("Produção registrada. Os insumos saíram do estoque e a solução entrou.");
            return Redirect("/Servicos/Producao");
        }
        await CarregarAsync(1, ct);
        return Page();
    }

    private async Task CarregarAsync(int pagina, CancellationToken ct)
    {
        Preparos = [.. (await Api.FichasAsync(null, TipoProduto.PRE_PREPARO, ct)).Where(f => f.Versao is not null)];
        Lista = await Api.ProducoesAsync(Math.Max(pagina, 1), ct);
    }
}

public sealed class CombosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public IReadOnlyList<ProdutoResumo> Lista { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) => Lista = await Api.TodosProdutosAsync([TipoProduto.COMBO], ct);
}

public sealed class ComboModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    [BindProperty] public List<ComboItemEntrada> Itens { get; set; } = [];
    public ProdutoDados Produto { get; private set; } = null!;
    public IReadOnlyList<ProdutoResumo> Opcoes_ { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        await CarregarAsync(ct);
        var combo = await OuNulo(Api.ComboAsync(Id, ct));
        Itens = combo?.Itens.Select(i => new ComboItemEntrada(i.Etapa, i.EtapaDescricao, i.ProdutoId, i.Quantidade, i.ValorAdicional)).ToList() ?? [];
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarComboAsync(Id, new SalvarCombo(Id, Itens), ct))))
        {
            Avisar("Combo salvo.");
            return Redirect("/Servicos/Combos");
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Produto = await Api.ProdutoAsync(Id, ct);
        Opcoes_ = await Api.TodosProdutosAsync([TipoProduto.SERVICO, TipoProduto.MERCADORIA], ct);
    }
}

public sealed class EstoqueModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public bool Baixo { get; set; }
    public Pagina<ProdutoResumo> Lista { get; private set; } = null!;

    public async Task OnGetAsync(int pagina, CancellationToken ct) =>
        Lista = await Api.ProdutosAsync(Busca, [TipoProduto.INSUMO, TipoProduto.MERCADORIA, TipoProduto.PRE_PREPARO], null, false, Baixo, Math.Max(pagina, 1), 50, ct);

    public async Task<IActionResult> OnPostAjustarAsync(long produtoId, decimal? novoSaldo, string? motivo, string? volta, CancellationToken ct)
    {
        var destino = Url.IsLocalUrl(volta) ? volta : "/Estoque";
        if (novoSaldo is null) { TempData["Erro"] = "Informe a quantidade contada."; return LocalRedirect(destino); }
        return Concluir(await Tentar(Api.AjustarEstoqueAsync(new AjustarEstoque(produtoId, novoSaldo.Value, motivo ?? ""), ct)), "Saldo ajustado.", destino);
    }
}

public sealed class MovimentosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Produto { get; set; }
    [BindProperty(SupportsGet = true)] public OrigemMovimento? Origem { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public Pagina<MovimentoDto> Lista { get; private set; } = null!;
    public List<SelectListItem> Produtos { get; private set; } = [];

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Lista = await Api.MovimentosAsync(Produto, Origem, De, Ate, Math.Max(pagina, 1), ct);
        Produtos = Opcoes(await Api.TodosProdutosAsync([TipoProduto.INSUMO, TipoProduto.MERCADORIA, TipoProduto.PRE_PREPARO], ct), p => p.Id, p => p.Descricao);
    }
}
