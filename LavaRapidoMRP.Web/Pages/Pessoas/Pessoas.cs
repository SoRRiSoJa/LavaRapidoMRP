using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Application.Seguranca;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Agenda;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.LevaETraz;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LavaRapidoMRP.Web.Pages;

/// <summary>Clientes, fornecedores e motoristas dividem as mesmas telas: na base são papéis de uma pessoa.</summary>
public abstract class PessoasBase(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string Papel { get; set; } = "";
    public string Titulo => Papel switch { "clientes" => "Clientes", "fornecedores" => "Fornecedores", _ => "Motoristas" };
    public string Singular => Papel switch { "clientes" => "cliente", "fornecedores" => "fornecedor", _ => "motorista" };

    public override void OnPageHandlerExecuting(PageHandlerExecutingContext contexto)
    {
        // O atendente só cuida de clientes; a API também recusa.
        if (Papel != "clientes" && !Gerencia) contexto.Result = Forbid();
    }
}

public sealed class PessoasModel(ILavaRapidoMRPApi api) : PessoasBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public bool Inativos { get; set; }
    public Pagina<PessoaResumo> Lista { get; private set; } = null!;

    public async Task OnGetAsync(int pagina, CancellationToken ct) =>
        Lista = await Api.PessoasAsync(Papel, Busca, Inativos, Math.Max(pagina, 1), 50, ct);

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Tentar(Api.AlterarAtivoAsync(Papel switch { "clientes" => Cadastro.CLIENTE, "fornecedores" => Cadastro.FORNECEDOR, _ => Cadastro.ENTREGADOR }, id, ativo, ct)), ativo ? "Cadastro reativado." : "Cadastro inativado.", $"/Pessoas/{Papel}");
}

public sealed class PessoaEditarModel(ILavaRapidoMRPApi api) : PessoasBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    [BindProperty] public PessoaDados Dados { get; set; } = new();
    [BindProperty] public string? Observacao { get; set; }
    [BindProperty] public decimal ValorCorrida { get; set; }
    public List<SelectListItem> Estados { get; private set; } = [];
    public List<SelectListItem> Cidades { get; private set; } = [];
    public IReadOnlyList<VeiculoResumo> Veiculos { get; private set; } = [];
    public IReadOnlyList<VisitaDto> Visitas { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (Id is { } id) { var p = await Api.ParceiroAsync(Papel, id, ct); (Dados, Observacao, ValorCorrida) = (p.Pessoa, p.Observacao, p.ValorCorrida); }
        else if (Papel == "clientes")
        {
            // O cliente costuma ser da mesma cidade da loja.
            var casa = await Api.ParametrosAsync(ct);
            Dados = new() { Uf = casa.Uf, CidadeId = casa.CidadeId };
        }
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var papel = Papel switch { "clientes" => Application.Cadastros.Papel.CLIENTE, "fornecedores" => Application.Cadastros.Papel.FORNECEDOR, _ => Application.Cadastros.Papel.ENTREGADOR };
            var salvo = await Tentar(Api.SalvarAsync(Papel, new SalvarParceiro(papel, Id, Dados, Observacao, ValorCorrida), ct));
            if (Aceitar(salvo))
            {
                Avisar($"{Dados.Nome}: cadastro salvo.");
                // Cliente novo segue para o carro dele.
                return Redirect(Papel == "clientes" && Id is null ? $"/Pessoas/clientes/Editar/{salvo.Valor}" : $"/Pessoas/{Papel}");
            }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Estados = Opcoes(await Api.EstadosAsync(ct), e => e.Uf, e => e.Nome);
        if (Dados.Uf is { Length: 2 } uf) Cidades = Opcoes(await Api.CidadesAsync(uf, ct), c => c.Id, c => c.Nome);
        if (Papel != "clientes" || Id is not { } id) return;
        Veiculos = (await Api.VeiculosAsync(null, id, false, 1, 50, ct)).Itens;
        Visitas = await Api.VisitasClienteAsync(id, ct);
    }
}

public sealed class GruposModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public IReadOnlyList<GrupoDto> Grupos { get; private set; } = [];
    public IReadOnlyList<ItemLista> Categorias { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Grupos = await Api.GruposAsync(ct);
        Categorias = await Api.CategoriasAsync(ct);
    }

    public async Task<IActionResult> OnPostCategoriaAsync(long? id, string? descricao, CancellationToken ct) =>
        Concluir(await Tentar(Api.SalvarAsync(new SalvarCategoria(id, descricao ?? ""), ct)), "Categoria salva.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostGrupoAsync(long? id, string? descricao, long categoriaId, CancellationToken ct) =>
        Concluir(await Tentar(Api.SalvarAsync(new SalvarGrupo(id, descricao ?? "", categoriaId), ct)), "Grupo salvo.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostExcluirCategoriaAsync(long id, CancellationToken ct) => Concluir(await Tentar(Api.ExcluirCategoriaAsync(id, ct)), "Categoria excluída.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostExcluirGrupoAsync(long id, CancellationToken ct) => Concluir(await Tentar(Api.ExcluirGrupoAsync(id, ct)), "Grupo excluído.", "/Cadastros/Grupos");
}

public sealed class BoxesModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public SalvarBox Dados { get; set; } = null!;
    public IReadOnlyList<BoxDto> Lista { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        Lista = await Api.BoxesAsync(ct);
        Dados = Lista.FirstOrDefault(b => b.Id == id) is { } b ? new(b.Id, b.Nome) : new(null, "");
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAsync(Dados, ct)))) { Avisar("Box salvo."); return Redirect("/Administracao/Boxes"); }
        Lista = await Api.BoxesAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Tentar(Api.AlterarAtivoAsync(Cadastro.BOX, id, ativo, ct)), ativo ? "Box reativado." : "Box inativado.", "/Administracao/Boxes");
}

