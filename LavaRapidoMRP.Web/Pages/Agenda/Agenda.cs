using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LavaRapidoMRP.Web.Pages;

public sealed class AgendaModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public DateOnly? Dia { get; set; }
    public DateOnly Escolhido => Dia ?? Formatos.Hoje;
    /// <summary>A semana mostrada começa na segunda-feira do dia escolhido.</summary>
    public DateOnly Segunda => Escolhido.AddDays(-(((int)Escolhido.DayOfWeek + 6) % 7));
    public AgendaDto Dados { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct) => Dados = await Api.AgendaAsync(Segunda, Segunda.AddDays(6), ct);
}

public sealed class NovoAgendamentoModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public DateOnly? Dia { get; set; }
    [BindProperty] public QuemForm Quem { get; set; } = new();
    [BindProperty] public LevaTrazForm Leva { get; set; } = new();
    [BindProperty] public DateTime? Inicio { get; set; }
    [BindProperty] public bool Encaixe { get; set; }
    [BindProperty] public TimeOnly? Hora { get; set; }
    [BindProperty] public string? Itens { get; set; }
    [BindProperty] public string? Observacao { get; set; }
    [BindProperty] public Guid Chave { get; set; } = Guid.NewGuid();
    public List<SelectListItem> Categorias { get; private set; } = [];

    /// <summary>Chamado a partir do cadastro do cliente ou da busca do cliente sumido.</summary>
    public async Task OnGetAsync(long? cliente, CancellationToken ct)
    {
        Dia ??= Formatos.Hoje;
        if (cliente is { } id && await OuNulo(Api.ParceiroAsync("clientes", id, ct)) is { } c) (Quem.ClienteId, Quem.ClienteNome) = (c.Id, c.Pessoa.Nome);
        await CarregarAsync(ct);
    }

    /// <summary>Horários que cabem o serviço escolhido, com o preço do leva e traz para aquele dia.</summary>
    public async Task<IActionResult> OnPostHorariosAsync(CancellationToken ct)
    {
        var itens = Escolhidos.Ler(Itens);
        if (Dia is not { } dia || Quem.CategoriaId == 0 || itens.Count == 0) return new JsonResult(new { erro = "Escolha o tipo de veículo, o serviço e o dia." });
        var r = await Tentar(Api.HorariosAsync(new BuscarHorarios(dia, Quem.CategoriaId, itens, Quem.ClienteId, Leva.Pedido), ct));
        return new JsonResult(r.Sucesso ? r.Valor : new { erro = r.Erro!.Mensagem });
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (Encaixe && Dia is { } d && Hora is { } h) Inicio = d.ToDateTime(h);
        if (Inicio is null) ModelState.AddModelError("", Encaixe ? "Informe o dia e a hora do encaixe." : "Escolha um horário.");
        if (ModelState.IsValid)
        {
            var id = await Tentar(Api.AgendarAsync(new CriarAgendamento(Quem.Atendido(true), Inicio!.Value, Escolhidos.Ler(Itens), Leva.Pedido, Observacao, Encaixe, Chave), ct));
            if (Aceitar(id)) { Avisar("Horário marcado."); return Redirect($"/Agenda/Ver/{id.Valor}"); }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct) => Categorias = Opcoes((await Api.CategoriasVeiculoAsync(ct)).Where(c => c.Ativo), c => c.Id, c => c.Descricao);
}

public sealed class AgendamentoModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    public AgendamentoDto Dados { get; private set; } = null!;
    public string Loja { get; private set; } = "";

    private string Aqui => $"/Agenda/Ver/{Id}";

    public async Task OnGetAsync(CancellationToken ct)
    {
        Dados = await Api.AgendamentoAsync(Id, ct);
        Loja = (await Api.ParametrosAsync(ct)).NomeFantasia;
    }

    public async Task<IActionResult> OnPostConfirmarAsync(CancellationToken ct) => Concluir(await Tentar(Api.ConfirmarAgendamentoAsync(Id, ct)), "Agendamento confirmado.", Aqui);
    public async Task<IActionResult> OnPostRemarcarAsync(DateTime inicio, bool encaixe, CancellationToken ct) => Concluir(await Tentar(Api.RemarcarAsync(Id, new RemarcarAgendamento(Id, inicio, encaixe), ct)), "Horário alterado.", Aqui);
    public async Task<IActionResult> OnPostCancelarAsync(string? motivo, CancellationToken ct) => Concluir(await Tentar(Api.CancelarAgendamentoAsync(Id, new CancelarAgendamento(Id, motivo), ct)), "Agendamento cancelado.", Aqui);
    public async Task<IActionResult> OnPostFaltaAsync(CancellationToken ct) => Concluir(await Tentar(Api.RegistrarFaltaAsync(Id, ct)), "Falta registrada.", Aqui);
}
