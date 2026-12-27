using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Domain.Cadastros;

namespace LavaRapidoMRP.Application.CheckIns;

/// <param name="Confianca">De 0 a 100. Abaixo de 85 a tela pede atenção, mas a pessoa sempre confere.</param>
public sealed record LeituraPlaca(string Placa, decimal Confianca);

/// <summary>Lê a placa de uma foto, sem enviá-la para fora e sem guardá-la. Nulo quando não acha uma placa brasileira.</summary>
public interface ILeitorPlaca
{
    Task<LeituraPlaca?> LerAsync(byte[] foto, CancellationToken ct);
}

/// <summary>Tudo o que se sabe sobre uma placa no momento em que o carro chega.</summary>
/// <param name="VendaAberta">O carro já está na loja: em vez de nova entrada, abra este atendimento.</param>
public sealed record IdentificacaoPlaca(string Placa, VeiculoResumo? Veiculo, IReadOnlyList<ClienteVinculado> Clientes, IReadOnlyList<AgendamentoResumo> Agendamentos, long? VendaAberta,
    IReadOnlyList<VisitaDto> Visitas, LeituraPlaca? Leitura = null);

public sealed class CheckInResumo
{
    public long Id { get; init; }
    public DateTime CriadoEm { get; init; }
    public long VendaId { get; init; }
    public string? Placa { get; init; }
    public string Modelo { get; init; } = "";
    public string Categoria { get; init; } = "";
    public string Cliente { get; init; } = "";
    public OrigemCheckIn Origem { get; init; }
    public decimal? Confianca { get; init; }
    public bool Agendado { get; init; }
    public string? Avarias { get; init; }
}

public interface ICheckInRepository
{
    Task InserirAsync(long vendaId, long veiculoId, long clienteId, long? agendamentoId, DadosEntrada entrada, CancellationToken ct);
    Task<Pagina<CheckInResumo>> ListarAsync(string? busca, DateOnly? de, DateOnly? ate, Paginacao pagina, CancellationToken ct);
}

public sealed record IdentificarPlaca(string Placa) : IQuery<IdentificacaoPlaca>;
/// <summary>Lê a foto e já identifica o veículo.</summary>
public sealed record LerPlaca(byte[] Foto) : IQuery<IdentificacaoPlaca>
{
    public override string ToString() => $"LerPlaca {{ {Foto.Length} bytes }}";
}

/// <summary>
/// Entrada do veículo. Com agendamento, usa o cliente, o carro e os preços combinados; sem ele, usa <paramref name="Quem"/>,
/// que aponta cadastros existentes ou cria novos. Devolve o número do atendimento.
/// </summary>
public sealed record FazerCheckIn(DadosEntrada Entrada, Atendido? Quem = null, long? AgendamentoId = null, IReadOnlyList<ItemPedido>? Itens = null, string? Observacao = null, Guid? ChaveIdempotencia = null)
    : ICommand<long>, IIdempotente;
public sealed record ListarCheckIns(string? Busca, DateOnly? De, DateOnly? Ate, Paginacao Pagina) : IQuery<Pagina<CheckInResumo>>;

public sealed class LerPlacaValidator : AbstractValidator<LerPlaca>
{
    public const int TamanhoMaximo = 8_000_000;
    public LerPlacaValidator() => RuleFor(c => c.Foto).Must(f => f is { Length: > 0 and <= TamanhoMaximo }).WithMessage("Envie uma foto de até 8 MB.");
}

public sealed class FazerCheckInValidator : AbstractValidator<FazerCheckIn>
{
    public FazerCheckInValidator()
    {
        RuleFor(c => c.Entrada).NotNull().ChildRules(e =>
        {
            e.RuleFor(x => x.Origem).IsInEnum();
            e.RuleFor(x => x.PlacaLida).MaximumLength(10).Null().When(x => x.Origem != OrigemCheckIn.CAMERA, ApplyConditionTo.CurrentValidator);
            e.RuleFor(x => x.Confianca).InclusiveBetween(0, 100).When(x => x.Confianca is not null);
            e.RuleFor(x => x.Confianca).Null().When(x => x.Origem != OrigemCheckIn.CAMERA);
            e.RuleFor(x => x.Quilometragem).InclusiveBetween(0, 9_999_999).When(x => x.Quilometragem is not null).WithMessage("Quilometragem inválida.");
            e.RuleFor(x => x.Avarias).MaximumLength(500);
        });
        RuleFor(c => c.Quem!).SetValidator(new AtendidoValidator()).When(c => c.Quem is not null);
        RuleForEach(c => c.Itens).SetValidator(new ItemPedidoValidator()).When(c => c.Itens is not null);
        RuleFor(c => c.Observacao).MaximumLength(300);
    }
}

