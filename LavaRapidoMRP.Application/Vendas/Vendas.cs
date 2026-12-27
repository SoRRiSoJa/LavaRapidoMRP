using LavaRapidoMRP.Application.Caixas;
using LavaRapidoMRP.Application.Estoque;
using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.Financeiro;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Domain.Financeiro;
using LavaRapidoMRP.Domain.Vendas;

namespace LavaRapidoMRP.Application.Vendas;

public sealed class BoxDto { public long Id { get; init; } public string Nome { get; init; } = ""; public bool Ativo { get; init; } = true; }

/// <summary>Um carro (ou uma venda de balcão) em andamento.</summary>
public sealed class CartaoGaragem
{
    public long VendaId { get; init; }
    public long ClienteId { get; init; }
    public string Cliente { get; init; } = "";
    public string? Celular { get; init; }
    public long? VeiculoId { get; init; }
    public string? Placa { get; init; }
    public string? Modelo { get; init; }
    public string? Cor { get; init; }
    public string? Categoria { get; init; }
    public TipoVeiculo? TipoVeiculo { get; init; }
    public EtapaServico? Etapa { get; init; }
    public long? BoxId { get; init; }
    public string? Box { get; init; }
    public DateTime AbertaEm { get; init; }
    public DateTime? PrometidaPara { get; init; }
    public DateTime? IniciadaEm { get; init; }
    public DateTime? ProntaEm { get; init; }
    public DateTime? EntregueEm { get; init; }
    public int Minutos { get; init; }
    public string? Servicos { get; init; }
    public decimal Total { get; init; }
    public decimal Recebido { get; init; }
    /// <summary>Há uma devolução por leva-e-traz combinada e ainda não concluída.</summary>
    public bool Devolver { get; init; }
    public decimal Saldo => Total - Recebido;
}

public sealed record GaragemDto(IReadOnlyList<BoxDto> Boxes, IReadOnlyList<CartaoGaragem> Atendimentos, bool CaixaAberto, int AgendadosHoje);

public sealed class VendaItemDto
{
    public long Id { get; init; }
    public long ProdutoId { get; init; }
    public string CodigoReferencia { get; init; } = "";
    public string Produto { get; init; } = "";
    public TipoProduto Tipo { get; init; }
    public decimal Quantidade { get; init; }
    public decimal PrecoUnitario { get; init; }
    public int DuracaoMin { get; init; }
    public string? Observacao { get; init; }
    public string? Escolhas { get; init; }
    public bool Cancelado { get; init; }
    public DateTime LancadoEm { get; init; }
    public string Usuario { get; init; } = "";
    public decimal Subtotal => Cancelado ? 0 : Dinheiro.Arredondar(Quantidade * PrecoUnitario);
}

public sealed class VendaCabecalho
{
    public long Id { get; init; }
    public long ClienteId { get; init; }
    public string Cliente { get; init; } = "";
    public string? Celular { get; init; }
    public long? VeiculoId { get; init; }
    public string? Placa { get; init; }
    public string? Modelo { get; init; }
    public string? Cor { get; init; }
    public long? CategoriaVeiculoId { get; init; }
    public string? Categoria { get; init; }
    public string? Box { get; init; }
    public StatusVenda Status { get; init; }
    public EtapaServico? Etapa { get; init; }
    public decimal TaxaLevaTraz { get; init; }
    public string? Observacao { get; init; }
    public DateTime AbertaEm { get; init; }
    public DateTime? PrometidaPara { get; init; }
    public DateTime? IniciadaEm { get; init; }
    public DateTime? ProntaEm { get; init; }
    public DateTime? EntregueEm { get; init; }
    public DateTime? FechadaEm { get; init; }
    public string? Motivo { get; init; }
    public string Usuario { get; init; } = "";
    public long? AgendamentoId { get; init; }
    public int? Quilometragem { get; init; }
    public string? Avarias { get; init; }
}

public sealed class PagamentoDto
{
    public string MeioPagamento { get; init; } = "";
    public int Parcelas { get; init; }
    public decimal Valor { get; init; }
}

public sealed record VendaDto(VendaCabecalho Venda, IReadOnlyList<VendaItemDto> Itens, IReadOnlyList<PagamentoDto> Pagamentos, IReadOnlyList<CorridaResumo> Corridas)
{
    public decimal Total => Itens.Sum(i => i.Subtotal) + Venda.TaxaLevaTraz;
    public decimal Recebido => Pagamentos.Sum(p => p.Valor);
    public decimal Saldo => Total - Recebido;
    public int Minutos => (int)Math.Ceiling(Itens.Where(i => !i.Cancelado).Sum(i => i.Quantidade * i.DuracaoMin));
}

