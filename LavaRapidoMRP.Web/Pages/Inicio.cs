using System.Security.Claims;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Application.Seguranca;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LavaRapidoMRP.Web.Pages;

public sealed class InicioModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public Painel Painel { get; private set; } = null!;
    [BindProperty(SupportsGet = true)] public PeriodoPainel Periodo { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!Gerencia) return Redirect("/Garagem");
        Painel = await Api.PainelAsync(Enum.IsDefined(Periodo) ? Periodo : PeriodoPainel.HOJE, ct);
        return Page();
    }
}

public sealed class EntrarModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty] public string Login { get; set; } = "";
    [BindProperty] public string Senha { get; set; } = "";
    [BindProperty(SupportsGet = true)] public string? Volta { get; set; }

    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? Redirect("/") : Page();

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var sessao = await Tentar(Api.EntrarAsync(new Entrar(Login ?? "", Senha ?? ""), ct));
        if (!Aceitar(sessao)) return Page();
        var s = sessao.Valor;
        var identidade = new ClaimsIdentity([new("sub", s.UsuarioId.ToString()), new(ClaimTypes.Name, s.Login), new(ClaimTypes.Role, s.Nivel.ToString()), new("token", s.Token)], "Cookies");
        await HttpContext.SignInAsync(new ClaimsPrincipal(identidade), new AuthenticationProperties { ExpiresUtc = s.ExpiraEm });
        return LocalRedirect(Url.IsLocalUrl(Volta) ? Volta : "/");
    }

    public async Task<IActionResult> OnPostSairAsync()
    {
        await HttpContext.SignOutAsync();
        return Redirect("/Entrar");
    }
}

[IgnoreAntiforgeryToken, ResponseCache(NoStore = true)]
public sealed class ErroModel : PageModel
{
    public string Titulo { get; private set; } = "";
    public string Detalhe { get; private set; } = "";

    public void OnGet(int? codigo) => Preparar(codigo);
    public void OnPost(int? codigo) => Preparar(codigo);

    private void Preparar(int? codigo)
    {
        (Titulo, Detalhe) = HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error switch
        {
            ApiException e => ("Não foi possível abrir esta página", e.Erro.Mensagem),
            HttpRequestException or TimeoutException or Polly.ExecutionRejectedException => ("O servidor não respondeu", "A API do LavaRapidoMRP está fora do ar ou reiniciando. Aguarde alguns segundos e recarregue."),
            not null => ("Algo deu errado", "O erro foi registrado. Volte e tente de novo."),
            null when codigo == 404 => ("Página não encontrada", "O endereço não existe ou o registro foi removido."),
            null when codigo == 429 => ("Muitas tentativas", "Aguarde um minuto e tente de novo."),
            null when codigo == 400 => ("O formulário expirou", "Recarregue a página e envie de novo."),
            _ => ("Acesso não permitido", "Seu nível de acesso não inclui esta página. Fale com o administrador.")
        };
    }
}

/// <summary>Dados para os scripts das páginas.</summary>
public sealed class ApoioModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public async Task<IActionResult> OnGetCidadesAsync(string uf, CancellationToken ct) =>
        new JsonResult(await Api.CidadesAsync(uf, ct));

    /// <summary>Serviços e mercadorias com o preço e o tempo do tipo de veículo.</summary>
    public async Task<IActionResult> OnGetCatalogoAsync(long? categoria, CancellationToken ct) => new JsonResult(await Api.CatalogoAsync(categoria, ct));

    public async Task<IActionResult> OnGetClientesAsync(string? busca, CancellationToken ct) => new JsonResult(string.IsNullOrWhiteSpace(busca) ? [] :
        (await Api.PessoasAsync("clientes", busca, false, 1, 8, ct)).Itens.Select(c => new { c.Id, c.Nome, Celular = Formatos.Telefone(c.Celular), c.Veiculos }));

    public async Task<IActionResult> OnGetVeiculosAsync(long cliente, CancellationToken ct) => new JsonResult(
        (await Api.VeiculosAsync(null, cliente, false, 1, 30, ct)).Itens.Select(v => new { v.Id, v.Modelo, Placa = Formatos.Placa(v.Placa), v.CategoriaId, v.Categoria }));

    /// <summary>Endereço do CEP. Vazio quando não existe ou o serviço está fora: a pessoa digita.</summary>
    public async Task<IActionResult> OnGetCepAsync(string cep, CancellationToken ct)
    {
        var r = await Tentar(Api.CepAsync(cep, ct));
        return new JsonResult(r.Sucesso ? r.Valor : null);
    }
}

/// <summary>Endereço para abrir no telefone, com o código para apontar a câmera.</summary>
public sealed class CelularModel(RedeOpcoes rede) : PageModel
{
    public string Endereco { get; private set; } = "";
    public string Qr { get; private set; } = "";
    /// <summary>Aberta no próprio computador e sem o endereço da rede configurado: o celular não alcançaria.</summary>
    public bool SoNesteComputador { get; private set; }

    public void OnGet()
    {
        Endereco = rede.EnderecoPara(Request);
        Qr = RedeOpcoes.Qr(Endereco);
        SoNesteComputador = Uri.TryCreate(Endereco, UriKind.Absolute, out var u) && u.IsLoopback;
    }
}
