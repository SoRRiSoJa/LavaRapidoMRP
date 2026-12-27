using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.Financeiro;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LavaRapidoMRP.Web.Pages;

public sealed class TitulosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string Lado { get; set; } = "Pagar";
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public StatusTitulo? Status { get; set; }
    [BindProperty(SupportsGet = true)] public long? Conta { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public TipoTitulo Tipo => Lado.Equals("Receber", StringComparison.OrdinalIgnoreCase) ? TipoTitulo.RECEBER : TipoTitulo.PAGAR;
    public ListaTitulos Lista { get; private set; } = null!;
    public List<SelectListItem> Meios { get; private set; } = [];
    public List<SelectListItem> Contas { get; private set; } = [];

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Lista = await Api.TitulosAsync(Tipo, Status, Conta, Busca, De, Ate, Math.Max(pagina, 1), ct);
        Meios = Opcoes((await Api.MeiosAsync(ct)).Where(m => m.Ativo), m => m.Id, m => m.Descricao);
        Contas = Opcoes(await Api.ContasAsync(ct), c => c.Id, c => c.Descricao);
    }

    private string Volta(string? volta) => Url.IsLocalUrl(volta) ? volta : $"/Financeiro/{Lado}";

    public async Task<IActionResult> OnPostLancarAsync(LancarTitulo dados, string? volta, CancellationToken ct) =>
        Concluir(await Tentar(Api.LancarTituloAsync(dados with { Tipo = Tipo, Parcelas = Math.Max(dados.Parcelas, 1) }, ct)), "Lançamento gravado.", Volta(volta));

    public async Task<IActionResult> OnPostQuitarAsync(QuitarTitulo dados, string? volta, CancellationToken ct) =>
        Concluir(await Tentar(Api.QuitarTituloAsync(dados.Id, dados, ct)), Tipo == TipoTitulo.PAGAR ? "Pagamento registrado." : "Recebimento registrado.", Volta(volta));

    public async Task<IActionResult> OnPostCancelarAsync(long id, string? volta, CancellationToken ct) =>
        Concluir(await Tentar(Api.CancelarTituloAsync(id, ct)), "Lançamento cancelado.", Volta(volta));
}

public sealed class ContasModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public SalvarContaCorrente Dados { get; set; } = null!;
    public IReadOnlyList<ContaCorrenteDto> Lista { get; private set; } = [];
    public List<SelectListItem> Bancos { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        await CarregarAsync(ct);
        Dados = Lista.FirstOrDefault(c => c.Id == id) is { } c ? new(c.Id, c.Descricao, c.Agencia, c.Conta, c.BancoId, c.ContaCaixa, c.SaldoInicial) : new(null, "", null, null, null, false, 0);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAsync(Dados, ct)))) { Avisar("Conta salva."); return Redirect("/Financeiro/Contas"); }
        await CarregarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Tentar(Api.AlterarAtivoAsync(Cadastro.CONTA_CORRENTE, id, ativo, ct)), ativo ? "Conta reativada." : "Conta inativada.", "/Financeiro/Contas");

    private async Task CarregarAsync(CancellationToken ct)
    {
        Lista = await Api.ContasAsync(ct);
        Bancos = Opcoes(await Api.BancosAsync(ct), b => b.Id, b => b.Nome);
    }
}

public sealed class MeiosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public SalvarMeioPagamento Dados { get; set; } = null!;
    public IReadOnlyList<MeioPagamentoDto> Lista { get; private set; } = [];
    public List<SelectListItem> Contas { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        await CarregarAsync(ct);
        Dados = Lista.FirstOrDefault(m => m.Id == id) is { } m ? new(m.Id, m.Descricao, m.Tipo, m.PrazoRecebimento, m.MaxParcelas, m.Taxa, m.ContaCorrenteId) : new(null, "", TipoMeioPagamento.CARTAO_CREDITO, 30, 1, 0, 0);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAsync(Dados, ct)))) { Avisar("Forma de pagamento salva."); return Redirect("/Financeiro/Meios"); }
        await CarregarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Tentar(Api.AlterarAtivoAsync(Cadastro.MEIO_PAGAMENTO, id, ativo, ct)), ativo ? "Forma reativada." : "Forma inativada.", "/Financeiro/Meios");

    private async Task CarregarAsync(CancellationToken ct)
    {
        Lista = await Api.MeiosAsync(ct);
        Contas = Opcoes((await Api.ContasAsync(ct)).Where(c => c.Ativo), c => c.Id, c => c.Descricao);
    }
}
