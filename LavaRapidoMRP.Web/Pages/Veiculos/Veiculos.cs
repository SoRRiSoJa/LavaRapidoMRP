using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LavaRapidoMRP.Web.Pages;

public sealed class VeiculosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public bool Inativos { get; set; }
    public Pagina<VeiculoResumo> Lista { get; private set; } = null!;

    public async Task OnGetAsync(int pagina, CancellationToken ct) => Lista = await Api.VeiculosAsync(Busca, null, Inativos, Math.Max(pagina, 1), 50, ct);
}

public sealed class VeiculoModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    public VeiculoDto Dados { get; private set; } = null!;

    private string Aqui => $"/Veiculos/{Id}";

    public async Task OnGetAsync(CancellationToken ct) => Dados = await Api.VeiculoAsync(Id, ct);

    public async Task<IActionResult> OnPostVincularAsync(long? clienteId, CancellationToken ct)
    {
        if (clienteId is not { } c) { TempData["Erro"] = "Escolha o cliente na lista."; return Redirect(Aqui); }
        return Concluir(await Tentar(Api.VincularVeiculoAsync(Id, c, ct)), "Cliente ligado a este veículo.", Aqui);
    }

    public async Task<IActionResult> OnPostDesvincularAsync(long clienteId, CancellationToken ct) => Concluir(await Tentar(Api.DesvincularVeiculoAsync(Id, clienteId, ct)), "Ligação encerrada. As visitas anteriores continuam no histórico.", Aqui);
    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) => Concluir(await Tentar(Api.AlterarAtivoAsync(Cadastro.VEICULO, id, ativo, ct)), ativo ? "Veículo reativado." : "Veículo inativado.", Aqui);
}

public sealed class VeiculoEditarModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    [BindProperty(SupportsGet = true)] public long? Cliente { get; set; }
    [BindProperty] public VeiculoDados Dados { get; set; } = new();
    public string? NomeCliente { get; private set; }
    public List<SelectListItem> Categorias { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (Id is { } id)
        {
            var v = (await Api.VeiculoAsync(id, ct)).Veiculo;
            Dados = new() { Placa = v.Placa, Marca = v.Marca, Modelo = v.Modelo, Cor = v.Cor, Ano = v.Ano, CategoriaId = v.CategoriaId, Observacao = v.Observacao };
        }
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var id = await Tentar(Api.SalvarAsync(new SalvarVeiculo(Id, Dados, Cliente), ct));
            if (Aceitar(id)) { Avisar("Veículo salvo."); return Redirect(Cliente is { } c ? $"/Pessoas/clientes/Editar/{c}" : $"/Veiculos/{id.Valor}"); }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Categorias = Opcoes((await Api.CategoriasVeiculoAsync(ct)).Where(c => c.Ativo || c.Id == Dados.CategoriaId), c => c.Id, c => c.Descricao);
        if (Cliente is { } id) NomeCliente = (await Api.ParceiroAsync("clientes", id, ct)).Pessoa.Nome;
    }
}
