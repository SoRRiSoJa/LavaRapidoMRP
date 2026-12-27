using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Cadastros;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LavaRapidoMRP.Web.Pages;

public sealed class GaragemModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public GaragemDto Dados { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct) => Dados = await Api.GaragemAsync(ct);
}

/// <summary>RF_F9: a entrada do carro. Primeiro a placa (foto ou digitada), depois quem é e o que vai fazer.</summary>
public sealed class CheckInModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    /// <summary>Abaixo disso a tela pede para conferir a placa com mais atenção.</summary>
    public const decimal LeituraSegura = 85;

    [BindProperty(SupportsGet = true, Name = "placa")] public string? PlacaBuscada { get; set; }
    /// <summary>Preenchidas quando a placa veio da câmera.</summary>
    [BindProperty(SupportsGet = true)] public string? Lida { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? Confianca { get; set; }
    [BindProperty(SupportsGet = true)] public bool SemPlaca { get; set; }
    [BindProperty(SupportsGet = true)] public long? Agendamento { get; set; }

    [BindProperty] public QuemForm Quem { get; set; } = new();
    [BindProperty] public int? Quilometragem { get; set; }
    [BindProperty] public string? Avarias { get; set; }
    [BindProperty] public string? Observacao { get; set; }
    [BindProperty] public string? Itens { get; set; }
    [BindProperty] public Guid Chave { get; set; } = Guid.NewGuid();

    public IdentificacaoPlaca? Identificacao { get; private set; }
    public AgendamentoDto? Agendado { get; private set; }
    public IReadOnlyList<AgendamentoResumo> Esperados { get; private set; } = [];
    public List<SelectListItem> Categorias { get; private set; } = [];
    public bool Lendo => Identificacao is null && Agendado is null && !SemPlaca;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(PlacaBuscada) && !Placa.Valida(PlacaBuscada))
        {
            TempData["Erro"] = $"\"{PlacaBuscada}\" não é uma placa. Use três letras e quatro caracteres, como ABC1D23 ou ABC-1234.";
            return Redirect("/Garagem/Entrada");
        }
        await CarregarAsync(ct);
        if (Identificacao?.Clientes is { Count: 1 } unico) (Quem.ClienteId, Quem.ClienteNome) = (unico[0].Id, unico[0].Nome);
        return Page();
    }

    public async Task<IActionResult> OnPostLerAsync(IFormFile? foto, CancellationToken ct)
    {
        if (foto is not { Length: > 0 and <= LerPlacaValidator.TamanhoMaximo }) { TempData["Erro"] = "A foto não chegou ou passou de 8 MB. Tire outra ou digite a placa."; return Redirect("/Garagem/Entrada"); }
        var r = await Tentar(Api.LerPlacaAsync(Arquivo(foto), ct));
        return r.Sucesso
            ? Redirect(Consulta.Montar("/Garagem/Entrada", ("placa", r.Valor.Placa), ("lida", r.Valor.Placa), ("confianca", r.Valor.Leitura?.Confianca)))
            : Concluir(r, "", "/Garagem/Entrada");
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var origem = Lida is not null ? OrigemCheckIn.CAMERA : Quem.VeiculoId is null && Placa.Normalizar(Quem.Placa) is null ? OrigemCheckIn.CADASTRO : OrigemCheckIn.DIGITADA;
            var entrada = new DadosEntrada(origem, Lida, Confianca, Quilometragem, Avarias);
            var itens = Escolhidos.Ler(Itens);
            var venda = await Tentar(Api.FazerCheckInAsync(Agendamento is { } id
                ? new FazerCheckIn(entrada, null, id, itens.Count > 0 ? itens : null, Observacao, Chave)
                : new FazerCheckIn(entrada, Quem.Atendido(true), null, itens, Observacao, Chave), ct));
            if (Aceitar(venda)) { Avisar("Entrada registrada."); return Redirect($"/Garagem/Atendimento/{venda.Valor}"); }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Categorias = Opcoes((await Api.CategoriasVeiculoAsync(ct)).Where(c => c.Ativo), c => c.Id, c => c.Descricao);
        if (Agendamento is { } id) { Agendado = await Api.AgendamentoAsync(id, ct); return; }
        if (!string.IsNullOrWhiteSpace(PlacaBuscada))
        {
            Identificacao = await Api.IdentificarPlacaAsync(Placa.Normalizar(PlacaBuscada)!, ct);
            Quem.Placa ??= Identificacao.Placa;
            if (Identificacao.Veiculo is { } v) (Quem.VeiculoId, Quem.CategoriaId) = (v.Id, v.CategoriaId);
        }
        if (Lendo) Esperados = [.. (await Api.AgendaAsync(Formatos.Hoje, Formatos.Hoje, ct)).Agendamentos.Where(a => a.Status is StatusAgendamento.AGENDADO or StatusAgendamento.CONFIRMADO)];
    }
}