public sealed class VendaResumo
{
    public long Id { get; init; }
    public DateTime AbertaEm { get; init; }
    public DateTime? FechadaEm { get; init; }
    public string Cliente { get; init; } = "";
    public string? Placa { get; init; }
    public string? Modelo { get; init; }
    public string? Servicos { get; init; }
    public StatusVenda Status { get; init; }
    public EtapaServico? Etapa { get; init; }
    public decimal Total { get; init; }
}

public sealed record FiltroVenda(string? Busca = null, StatusVenda? Status = null, DateOnly? De = null, DateOnly? Ate = null);

public interface IVendaRepository
{
    Task<IReadOnlyList<BoxDto>> BoxesAsync(CancellationToken ct);
    Task<IReadOnlyList<CartaoGaragem>> EmAndamentoAsync(CancellationToken ct);
    Task<VendaDto?> ObterAsync(long id, CancellationToken ct);
    Task<Pagina<VendaResumo>> ListarAsync(FiltroVenda filtro, Paginacao pagina, CancellationToken ct);
    Task<Venda?> TravarAsync(long id, CancellationToken ct);
    /// <summary>Atendimento em que este veículo ainda está na loja.</summary>
    Task<long?> AbertaDoVeiculoAsync(long veiculoId, CancellationToken ct);
    /// <summary>Trabalho que ainda falta nos carros que já estão na loja, dividido pelos que cabem ao mesmo tempo.</summary>
    Task<int> MinutosNaFilaAsync(CancellationToken ct);
    /// <summary>Trava o box e informa se existe e quem o ocupa.</summary>
    Task<(bool Existe, long? VendaId)> SituacaoBoxAsync(long boxId, CancellationToken ct);
    Task<long> AbrirAsync(long clienteId, long? veiculoId, long? categoriaVeiculoId, DateTime? prometidaPara, string? observacao, decimal taxaLevaTraz, CancellationToken ct);
    Task<long> InserirItemAsync(long vendaId, ItemCotado item, CancellationToken ct);
    Task AdiarPromessaAsync(long vendaId, DateTime? prometidaPara, CancellationToken ct);
    Task GravarCustoAsync(long itemId, decimal custoUnitario, CancellationToken ct);
    Task<decimal> CustoUnitarioAsync(long itemId, CancellationToken ct);
    Task<IReadOnlyList<Escolha>> EscolhasAsync(long itemId, CancellationToken ct);
    Task AlterarQuantidadeAsync(long itemId, decimal quantidade, CancellationToken ct);
    Task CancelarItemAsync(long itemId, CancellationToken ct);
    /// <summary>Grava etapa, box e horários.</summary>
    Task GravarEtapaAsync(Venda venda, CancellationToken ct);
    Task SomarTaxaAsync(long vendaId, decimal valor, CancellationToken ct);
    /// <summary>Grava o fim da venda, com o total: FECHADA ou CANCELADA.</summary>
    Task EncerrarAsync(Venda venda, CancellationToken ct);
}

public sealed record ObterGaragem : IQuery<GaragemDto>;
public sealed record ObterVenda(long Id) : IQuery<VendaDto>;
public sealed record ListarVendas(FiltroVenda Filtro, Paginacao Pagina) : IQuery<Pagina<VendaResumo>>;

/// <summary>Venda de mercadoria no balcão, sem carro. Sem cliente a API responde <c>cliente_obrigatorio</c>.</summary>
public sealed record AbrirVendaBalcao(Atendido Quem, IReadOnlyList<ItemPedido> Itens, string? Observacao = null, Guid? ChaveIdempotencia = null) : ICommand<long>, IIdempotente;
public sealed record LancarItens(long VendaId, IReadOnlyList<ItemPedido> Itens, Guid? ChaveIdempotencia = null) : ICommand<Nada>, IIdempotente;
public sealed record AlterarQuantidadeItem(long VendaId, long ItemId, decimal Quantidade) : ICommand<Nada>;
public sealed record CancelarItem(long VendaId, long ItemId) : ICommand<Nada>;
public sealed record IniciarServico(long VendaId, long BoxId) : ICommand<Nada>;
public sealed record ConcluirServico(long VendaId) : ICommand<Nada>;
public sealed record VoltarEtapa(long VendaId) : ICommand<Nada>;
public sealed record EntregarVeiculo(long VendaId) : ICommand<Nada>;
public sealed record CancelarVenda(long VendaId, string Motivo) : ICommand<Nada>;

