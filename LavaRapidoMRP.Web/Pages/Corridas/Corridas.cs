using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LavaRapidoMRP.Web.Pages;

public sealed class CorridasModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public PainelCorridas Dados { get; private set; } = null!;
    public List<SelectListItem> Meios { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Dados = await Api.CorridasAsync(ct);
        Meios = Opcoes((await Api.MeiosAsync(ct)).Where(m => m.Ativo && m.Tipo is TipoMeioPagamento.DINHEIRO or TipoMeioPagamento.PIX), m => m.Id, m => m.Descricao);
    }

    public async Task<IActionResult> OnPostSairAsync(long id, long? entregadorId, CancellationToken ct) => Concluir(await Tentar(Api.SairCorridaAsync(id, new SairCorrida(id, entregadorId), ct)), "Corrida na rua.", "/Corridas");

    public async Task<IActionResult> OnPostConcluirAsync(long id, bool busca, CancellationToken ct) =>
        Concluir(await Tentar(Api.ConcluirCorridaAsync(id, ct)), busca ? "Carro na loja, com a entrada já registrada." : "Carro devolvido.", "/Corridas");

    public async Task<IActionResult> OnPostFalharAsync(long id, string? motivo, CancellationToken ct) => Concluir(await Tentar(Api.FalharCorridaAsync(id, new FalharCorrida(id, motivo ?? ""), ct)), "Tentativa registrada.", "/Corridas");
    public async Task<IActionResult> OnPostRepetirAsync(long id, CancellationToken ct) => Concluir(await Tentar(Api.RepetirCorridaAsync(id, ct)), "Corrida de volta à lista.", "/Corridas");
    public async Task<IActionResult> OnPostCancelarAsync(long id, string? motivo, CancellationToken ct) => Concluir(await Tentar(Api.CancelarCorridaAsync(id, new CancelarCorrida(id, motivo), ct)), "Corrida cancelada.", "/Corridas");

    public async Task<IActionResult> OnPostAcertarAsync(long entregadorId, long meioId, bool quitado, Guid chave, CancellationToken ct)
    {
        var r = await Tentar(Api.AcertarEntregadorAsync(entregadorId, new AcertarEntregador(entregadorId, meioId, quitado, chave), ct));
        return Concluir(r, r.Sucesso ? $"Acerto de {r.Valor.Moeda()} {(quitado ? "pago" : "lançado em contas a pagar")}." : "", "/Corridas");
    }
}