/// <summary>Venda sem carro: só mercadoria, mas sempre com cliente.</summary>
public sealed class BalcaoModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public QuemForm Quem { get; set; } = new();
    [BindProperty] public string? Itens { get; set; }
    [BindProperty] public Guid Chave { get; set; } = Guid.NewGuid();

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid) return Page();
        var venda = await Tentar(Api.AbrirVendaAsync(new AbrirVendaBalcao(Quem.Atendido(false), Escolhidos.Ler(Itens), null, Chave), ct));
        return Aceitar(venda) ? Redirect($"/Garagem/Atendimento/{venda.Valor}?receber=1") : Page();
    }
}

public sealed class AtendimentoModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    [BindProperty(SupportsGet = true)] public bool Receber { get; set; }
    public VendaDto Venda { get; private set; } = null!;
    public IReadOnlyList<MeioPagamentoDto> Meios { get; private set; } = [];
    public IReadOnlyList<BoxDto> BoxesLivres { get; private set; } = [];
    public bool CaixaAberto { get; private set; }
    public string Loja { get; private set; } = "";
    /// <summary>Copia e cola do saldo, para a cobrança de quem levou o carro sem pagar.</summary>
    public PixCobranca? Pix { get; private set; }

    private string Aqui => $"/Garagem/Atendimento/{Id}";

    public async Task OnGetAsync(CancellationToken ct)
    {
        Venda = await Api.VendaAsync(Id, ct);
        if (Venda.Venda.Status != StatusVenda.ABERTA) return;
        var garagem = await Api.GaragemAsync(ct);
        var ocupados = garagem.Atendimentos.Where(a => a.Etapa == EtapaServico.LAVANDO).Select(a => a.BoxId).ToHashSet();
        BoxesLivres = [.. garagem.Boxes.Where(b => b.Ativo && !ocupados.Contains(b.Id))];
        CaixaAberto = garagem.CaixaAberto;
        Meios = [.. (await Api.MeiosAsync(ct)).Where(m => m.Ativo)];
        var casa = await Api.ParametrosAsync(ct);
        Loja = casa.NomeFantasia;
        if (casa.PixChave is not null && Venda.Venda.Etapa == EtapaServico.ENTREGUE && Venda.Saldo > 0) Pix = await Api.PixAsync(Id, null, ct);
    }

    /// <summary>O quadro do Pix dentro do recebimento, no valor que está sendo cobrado.</summary>
    public async Task<IActionResult> OnGetPixAsync(decimal? valor, CancellationToken ct)
    {
        var pix = await Tentar(Api.PixAsync(Id, valor, ct));
        if (!pix.Sucesso) return Partial("_Pix", new PixVista(null, null, null, null, pix.Erro!.Mensagem));
        return Partial("_Pix", PixVista.De(await Api.VendaAsync(Id, ct), await Api.ParametrosAsync(ct), pix.Valor));
    }

    public async Task<IActionResult> OnPostIniciarAsync(long boxId, CancellationToken ct) => Concluir(await Tentar(Api.IniciarServicoAsync(Id, new IniciarServico(Id, boxId), ct)), "Serviço iniciado.", Aqui);
    public async Task<IActionResult> OnPostConcluirAsync(CancellationToken ct) => Concluir(await Tentar(Api.ConcluirServicoAsync(Id, ct)), "Carro pronto.", Aqui);
    public async Task<IActionResult> OnPostVoltarAsync(CancellationToken ct) => Concluir(await Tentar(Api.VoltarEtapaAsync(Id, ct)), "Etapa desfeita.", Aqui);

    public async Task<IActionResult> OnPostEntregarAsync(CancellationToken ct)
    {
        var r = await Tentar(Api.EntregarVeiculoAsync(Id, ct));
        return Concluir(r, "Carro entregue.", r.Sucesso ? "/Garagem" : Aqui);
    }

    public async Task<IActionResult> OnPostLancarAsync(string? itens, Guid chave, CancellationToken ct) =>
        Concluir(await Tentar(Api.LancarItensAsync(Id, new LancarItens(Id, Escolhidos.Ler(itens), chave), ct)), "Lançado.", Aqui);

    public async Task<IActionResult> OnPostQuantidadeAsync(long itemId, decimal quantidade, CancellationToken ct) => quantidade <= 0
        ? await OnPostCancelarItemAsync(itemId, ct)
        : Concluir(await Tentar(Api.AlterarQuantidadeAsync(Id, itemId, quantidade, ct)), "Quantidade alterada.", Aqui);

    public async Task<IActionResult> OnPostCancelarItemAsync(long itemId, CancellationToken ct) => Concluir(await Tentar(Api.CancelarItemAsync(Id, itemId, ct)), "Item cancelado.", Aqui);

    public async Task<IActionResult> OnPostCancelarAsync(string? motivo, CancellationToken ct)
    {
        var r = await Tentar(Api.CancelarVendaAsync(Id, new CancelarVenda(Id, motivo ?? ""), ct));
        return Concluir(r, "Atendimento cancelado.", r.Sucesso ? "/Garagem" : Aqui);
    }

    public async Task<IActionResult> OnPostDevolucaoAsync(LevaTrazForm leva, CancellationToken ct) =>
        Concluir(await Tentar(Api.CombinarDevolucaoAsync(Id, new LevaTrazPedido(ModoLevaTraz.ENTREGAR, leva.DistanciaKm, leva.TaxaCombinada), ct)), "Devolução combinada. Ela aparece em Leva e traz.", Aqui);

    public async Task<IActionResult> OnPostPagarAsync(long meioId, decimal? valor, int parcelas, decimal? entregue, bool entregar, Guid chave, CancellationToken ct)
    {
        var pago = await Tentar(Api.PagarAsync(Id, new RegistrarPagamento(Id, meioId, valor, Math.Max(parcelas, 1), entregue > 0 ? entregue : null, entregar, chave), ct));
        if (!pago.Sucesso) return Concluir(pago, "", Aqui);
        var p = pago.Valor;
        var troco = p.Troco > 0 ? $" Troco: {p.Troco.Moeda()}." : "";
        return Concluir(pago, $"Recebido {p.ValorPago.Moeda()}.{(p.Saldo > 0 ? $" Falta {p.Saldo.Moeda()}." : "")}{troco}", p.Encerrada ? "/Garagem" : Aqui);
    }
}

public sealed class ReciboModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public VendaDto Venda { get; private set; } = null!;
    public ParametrosDto Casa { get; private set; } = null!;
    public PixVista? Pix { get; private set; }
    public string? Zap { get; private set; }

    public async Task OnGetAsync(long id, CancellationToken ct)
    {
        Venda = await Api.VendaAsync(id, ct);
        Casa = await Api.ParametrosAsync(ct);
        if (Venda.Venda.Status == StatusVenda.CANCELADA) return;
        if (Casa.PixChave is not null && Venda.Venda.Status == StatusVenda.ABERTA && Venda.Saldo > 0) Pix = PixVista.De(Venda, Casa, await Api.PixAsync(id, null, ct));
        else Zap = Formatos.WhatsApp(Venda.Venda.Celular, Recibo.Texto(Venda, Casa, null));
    }
}

public sealed class HistoricoModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public StatusVenda? Status { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public Pagina<VendaResumo> Lista { get; private set; } = null!;

    public async Task OnGetAsync(int pagina, CancellationToken ct) => Lista = await Api.VendasAsync(Busca, Status, De, Ate, Math.Max(pagina, 1), ct);
}