/// <summary>Sem valor, cobra o saldo. Com <paramref name="Entregar"/>, o carro pronto sai junto com o pagamento.</summary>
public sealed record RegistrarPagamento(long VendaId, long MeioPagamentoId, decimal? Valor = null, int Parcelas = 1, decimal? ValorEntregue = null, bool Entregar = false, Guid? ChaveIdempotencia = null)
    : ICommand<PagamentoRealizado>, IIdempotente;
public sealed record PagamentoRealizado(decimal ValorPago, decimal Troco, decimal Saldo, bool Encerrada);

public sealed class AbrirVendaBalcaoValidator : AbstractValidator<AbrirVendaBalcao>
{
    public AbrirVendaBalcaoValidator()
    {
        RuleFor(c => c.Quem).NotNull().SetValidator(new AtendidoValidator());
        RuleFor(c => c.Itens).NotEmpty().WithMessage("Adicione ao menos um item.");
        RuleForEach(c => c.Itens).SetValidator(new ItemPedidoValidator());
        RuleFor(c => c.Observacao).MaximumLength(300);
    }
}

public sealed class LancarItensValidator : AbstractValidator<LancarItens>
{
    public LancarItensValidator()
    {
        RuleFor(c => c.Itens).NotEmpty().WithMessage("Adicione ao menos um item.");
        RuleForEach(c => c.Itens).SetValidator(new ItemPedidoValidator());
    }
}

public sealed class AlterarQuantidadeItemValidator : AbstractValidator<AlterarQuantidadeItem>
{
    public AlterarQuantidadeItemValidator() => RuleFor(c => c.Quantidade).GreaterThan(0).LessThanOrEqualTo(9999);
}

public sealed class IniciarServicoValidator : AbstractValidator<IniciarServico>
{
    public IniciarServicoValidator() => RuleFor(c => c.BoxId).GreaterThan(0).WithMessage("Selecione o box.");
}

public sealed class CancelarVendaValidator : AbstractValidator<CancelarVenda>
{
    public CancelarVendaValidator() => RuleFor(c => c.Motivo).NotEmpty().Length(3, 200).WithMessage("Informe o motivo do cancelamento.");
}

public sealed class RegistrarPagamentoValidator : AbstractValidator<RegistrarPagamento>
{
    public RegistrarPagamentoValidator()
    {
        RuleFor(c => c.MeioPagamentoId).GreaterThan(0).WithMessage("Selecione a forma de pagamento.");
        RuleFor(c => c.Valor).GreaterThan(0).PrecisionScale(14, 2, true).When(c => c.Valor is not null);
        RuleFor(c => c.Parcelas).InclusiveBetween(1, 24);
    }
}

