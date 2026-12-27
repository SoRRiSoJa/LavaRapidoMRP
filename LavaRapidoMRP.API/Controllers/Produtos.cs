using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.Estoque;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.API.Comum;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LavaRapidoMRP.API.Controllers;

/// <summary>RF_B6.</summary>
public sealed class ProdutosController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<Pagina<ProdutoResumo>>> Listar([FromQuery] TipoProduto[]? tipos, string? busca, long? grupoId, CancellationToken ct,
        bool estoqueBaixo = false, bool inativos = false, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarProdutos(new FiltroProduto(busca, tipos, grupoId, estoqueBaixo, inativos), Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}")] public Task<ActionResult<ProdutoDados>> Obter(long id, CancellationToken ct) => Enviar(new ObterProduto(id), ct);

    [HttpPost, Authorize(Roles = Perfis.Gerencia)]
    public async Task<ActionResult<long>> Criar(ProdutoDados d, CancellationToken ct) =>
        d.Id is null ? await Enviar(new SalvarProduto(d), ct) : Falha(Erro.Regra("id_informado", "Use PUT para alterar um produto."));

    [HttpPut("{id:long}"), Authorize(Roles = Perfis.Gerencia)]
    public async Task<ActionResult<long>> Alterar(long id, ProdutoDados d, CancellationToken ct) =>
        d.Id == id ? await Enviar(new SalvarProduto(d), ct) : Falha(Erro.Regra("id_divergente", "O id do corpo difere do id da rota."));
}

/// <summary>RF_F5, RF_F6, RF_F7, RF_S7 e RF_S8.</summary>
[Route("api/v1"), Authorize(Roles = Perfis.Gerencia)]
public sealed class FichasController(ISender m) : ApiController(m)
{
    [HttpGet("fichas-tecnicas")] public Task<ActionResult<IReadOnlyList<FichaResumo>>> Fichas(string? busca, TipoProduto? tipo, CancellationToken ct) => Enviar(new ListarFichas(busca, tipo), ct);
    [HttpGet("fichas-tecnicas/{produtoId:long}")] public Task<ActionResult<FichaDto>> Ficha(long produtoId, CancellationToken ct) => Enviar(new ObterFicha(produtoId), ct);

    /// <summary>Grava uma nova versão da ficha e a torna vigente.</summary>
    [HttpPut("fichas-tecnicas/{produtoId:long}")] public Task<ActionResult<long>> SalvarFicha(long produtoId, SalvarFicha c, CancellationToken ct) => Enviar(c with { ProdutoId = produtoId }, ct);

    /// <summary>Cria uma ficha com nome, para usar em vários serviços.</summary>
    [HttpPost("fichas-tecnicas")] public Task<ActionResult<long>> CriarFicha(CriarFicha c, CancellationToken ct) => Enviar(c, ct);
    [HttpPut("fichas-tecnicas/{produtoId:long}/nome")] public Task<ActionResult<Nada>> Renomear(long produtoId, RenomearFicha c, CancellationToken ct) => Enviar(c with { ProdutoId = produtoId }, ct);
    [HttpDelete("fichas-tecnicas/{produtoId:long}")] public Task<ActionResult<Nada>> Excluir(long produtoId, CancellationToken ct) => Enviar(new ExcluirFicha(produtoId), ct);
    /// <summary>Custo, preço e sobra de um serviço em cada tipo de veículo.</summary>
    [HttpGet("produtos/{produtoId:long}/custos")] public Task<ActionResult<IReadOnlyList<CustoPorTipo>>> Custos(long produtoId, CancellationToken ct) => Enviar(new ObterCustosPorTipo(produtoId), ct);

    [HttpGet("producoes")] public Task<ActionResult<Pagina<ProducaoDto>>> Producoes(DateOnly? de, DateOnly? ate, long? produtoId, CancellationToken ct, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarProducoes(de, ate, produtoId, Pagina(pagina, tamanho)), ct);
    [HttpPost("producoes")] public Task<ActionResult<long>> Produzir(RegistrarProducao c, CancellationToken ct) => Enviar(c, ct);

    [HttpPut("combos/{produtoId:long}")] public Task<ActionResult<Nada>> SalvarCombo(long produtoId, SalvarCombo c, CancellationToken ct) => Enviar(c with { ProdutoId = produtoId }, ct);
}

// Leitura liberada ao atendente: as etapas são necessárias para lançar um combo.
[Route("api/v1/combos")]
public sealed class CombosController(ISender m) : ApiController(m)
{
    [HttpGet("{produtoId:long}")] public Task<ActionResult<ComboDto>> Obter(long produtoId, CancellationToken ct) => Enviar(new ObterCombo(produtoId), ct);
}

/// <summary>RF_F26 e o razão de estoque.</summary>
[Authorize(Roles = Perfis.Gerencia)]
public sealed class EstoqueController(ISender m) : ApiController(m)
{
    [HttpGet("movimentos")] public Task<ActionResult<Pagina<MovimentoDto>>> Movimentos(long? produtoId, OrigemMovimento? origem, DateOnly? de, DateOnly? ate, CancellationToken ct,
        int pagina = 1, int tamanho = 50) => Enviar(new ListarMovimentos(produtoId, origem, de, ate, Pagina(pagina, tamanho)), ct);
    [HttpPost("ajustes")] public Task<ActionResult<Nada>> Ajustar(AjustarEstoque c, CancellationToken ct) => Enviar(c, ct);
}
