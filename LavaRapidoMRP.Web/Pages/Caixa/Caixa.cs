using LavaRapidoMRP.Application.Caixas;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;

namespace LavaRapidoMRP.Web.Pages;

public sealed class CaixaModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    public CaixaDto? Caixa { get; private set; }
    public Pagina<CaixaResumo>? Historico { get; private set; }

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Caixa = Id is null ? await Api.CaixaAtualAsync(ct) : await Api.CaixaAsync(Id.Value, ct);
        if (Id is null && Gerencia) Historico = await Api.CaixasAsync(Math.Max(pagina, 1), ct);
    }

    public async Task<IActionResult> OnPostAbrirAsync(decimal valor, CancellationToken ct) =>
        Concluir(await Tentar(Api.AbrirCaixaAsync(new AbrirCaixa(valor), ct)), "Caixa aberto.", "/Caixa");

    public async Task<IActionResult> OnPostMovimentarAsync(TipoMovimentoCaixa tipo, decimal valor, string descricao, Guid chave, CancellationToken ct) =>
        Concluir(await Tentar(Api.MovimentarCaixaAsync(new MovimentarCaixa(tipo, valor, descricao ?? "", chave), ct)), tipo == TipoMovimentoCaixa.SANGRIA ? "Sangria registrada no caixa." : "Suprimento registrado no caixa.", "/Caixa");

    public async Task<IActionResult> OnPostFecharAsync(decimal contado, CancellationToken ct)
    {
        var r = await Tentar(Api.FecharCaixaAsync(new FecharCaixa(contado), ct));
        var diferenca = r.Sucesso ? r.Valor.Caixa.Diferenca ?? 0 : 0;
        return Concluir(r, diferenca == 0 ? "Caixa fechado sem diferença." : $"Caixa fechado com {(diferenca > 0 ? "sobra" : "falta")} de {Math.Abs(diferenca).Moeda()}.", "/Caixa");
    }

    public async Task<IActionResult> OnPostConferirAsync(long id, CancellationToken ct) =>
        Concluir(await Tentar(Api.ConferirCaixaAsync(id, ct)), "Caixa conferido.", $"/Caixa/{id}");
}