/// <summary>RF_B8: tipos de veículo e quanto cada um muda preço, tempo e gasto de produto.</summary>
public sealed class CategoriasVeiculoModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public SalvarCategoriaVeiculo Dados { get; set; } = null!;
    public IReadOnlyList<CategoriaVeiculoDto> Lista { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        Lista = await Api.CategoriasVeiculoAsync(ct);
        Dados = Lista.FirstOrDefault(c => c.Id == id) is { } c ? new(c.Id, c.Tipo, c.Descricao, c.Ordem, c.FatorPreco, c.FatorConsumo, c.FatorTempo)
            : new(null, TipoVeiculo.CARRO, "", Lista.Select(x => x.Ordem).DefaultIfEmpty().Max() + 1, 1, 1, 1);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAsync(Dados, ct)))) { Avisar("Tipo de veículo salvo. Os preços do catálogo já seguem os novos fatores."); return Redirect("/Administracao/Categorias"); }
        Lista = await Api.CategoriasVeiculoAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Tentar(Api.AlterarAtivoAsync(Cadastro.CATEGORIA_VEICULO, id, ativo, ct)), ativo ? "Tipo reativado." : "Tipo inativado.", "/Administracao/Categorias");
}

/// <summary>RF_F18: expediente da semana, quantos carros ao mesmo tempo e dias fechados.</summary>
public sealed class HorariosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public sealed class DiaForm
    {
        public int Dia { get; set; }
        public TimeOnly? Abre { get; set; }
        public TimeOnly? Fecha { get; set; }
        public TimeOnly? PausaInicio { get; set; }
        public TimeOnly? PausaFim { get; set; }
    }

    [BindProperty] public int Simultaneos { get; set; }
    [BindProperty] public int PassoMinutos { get; set; }
    [BindProperty] public List<DiaForm> Semana { get; set; } = [];
    public IReadOnlyList<BloqueioAgenda> Bloqueios { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        var c = await Api.ConfiguracaoAgendaAsync(ct);
        (Simultaneos, PassoMinutos, Bloqueios) = (c.Simultaneos, c.PassoMinutos, c.Bloqueios);
        Semana = [.. c.Semana.Select(d => new DiaForm { Dia = d.Dia, Abre = d.Abre, Fecha = d.Fecha, PausaInicio = d.PausaInicio, PausaFim = d.PausaFim })];
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarConfiguracaoAgendaAsync(new SalvarConfiguracaoAgenda(Simultaneos, PassoMinutos,
            [.. Semana.Select(d => new Expediente(d.Dia, d.Abre, d.Fecha, d.PausaInicio, d.PausaFim))]), ct)))) { Avisar("Horários salvos."); return Redirect("/Administracao/Horarios"); }
        Bloqueios = (await Api.ConfiguracaoAgendaAsync(ct)).Bloqueios;
        return Page();
    }

    public async Task<IActionResult> OnPostBloquearAsync(DateOnly data, string? motivo, CancellationToken ct) =>
        Concluir(await Tentar(Api.BloquearDiaAsync(Data(data), new BloquearDia(data, motivo ?? ""), ct)), "Dia fechado na agenda.", "/Administracao/Horarios");
    public async Task<IActionResult> OnPostDesbloquearAsync(DateOnly data, CancellationToken ct) => Concluir(await Tentar(Api.DesbloquearDiaAsync(Data(data), ct)), "Dia reaberto.", "/Administracao/Horarios");
}

/// <summary>RF_F23: como o leva e traz é cobrado.</summary>
public sealed class RegrasLevaTrazModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public RegrasLevaTraz Dados { get; set; } = new();

    public async Task OnGetAsync(CancellationToken ct) => Dados = await Api.RegrasLevaTrazAsync(ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid || !Aceitar(await Tentar(Api.SalvarRegrasLevaTrazAsync(Dados, ct)))) return Page();
        Avisar("Regras salvas. Valem para os próximos agendamentos.");
        return Redirect("/Administracao/LevaTraz");
    }
}