public sealed class VendaHandlers(IVendaRepository vendas, ICaixaRepository caixas, IFichaRepository fichas, ITituloRepository titulos, ICorridaRepository corridas, Agenda.IAgendaRepository agendamentos,
    AtendimentoServico atendimento, PrecificacaoServico precos, LevaTrazServico levaTraz, Agenda.AgendaServico agenda, EstoqueServico estoque, IRelogio relogio) :
    IRequestHandler<ObterGaragem, Resultado<GaragemDto>>,
    IRequestHandler<ObterVenda, Resultado<VendaDto>>,
    IRequestHandler<ListarVendas, Resultado<Pagina<VendaResumo>>>,
    IRequestHandler<AbrirVendaBalcao, Resultado<long>>,
    IRequestHandler<LancarItens, Resultado<Nada>>,
    IRequestHandler<AlterarQuantidadeItem, Resultado<Nada>>,
    IRequestHandler<CancelarItem, Resultado<Nada>>,
    IRequestHandler<IniciarServico, Resultado<Nada>>,
    IRequestHandler<ConcluirServico, Resultado<Nada>>,
    IRequestHandler<VoltarEtapa, Resultado<Nada>>,
    IRequestHandler<EntregarVeiculo, Resultado<Nada>>,
    IRequestHandler<CancelarVenda, Resultado<Nada>>,
    IRequestHandler<RegistrarPagamento, Resultado<PagamentoRealizado>>
{
    public async Task<Resultado<GaragemDto>> Handle(ObterGaragem q, CancellationToken ct) =>
        new GaragemDto([.. (await vendas.BoxesAsync(ct)).Where(b => b.Ativo)], await vendas.EmAndamentoAsync(ct), await caixas.IdAbertoAsync(ct) is not null, await agendamentos.PendentesNoDiaAsync(relogio.Hoje, ct));

    public async Task<Resultado<VendaDto>> Handle(ObterVenda q, CancellationToken ct) => await vendas.ObterAsync(q.Id, ct) is { } v ? v : Erro.NaoEncontrado("Atendimento");

    public async Task<Resultado<Pagina<VendaResumo>>> Handle(ListarVendas q, CancellationToken ct) => await vendas.ListarAsync(q.Filtro, q.Pagina, ct);

    public async Task<Resultado<long>> Handle(AbrirVendaBalcao c, CancellationToken ct)
    {
        var cliente = await atendimento.ClienteAsync(c.Quem, ct);
        if (!cliente.Sucesso) return cliente;
        var itens = await precos.CotarAsync(c.Itens, null, ct);
        if (!itens.Sucesso) return itens.Erro!;
        var id = await vendas.AbrirAsync(cliente.Valor, null, null, null, c.Observacao, 0, ct);
        return await atendimento.LancarAsync(id, null, itens.Valor, ct) is { } erro ? erro : id;
    }

    public async Task<Resultado<Nada>> Handle(LancarItens c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        if (aberta.Valor.ExigirAlteravel() is { } saiu) return saiu;
        var itens = await precos.CotarAsync(c.Itens, aberta.Valor.CategoriaVeiculoId, ct);
        if (!itens.Sucesso) return itens.Erro!;
        if (await atendimento.LancarAsync(c.VendaId, aberta.Valor.CategoriaVeiculoId, itens.Valor, ct) is { } erro) return erro;
        // Mais serviço, mais tempo: a hora prometida anda junto.
        if (aberta.Valor.Etapa is EtapaServico.FILA or EtapaServico.LAVANDO && itens.Valor.Sum(i => i.Minutos) is > 0 and var minutos)
            await vendas.AdiarPromessaAsync(c.VendaId, aberta.Valor.PrometidaPara?.AddMinutes(minutos) ?? await agenda.PreverAsync(await vendas.MinutosNaFilaAsync(ct), ct), ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(AlterarQuantidadeItem c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        var alteravel = aberta.Valor.ItemAlteravel(c.ItemId);
        if (!alteravel.Sucesso) return alteravel.Erro!;
        var item = alteravel.Valor;
        if (c.Quantidade == item.Quantidade) return Nada.Valor;

        if (c.Quantidade < item.Quantidade)
        {
            if (aberta.Valor.ValidarReducao(item, c.Quantidade) is { } erro) return erro;
            var estorno = await estoque.EstornarItemAsync(item.Id, (item.Quantidade - c.Quantidade) / item.Quantidade, "Redução de quantidade", ct);
            if (!estorno.Sucesso) return estorno;
        }
        else
        {
            var custoAnterior = await vendas.CustoUnitarioAsync(item.Id, ct);
            var custo = await atendimento.BaixarItemAsync(await fichas.CarregarGrafoAsync(ct), aberta.Valor.CategoriaVeiculoId, item.ProdutoId, item.Id, c.Quantidade - item.Quantidade,
                await vendas.EscolhasAsync(item.Id, ct), ct);
            if (!custo.Sucesso) return custo.Erro!;
            await vendas.GravarCustoAsync(item.Id, Math.Round((custoAnterior * item.Quantidade + custo.Valor) / c.Quantidade, 6), ct);
        }
        await vendas.AlterarQuantidadeAsync(item.Id, c.Quantidade, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(CancelarItem c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        var item = aberta.Valor.ItemAlteravel(c.ItemId);
        if (!item.Sucesso) return item.Erro!;
        if (aberta.Valor.ValidarReducao(item.Valor, 0) is { } erro) return erro;
        // Mercadoria volta para a prateleira em qualquer etapa; produto já aplicado no carro, não.
        if (aberta.Valor.DevolveEstoque || item.Valor.Tipo == TipoProduto.MERCADORIA)
        {
            var estorno = await estoque.EstornarItemAsync(c.ItemId, 1, "Item cancelado", ct);
            if (!estorno.Sucesso) return estorno;
        }
        await vendas.CancelarItemAsync(c.ItemId, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(IniciarServico c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        var box = await vendas.SituacaoBoxAsync(c.BoxId, ct);
        if (!box.Existe) return Erro.NaoEncontrado("Box");
        if (box.VendaId is not null) return Erro.Conflito("box_ocupado", "Este box está ocupado.");
        return await MudarAsync(aberta.Valor, aberta.Valor.Iniciar(c.BoxId, relogio.Agora.UtcDateTime), ct);
    }

    public async Task<Resultado<Nada>> Handle(ConcluirServico c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        return aberta.Sucesso ? await MudarAsync(aberta.Valor, aberta.Valor.Concluir(relogio.Agora.UtcDateTime), ct) : aberta.Erro!;
    }

    public async Task<Resultado<Nada>> Handle(VoltarEtapa c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        var venda = aberta.Valor;
        if (venda is { Etapa: EtapaServico.PRONTO, BoxId: { } box } && (await vendas.SituacaoBoxAsync(box, ct)).VendaId is not null)
            return Erro.Conflito("box_ocupado", "O box já foi ocupado por outro carro.");
        if (venda.Etapa == EtapaServico.PRONTO && await corridas.EmRotaDaVendaAsync(venda.Id, ct)) return Erro.Regra("em_rota", "O carro já saiu para devolução.");
        return await MudarAsync(venda, venda.Voltar(), ct);
    }

    public async Task<Resultado<Nada>> Handle(EntregarVeiculo c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        if (await corridas.PendenteDaVendaAsync(c.VendaId, ct)) return DevolucaoCombinada;
        return await atendimento.EntregarAsync(aberta.Valor, ct);
    }

    public async Task<Resultado<Nada>> Handle(CancelarVenda c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        var venda = aberta.Valor;
        if (await corridas.EmRotaDaVendaAsync(venda.Id, ct)) return Erro.Regra("em_rota", "O carro já saiu para devolução.");
        var devolve = venda.DevolveEstoque;
        var cancelada = venda.Cancelar(c.Motivo.Trim());
        if (!cancelada.Sucesso) return cancelada;
        foreach (var item in venda.Itens.Where(i => !i.Cancelado && (devolve || i.Tipo == TipoProduto.MERCADORIA)))
        {
            var estorno = await estoque.EstornarItemAsync(item.Id, 1, "Atendimento cancelado", ct);
            if (!estorno.Sucesso) return estorno;
        }
        await levaTraz.CancelarDaVendaAsync(venda.Id, c.Motivo.Trim(), ct);
        await vendas.EncerrarAsync(venda, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<PagamentoRealizado>> Handle(RegistrarPagamento c, CancellationToken ct)
    {
        if (await caixas.AbertoAsync(exclusivo: false, ct) is not { } caixa) return CaixaHandlers.SemCaixa;
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        var venda = aberta.Valor;
        if (await titulos.MeioAsync(c.MeioPagamentoId, ct) is not { } meio) return Erro.NaoEncontrado("Forma de pagamento");
        if (venda.Saldo <= 0) return Erro.Regra("sem_saldo", "Não há saldo a pagar.");

        var valor = c.Valor ?? venda.Saldo;
        if (valor > venda.Saldo) return Erro.Regra("acima_do_saldo", $"O valor é maior que o saldo (R$ {venda.Saldo:N2}).");
        if (c.ValorEntregue is { } entregue && meio.Tipo == TipoMeioPagamento.DINHEIRO && entregue < valor)
            return Erro.Regra("valor_insuficiente", $"O valor entregue é menor que o total a pagar (R$ {valor:N2}).");

        // Gera a conta a receber e já quita quando o meio não tem prazo.
        var gerados = Titulo.DeVenda(meio, valor, c.Parcelas, relogio.Hoje, meio.Descricao, $"Venda {c.VendaId}", caixa.Id, c.VendaId);
        if (!gerados.Sucesso) return gerados.Erro!;
        foreach (var titulo in gerados.Valor) await titulos.InserirAsync(titulo, ct);

        if (c.Entregar && venda.Etapa == EtapaServico.PRONTO)
        {
            if (await corridas.PendenteDaVendaAsync(c.VendaId, ct)) return DevolucaoCombinada;
            var entrega = venda.Entregar(relogio.Agora.UtcDateTime);
            if (!entrega.Sucesso) return entrega.Erro!;
            await vendas.GravarEtapaAsync(venda, ct);
        }
        var encerrada = await atendimento.EncerrarSePuderAsync(c.VendaId, ct);
        var troco = meio.Tipo == TipoMeioPagamento.DINHEIRO && c.ValorEntregue is { } e ? e - valor : 0;
        return new PagamentoRealizado(valor, troco, venda.Saldo - valor, encerrada);
    }

    private static readonly Erro DevolucaoCombinada = Erro.Regra("devolucao_combinada", "Há uma devolução combinada para este carro. Conclua ou cancele a corrida em Leva e traz.");

    private async Task<Resultado<Nada>> MudarAsync(Venda venda, Resultado<Nada> mudanca, CancellationToken ct)
    {
        if (mudanca.Sucesso) await vendas.GravarEtapaAsync(venda, ct);
        return mudanca;
    }
}
