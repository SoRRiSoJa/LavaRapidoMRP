using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.API.Comum;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.LevaETraz;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LavaRapidoMRP.API.Controllers;

/// <summary>RF_B8: categorias de veículo, com o peso de cada uma no preço, no consumo e no tempo.</summary>
[Route("api/v1/categorias-veiculo")]
public sealed class CategoriasVeiculoController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<IReadOnlyList<CategoriaVeiculoDto>>> Listar(CancellationToken ct) => Enviar(new ListarCategoriasVeiculo(), ct);
    [HttpPost, Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> Criar(SalvarCategoriaVeiculo c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> Alterar(long id, SalvarCategoriaVeiculo c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
}

/// <summary>RF_B9: veículos e o vínculo com um ou mais clientes.</summary>
public sealed class VeiculosController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<Pagina<VeiculoResumo>>> Listar(string? busca, long? clienteId, CancellationToken ct, bool inativos = false, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarVeiculos(busca, clienteId, inativos, Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}")] public Task<ActionResult<VeiculoDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterVeiculo(id), ct);
    /// <summary>Uma placa já cadastrada não gera outro veículo: os dados são atualizados e o cliente entra no vínculo.</summary>
    [HttpPost] public Task<ActionResult<long>> Criar(SalvarVeiculo c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("{id:long}")] public Task<ActionResult<long>> Alterar(long id, SalvarVeiculo c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpPut("{id:long}/clientes/{clienteId:long}")] public Task<ActionResult<Nada>> Vincular(long id, long clienteId, CancellationToken ct) => Enviar(new VincularVeiculo(id, clienteId), ct);
    [HttpDelete("{id:long}/clientes/{clienteId:long}")] public Task<ActionResult<Nada>> Desvincular(long id, long clienteId, CancellationToken ct) => Enviar(new DesvincularVeiculo(id, clienteId), ct);
}

/// <summary>RF_F9: entrada do veículo pela placa, lida de uma foto ou digitada.</summary>
[Route("api/v1/check-ins")]
public sealed class CheckInsController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<Pagina<CheckInResumo>>> Listar(string? busca, DateOnly? de, DateOnly? ate, CancellationToken ct, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarCheckIns(busca, de, ate, Pagina(pagina, tamanho)), ct);

    /// <summary>Veículo, clientes, agendamento do dia e últimas visitas de uma placa.</summary>
    [HttpGet("placas/{placa}")] public Task<ActionResult<IdentificacaoPlaca>> Identificar(string placa, CancellationToken ct) => Enviar(new IdentificarPlaca(placa), ct);

    /// <summary>Lê a placa da foto neste servidor e identifica o veículo. A foto é descartada em seguida.</summary>
    [HttpPost("leitura"), RequestSizeLimit(LerPlacaValidator.TamanhoMaximo + 100_000)]
    public async Task<ActionResult<IdentificacaoPlaca>> Ler(IFormFile foto, CancellationToken ct)
    {
        using var memoria = new MemoryStream();
        await foto.CopyToAsync(memoria, ct);
        return await Enviar(new LerPlaca(memoria.ToArray()), ct);
    }

    /// <summary>Abre o atendimento. Devolve o número dele.</summary>
    [HttpPost] public Task<ActionResult<long>> Fazer(FazerCheckIn c, CancellationToken ct) => Enviar(c, ct);
}

/// <summary>RF_F10 a RF_F16: garagem, atendimentos e recebimento.</summary>
[Route("api/v1")]
public sealed class AtendimentosController(ISender m) : ApiController(m)
{
    [HttpGet("garagem")] public Task<ActionResult<GaragemDto>> Garagem(CancellationToken ct) => Enviar(new ObterGaragem(), ct);
    /// <summary>Serviços, combos e mercadorias à venda, com preço e tempo da categoria do veículo.</summary>
    [HttpGet("catalogo")] public Task<ActionResult<IReadOnlyList<ItemCatalogo>>> Catalogo(long? categoriaVeiculoId, CancellationToken ct) => Enviar(new ObterCatalogo(categoriaVeiculoId), ct);

    [HttpGet("vendas")] public Task<ActionResult<Pagina<VendaResumo>>> Listar(string? busca, StatusVenda? status, DateOnly? de, DateOnly? ate, CancellationToken ct, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarVendas(new FiltroVenda(busca, status, de, ate), Pagina(pagina, tamanho)), ct);
    [HttpGet("vendas/{id:long}")] public Task<ActionResult<VendaDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterVenda(id), ct);
    /// <summary>Copia e cola do Pix com o valor travado. Não registra o pagamento.</summary>
    [HttpGet("vendas/{id:long}/pix")] public Task<ActionResult<PixCobranca>> Pix(long id, decimal? valor, CancellationToken ct) => Enviar(new ObterPix(id, valor), ct);
    /// <summary>Venda de mercadoria sem carro. Sem cliente, responde 422 com o código <c>cliente_obrigatorio</c>.</summary>
    [HttpPost("vendas")] public Task<ActionResult<long>> Abrir(AbrirVendaBalcao c, CancellationToken ct) => Enviar(c, ct);

    [HttpPost("vendas/{id:long}/itens")] public Task<ActionResult<Nada>> Lancar(long id, LancarItens c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPut("vendas/{id:long}/itens/{itemId:long}/quantidade")]
    public Task<ActionResult<Nada>> Quantidade(long id, long itemId, [FromBody] decimal quantidade, CancellationToken ct) => Enviar(new AlterarQuantidadeItem(id, itemId, quantidade), ct);
    [HttpDelete("vendas/{id:long}/itens/{itemId:long}")] public Task<ActionResult<Nada>> CancelarItem(long id, long itemId, CancellationToken ct) => Enviar(new CancelarItem(id, itemId), ct);

    [HttpPost("vendas/{id:long}/iniciar")] public Task<ActionResult<Nada>> Iniciar(long id, IniciarServico c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPost("vendas/{id:long}/concluir")] public Task<ActionResult<Nada>> Concluir(long id, CancellationToken ct) => Enviar(new ConcluirServico(id), ct);
    [HttpPost("vendas/{id:long}/voltar")] public Task<ActionResult<Nada>> Voltar(long id, CancellationToken ct) => Enviar(new VoltarEtapa(id), ct);
    [HttpPost("vendas/{id:long}/entregar")] public Task<ActionResult<Nada>> Entregar(long id, CancellationToken ct) => Enviar(new EntregarVeiculo(id), ct);
    [HttpPost("vendas/{id:long}/cancelar")] public Task<ActionResult<Nada>> Cancelar(long id, CancelarVenda c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    /// <summary>Recebe o saldo ou parte dele. A venda fecha quando não há saldo e o carro já foi entregue.</summary>
    [HttpPost("vendas/{id:long}/pagamentos")] public Task<ActionResult<PagamentoRealizado>> Pagar(long id, RegistrarPagamento c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    /// <summary>Combina a devolução por leva-e-traz de um carro que já está na loja.</summary>
    [HttpPost("vendas/{id:long}/devolucao")] public Task<ActionResult<Nada>> Devolucao(long id, LevaTrazPedido p, CancellationToken ct) => Enviar(new CombinarDevolucao(id, p), ct);
}

/// <summary>RF_F17 a RF_F19: agendamento por duração do serviço.</summary>
public sealed class AgendaController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<AgendaDto>> Obter(DateOnly de, DateOnly ate, CancellationToken ct) => Enviar(new ObterAgenda(de, ate), ct);
    /// <summary>Horários em que os serviços cabem no dia, já com preço e leva-e-traz.</summary>
    [HttpPost("horarios")] public Task<ActionResult<HorariosLivres>> Horarios(BuscarHorarios q, CancellationToken ct) => Enviar(q, ct);

    [HttpGet("agendamentos/{id:long}")] public Task<ActionResult<AgendamentoDto>> Agendamento(long id, CancellationToken ct) => Enviar(new ObterAgendamento(id), ct);
    [HttpPost("agendamentos")] public Task<ActionResult<long>> Criar(CriarAgendamento c, CancellationToken ct) => Enviar(c, ct);
    [HttpPut("agendamentos/{id:long}/horario")] public Task<ActionResult<Nada>> Remarcar(long id, RemarcarAgendamento c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpPost("agendamentos/{id:long}/confirmar")] public Task<ActionResult<Nada>> Confirmar(long id, CancellationToken ct) => Enviar(new ConfirmarAgendamento(id), ct);
    [HttpPost("agendamentos/{id:long}/cancelar")] public Task<ActionResult<Nada>> Cancelar(long id, CancelarAgendamento c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpPost("agendamentos/{id:long}/falta")] public Task<ActionResult<Nada>> Faltou(long id, CancellationToken ct) => Enviar(new RegistrarFalta(id), ct);

    [HttpGet("configuracao")] public Task<ActionResult<ConfiguracaoAgenda>> Configuracao(CancellationToken ct) => Enviar(new ObterConfiguracaoAgenda(), ct);
    [HttpPut("configuracao"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Salvar(SalvarConfiguracaoAgenda c, CancellationToken ct) => Enviar(c, ct);
    [HttpPut("bloqueios/{data}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Bloquear(DateOnly data, BloquearDia c, CancellationToken ct) => Enviar(c with { Data = data }, ct);
    [HttpDelete("bloqueios/{data}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Desbloquear(DateOnly data, CancellationToken ct) => Enviar(new DesbloquearDia(data), ct);
}

/// <summary>RF_F22 a RF_F24: leva-e-traz.</summary>
[Route("api/v1/leva-e-traz")]
public sealed class LevaETrazController(ISender m) : ApiController(m)
{
    [HttpGet("corridas")] public Task<ActionResult<PainelCorridas>> Painel(CancellationToken ct) => Enviar(new ObterPainelCorridas(), ct);
    [HttpPost("orcamento")] public Task<ActionResult<Orcamento>> Orcar(OrcarLevaTraz q, CancellationToken ct) => Enviar(q, ct);
    [HttpPost("corridas/{id:long}/sair")] public Task<ActionResult<Nada>> Sair(long id, SairCorrida c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    /// <summary>Busca concluída faz o check-in; devolução concluída entrega o carro.</summary>
    [HttpPost("corridas/{id:long}/concluir")] public Task<ActionResult<Nada>> Concluir(long id, CancellationToken ct) => Enviar(new ConcluirCorrida(id), ct);
    [HttpPost("corridas/{id:long}/falhar")] public Task<ActionResult<Nada>> Falhar(long id, FalharCorrida c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpPost("corridas/{id:long}/repetir")] public Task<ActionResult<Nada>> Repetir(long id, CancellationToken ct) => Enviar(new RepetirCorrida(id), ct);
    [HttpPost("corridas/{id:long}/cancelar")] public Task<ActionResult<Nada>> Cancelar(long id, CancelarCorrida c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    /// <summary>Paga as corridas do entregador. Devolve o valor acertado.</summary>
    [HttpPost("entregadores/{id:long}/acerto"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<decimal>> Acertar(long id, AcertarEntregador c, CancellationToken ct) => Enviar(c with { EntregadorId = id }, ct);
    [HttpGet("regras")] public Task<ActionResult<RegrasLevaTraz>> Regras(CancellationToken ct) => Enviar(new ObterRegrasLevaTraz(), ct);
    [HttpPut("regras"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> SalvarRegras(RegrasLevaTraz r, CancellationToken ct) => Enviar(new SalvarRegrasLevaTraz(r), ct);
}
