using LavaRapidoMRP.Application.Caixas;
using LavaRapidoMRP.Application.Financeiro;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.API.Comum;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LavaRapidoMRP.API.Controllers;

/// <summary>RF_F20 e RF_F21: caixa.</summary>
public sealed class CaixaController(ISender m) : ApiController(m)
{
    /// <summary>Turno aberto, ou 204 quando não há caixa aberto.</summary>
    [HttpGet("atual")] public Task<ActionResult<CaixaDto?>> Atual(CancellationToken ct) => Enviar(new ObterCaixaAtual(), ct);
    [HttpGet, Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Pagina<CaixaResumo>>> Listar(CancellationToken ct, int pagina = 1, int tamanho = 30) => Enviar(new ListarCaixas(Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<CaixaDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterCaixa(id), ct);
    [HttpPost("abrir")] public Task<ActionResult<long>> Abrir(AbrirCaixa c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("fechar")] public Task<ActionResult<CaixaDto>> Fechar(FecharCaixa c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("movimentos"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Movimentar(MovimentarCaixa c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("{id:long}/conferir"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Conferir(long id, CancellationToken ct) => Enviar(new ConciliarCaixa(id), ct);
}

/// <summary>RF_F1 a RF_F4, RF_S5 e RF_S6.</summary>
public sealed class TitulosController(ISender m) : ApiController(m)
{
    [HttpGet, Authorize(Roles = Perfis.Gerencia)]
    public Task<ActionResult<ListaTitulos>> Listar([FromQuery] TipoTitulo tipo, StatusTitulo? status, long? contaCorrenteId, string? busca, DateOnly? de, DateOnly? ate, CancellationToken ct,
        int pagina = 1, int tamanho = 50) => Enviar(new ListarTitulos(new FiltroTitulo(tipo, status, contaCorrenteId, busca, de, ate), Pagina(pagina, tamanho)), ct);
    [HttpPost, Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<int>> Lancar(LancarTitulo c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("{id:long}/quitar")] public Task<ActionResult<Nada>> Quitar(long id, QuitarTitulo c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpPost("{id:long}/cancelar"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Cancelar(long id, CancellationToken ct) => Enviar(new CancelarTitulo(id), ct);
    [HttpDelete("{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Excluir(long id, CancellationToken ct) => Enviar(new ExcluirTitulo(id), ct);
}

/// <summary>RF_S1 a RF_S4 e o painel inicial.</summary>
[Authorize(Roles = Perfis.Gerencia)]
public sealed class RelatoriosController(ISender m) : ApiController(m)
{
    [HttpGet("painel")] public Task<ActionResult<Painel>> Painel(CancellationToken ct, PeriodoPainel periodo = PeriodoPainel.HOJE) => Enviar(new ObterPainel(periodo), ct);
    /// <summary>RF_S13: metas do mês nas quatro perspectivas do BSC.</summary>
    [HttpGet("bsc")] public Task<ActionResult<PainelBsc>> ObterBsc(CancellationToken ct, DateOnly? mes = null) => Enviar(new ObterBsc(mes), ct);
    [HttpPut("bsc/metas")] public Task<ActionResult<Nada>> SalvarMetas(SalvarMetas c, CancellationToken ct) => Enviar(c, ct);
    [HttpGet("ranking")] public Task<ActionResult<IReadOnlyList<RankingProduto>>> Ranking(DateOnly de, DateOnly ate, CancellationToken ct, OrdemRanking ordem = OrdemRanking.QUANTIDADE, int limite = 50) =>
        Enviar(new RelatorioRanking(de, ate, ordem, limite), ct);
    [HttpGet("fluxo-caixa")] public Task<ActionResult<FluxoCaixa>> Fluxo(DateOnly de, DateOnly ate, long? contaCorrenteId, CancellationToken ct) => Enviar(new RelatorioFluxoCaixa(de, ate, contaCorrenteId), ct);
    [HttpGet("faturamento")] public Task<ActionResult<IReadOnlyList<FaturamentoDia>>> Faturamento(DateOnly de, DateOnly ate, CancellationToken ct) => Enviar(new RelatorioFaturamento(de, ate), ct);
    /// <summary>RF_S11: pontualidade, tempo, custo e resultado das corridas.</summary>
    [HttpGet("leva-e-traz")] public Task<ActionResult<RelatorioLevaTrazDto>> LevaTraz(DateOnly de, DateOnly ate, CancellationToken ct) => Enviar(new RelatorioLevaTraz(de, ate), ct);
    /// <summary>RF_S10: movimento por categoria de veículo.</summary>
    [HttpGet("veiculos")] public Task<ActionResult<IReadOnlyList<CategoriaAtendida>>> Veiculos(DateOnly de, DateOnly ate, CancellationToken ct) => Enviar(new RelatorioVeiculos(de, ate), ct);
    [HttpGet("mapa-clientes")] public Task<ActionResult<IReadOnlyList<RegiaoClientes>>> Mapa(DateOnly de, DateOnly ate, CancellationToken ct) => Enviar(new RelatorioMapaClientes(de, ate), ct);
}