public sealed class CheckInHandlers(ICheckInRepository checkins, IVeiculoRepository veiculos, IAgendaRepository agendamentos, IVendaRepository vendas, AtendimentoServico atendimento, PrecificacaoServico precos,
    ILeitorPlaca leitor, IRelogio relogio) :
    IRequestHandler<IdentificarPlaca, Resultado<IdentificacaoPlaca>>,
    IRequestHandler<LerPlaca, Resultado<IdentificacaoPlaca>>,
    IRequestHandler<FazerCheckIn, Resultado<long>>,
    IRequestHandler<ListarCheckIns, Resultado<Pagina<CheckInResumo>>>
{
    private const int UltimasVisitas = 5;

    public async Task<Resultado<IdentificacaoPlaca>> Handle(IdentificarPlaca q, CancellationToken ct) => Placa.Valida(q.Placa)
        ? await IdentificarAsync(Placa.Normalizar(q.Placa)!, null, ct)
        : Erro.Regra("placa_invalida", "Placa inválida. Use ABC1234 ou ABC1D23.");

    public async Task<Resultado<IdentificacaoPlaca>> Handle(LerPlaca q, CancellationToken ct) => await leitor.LerAsync(q.Foto, ct) is { } leitura
        ? await IdentificarAsync(leitura.Placa, leitura, ct)
        : Erro.Regra("placa_nao_lida", "Não consegui ler a placa. Tire outra foto, mais de perto e de frente, ou digite.");

    private async Task<IdentificacaoPlaca> IdentificarAsync(string placa, LeituraPlaca? leitura, CancellationToken ct)
    {
        if (await veiculos.PorPlacaAsync(placa, ct) is not { } v) return new IdentificacaoPlaca(placa, null, [], [], null, [], leitura);
        return new IdentificacaoPlaca(placa, v, await veiculos.ClientesAsync(v.Id, ct), await agendamentos.PendentesDoVeiculoAsync(v.Id, relogio.Hoje, ct), await vendas.AbertaDoVeiculoAsync(v.Id, ct),
            await veiculos.VisitasAsync(v.Id, null, UltimasVisitas, ct), leitura);
    }

    public async Task<Resultado<long>> Handle(FazerCheckIn c, CancellationToken ct)
    {
        if (c.AgendamentoId is { } agendado)
        {
            IReadOnlyList<ItemCotado>? extras = null;
            if (c.Itens is { Count: > 0 })
            {
                if (await agendamentos.ObterAsync(agendado, ct) is not { } a) return Erro.NaoEncontrado("Agendamento");
                var cotados = await precos.CotarAsync(c.Itens, a.Resumo.CategoriaId, ct);
                if (!cotados.Sucesso) return cotados.Erro!;
                extras = cotados.Valor;
            }
            return await atendimento.ReceberAgendadoAsync(agendado, c.Entrada, extras, c.Observacao, ct);
        }

        var quem = c.Quem ?? new Atendido();
        var cliente = await atendimento.ClienteAsync(quem, ct);
        if (!cliente.Sucesso) return cliente;
        var veiculo = await atendimento.VeiculoAsync(quem, cliente.Valor, ct);
        if (!veiculo.Sucesso) return veiculo.Erro!;
        if (veiculo.Valor is not { } carro) return Erro.Regra("veiculo_obrigatorio", "Informe o veículo que está chegando.");
        var itens = await precos.CotarAsync(c.Itens ?? [], carro.CategoriaId, ct);
        return itens.Sucesso ? await atendimento.ReceberVeiculoAsync(cliente.Valor, carro, c.Entrada, itens.Valor, c.Observacao, null, 0, ct) : itens.Erro!;
    }

    public async Task<Resultado<Pagina<CheckInResumo>>> Handle(ListarCheckIns q, CancellationToken ct) => await checkins.ListarAsync(q.Busca, q.De, q.Ate, q.Pagina, ct);
}