public sealed class UsuariosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public sealed class Formulario
    {
        public long? Id { get; set; }
        public string Login { get; set; } = "";
        public string? Senha { get; set; }
        public NivelAcesso Nivel { get; set; } = NivelAcesso.ATENDENTE;
        public bool Ativo { get; set; } = true;
    }

    [BindProperty] public Formulario Dados { get; set; } = new();
    public IReadOnlyList<UsuarioDto> Lista { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        await CarregarAsync(ct);
        if (Lista.FirstOrDefault(u => u.Id == id) is { } u) Dados = new() { Id = u.Id, Login = u.Login, Nivel = u.Nivel, Ativo = u.Ativo };
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var d = Dados;
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAsync(new SalvarUsuario(d.Id, d.Login ?? "", string.IsNullOrEmpty(d.Senha) ? null : d.Senha, d.Nivel, d.Ativo), ct))))
        {
            Avisar("Usuário salvo.");
            return Redirect("/Administracao/Usuarios");
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Lista = await Api.UsuariosAsync(ct);
    }
}

public sealed class ParametrosModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public ParametrosDto Dados { get; set; } = new();
    public byte[]? LogoAtual { get; private set; }
    public List<SelectListItem> TiposPix { get; } = OpcoesEnum<TipoChavePix>();
    public List<SelectListItem> Estados { get; private set; } = [];
    public List<SelectListItem> Cidades { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Dados = await Api.ParametrosAsync(ct);
        LogoAtual = Dados.Logo;
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(IFormFile? logo, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            Dados.Logo = null; // nulo mantém a logo atual
            if (logo is { Length: > 0 and <= 2_000_000 })
            {
                using var memoria = new MemoryStream();
                await logo.CopyToAsync(memoria, ct);
                Dados.Logo = memoria.ToArray();
            }
            if (logo?.Length > 2_000_000) ModelState.AddModelError("", "A logo deve ter até 1 MB.");
            else if (Aceitar(await Tentar(Api.SalvarParametrosAsync(Dados, ct)))) { Avisar("Dados do estabelecimento salvos."); return Redirect("/Administracao/Parametros"); }
        }
        LogoAtual = (await Api.ParametrosAsync(ct)).Logo;
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Estados = Opcoes(await Api.EstadosAsync(ct), e => e.Uf, e => e.Nome);
        if (Dados.Uf is { Length: 2 } uf) Cidades = Opcoes(await Api.CidadesAsync(uf, ct), c => c.Id, c => c.Nome);
    }
}

/// <summary>Relatórios por período. Sem datas, abre nos últimos 30 dias.</summary>
public abstract class RelatorioBase(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public string? Falha { get; private set; }

    protected void Periodo(int diasAntes = 29, int diasDepois = 0) { De ??= Formatos.Hoje.AddDays(-diasAntes); Ate ??= Formatos.Hoje.AddDays(diasDepois); }

    /// <summary>Período inválido mostra o motivo sem derrubar a página.</summary>
    protected async Task<T?> ConsultarAsync<T>(Task<T> consulta) where T : class
    {
        try { return await consulta; }
        catch (ApiException e) when (e.Erro.Tipo == TipoErro.Validacao) { Falha = e.Erro.Campos?.Values.SelectMany(v => v).FirstOrDefault() ?? e.Message; return null; }
    }
}

public sealed class FaturamentoModel(ILavaRapidoMRPApi api) : RelatorioBase(api)
{
    public IReadOnlyList<FaturamentoDia> Dias { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Dias = await ConsultarAsync(Api.FaturamentoAsync(De, Ate, ct)) ?? []; }
}

public sealed class RelatorioLevaTrazModel(ILavaRapidoMRPApi api) : RelatorioBase(api)
{
    public RelatorioLevaTrazDto? Dados { get; private set; }
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Dados = await ConsultarAsync(Api.RelatorioLevaTrazAsync(De, Ate, ct)); }
}

public sealed class RelatorioVeiculosModel(ILavaRapidoMRPApi api) : RelatorioBase(api)
{
    public IReadOnlyList<CategoriaAtendida> Tipos { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Tipos = await ConsultarAsync(Api.RelatorioVeiculosAsync(De, Ate, ct)) ?? []; }
}

public sealed class RankingModel(ILavaRapidoMRPApi api) : RelatorioBase(api)
{
    [BindProperty(SupportsGet = true)] public OrdemRanking Ordem { get; set; }
    public IReadOnlyList<RankingProduto> Produtos { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Produtos = await ConsultarAsync(Api.RankingAsync(De, Ate, Ordem, ct)) ?? []; }
}

public sealed class FluxoModel(ILavaRapidoMRPApi api) : RelatorioBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Conta { get; set; }
    public FluxoCaixa? Fluxo { get; private set; }
    public List<SelectListItem> Contas { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Periodo(14, 15);
        Contas = Opcoes(await Api.ContasAsync(ct), c => c.Id, c => c.Descricao);
        Fluxo = await ConsultarAsync(Api.FluxoCaixaAsync(De, Ate, Conta, ct));
    }
}

public sealed class MapaClientesModel(ILavaRapidoMRPApi api) : RelatorioBase(api)
{
    public IReadOnlyList<RegiaoClientes> Regioes { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(89); Regioes = await ConsultarAsync(Api.MapaClientesAsync(De, Ate, ct)) ?? []; }
}
