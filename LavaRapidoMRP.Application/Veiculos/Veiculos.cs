using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Domain.Cadastros;

namespace LavaRapidoMRP.Application.Veiculos;

public sealed class CategoriaVeiculoDto
{
    public long Id { get; init; }
    public TipoVeiculo Tipo { get; init; }
    public string Descricao { get; init; } = "";
    public int Ordem { get; init; }
    public decimal FatorPreco { get; init; } = 1;
    public decimal FatorConsumo { get; init; } = 1;
    public decimal FatorTempo { get; init; } = 1;
    public int Veiculos { get; init; }
    public bool Ativo { get; init; } = true;
}

public sealed class VeiculoDados
{
    public string? Placa { get; init; }
    public string? Marca { get; init; }
    public string Modelo { get; init; } = "";
    public string? Cor { get; init; }
    public int? Ano { get; init; }
    public long CategoriaId { get; init; }
    public string? Observacao { get; init; }
}

public sealed class VeiculoResumo
{
    public long Id { get; init; }
    public string? Placa { get; init; }
    public string? Marca { get; init; }
    public string Modelo { get; init; } = "";
    public string? Cor { get; init; }
    public int? Ano { get; init; }
    public long CategoriaId { get; init; }
    public string Categoria { get; init; } = "";
    public TipoVeiculo Tipo { get; init; }
    public string? Observacao { get; init; }
    /// <summary>Responsáveis atuais, separados por vírgula.</summary>
    public string? Clientes { get; init; }
    public DateTime? UltimaVisita { get; init; }
    public int Visitas { get; init; }
    public bool Ativo { get; init; }
}

public sealed class ClienteVinculado
{
    public long Id { get; init; }
    public string Nome { get; init; } = "";
    public string? Celular { get; init; }
    public DateTime Desde { get; init; }
}

public sealed class VisitaDto
{
    public long VendaId { get; init; }
    public DateTime Em { get; init; }
    public long ClienteId { get; init; }
    public string Cliente { get; init; } = "";
    public string? Veiculo { get; init; }
    public string Servicos { get; init; } = "";
    public decimal Total { get; init; }
    public StatusVenda Status { get; init; }
    public int? Quilometragem { get; init; }
    public string? Avarias { get; init; }
}

public sealed record VeiculoDto(VeiculoResumo Veiculo, IReadOnlyList<ClienteVinculado> Clientes, IReadOnlyList<VisitaDto> Visitas);

public interface IVeiculoRepository
{
    Task<IReadOnlyList<CategoriaVeiculoDto>> CategoriasAsync(CancellationToken ct);
    Task<CategoriaVeiculo?> CategoriaAsync(long id, CancellationToken ct);
    Task<Resultado<long>> SalvarCategoriaAsync(SalvarCategoriaVeiculo c, CancellationToken ct);
    Task<Pagina<VeiculoResumo>> ListarAsync(string? busca, long? clienteId, bool incluirInativos, Paginacao pagina, CancellationToken ct);
    Task<VeiculoResumo?> ObterAsync(long id, CancellationToken ct);
    Task<VeiculoResumo?> PorPlacaAsync(string placa, CancellationToken ct);
    Task<IReadOnlyList<ClienteVinculado>> ClientesAsync(long veiculoId, CancellationToken ct);
    Task<IReadOnlyList<VisitaDto>> VisitasAsync(long? veiculoId, long? clienteId, int limite, CancellationToken ct);
    Task<long> SalvarAsync(long? id, VeiculoDados dados, CancellationToken ct);
    /// <summary>Cria o vínculo ou reabre um que tinha terminado.</summary>
    Task VincularAsync(long clienteId, long veiculoId, CancellationToken ct);
    Task<bool> DesvincularAsync(long clienteId, long veiculoId, CancellationToken ct);
    Task<bool> VinculadoAsync(long clienteId, long veiculoId, CancellationToken ct);
}

public sealed record ListarCategoriasVeiculo : IQuery<IReadOnlyList<CategoriaVeiculoDto>>;
public sealed record SalvarCategoriaVeiculo(long? Id, TipoVeiculo Tipo, string Descricao, int Ordem, decimal FatorPreco, decimal FatorConsumo, decimal FatorTempo) : ICommand<long>;
public sealed record ListarVeiculos(string? Busca, long? ClienteId, bool IncluirInativos, Paginacao Pagina) : IQuery<Pagina<VeiculoResumo>>;
public sealed record ObterVeiculo(long Id) : IQuery<VeiculoDto>;
public sealed record ListarVisitasCliente(long ClienteId) : IQuery<IReadOnlyList<VisitaDto>>;
/// <summary>
/// A placa identifica o veículo: cadastrar uma que já existe atualiza os dados dela e acrescenta o cliente, em vez de criar outro.
/// </summary>
public sealed record SalvarVeiculo(long? Id, VeiculoDados Dados, long? ClienteId = null) : ICommand<long>;
public sealed record VincularVeiculo(long VeiculoId, long ClienteId) : ICommand<Nada>;
public sealed record DesvincularVeiculo(long VeiculoId, long ClienteId) : ICommand<Nada>;

public sealed class VeiculoDadosValidator : AbstractValidator<VeiculoDados>
{
    public VeiculoDadosValidator()
    {
        RuleFor(v => v.Placa).Must(Placa.Valida).When(v => !string.IsNullOrWhiteSpace(v.Placa)).WithMessage("Placa inválida. Use ABC1234 ou ABC1D23.");
        RuleFor(v => v.Marca).MaximumLength(40);
        RuleFor(v => v.Modelo).NotEmpty().WithMessage("Informe o modelo do veículo.").MaximumLength(80);
        RuleFor(v => v.Cor).MaximumLength(30);
        RuleFor(v => v.Ano).InclusiveBetween(1900, 2100).When(v => v.Ano is not null);
        RuleFor(v => v.CategoriaId).GreaterThan(0).WithMessage("Selecione a categoria do veículo.");
        RuleFor(v => v.Observacao).MaximumLength(200);
    }
}

public sealed class SalvarVeiculoValidator : AbstractValidator<SalvarVeiculo>
{
    public SalvarVeiculoValidator()
    {
        RuleFor(c => c.Dados).NotNull().SetValidator(new VeiculoDadosValidator());
        RuleFor(c => c.ClienteId).NotNull().When(c => c.Id is null).WithMessage("Informe o cliente do veículo.");
    }
}

public sealed class SalvarCategoriaVeiculoValidator : AbstractValidator<SalvarCategoriaVeiculo>
{
    public SalvarCategoriaVeiculoValidator()
    {
        RuleFor(c => c.Tipo).IsInEnum();
        RuleFor(c => c.Descricao).NotEmpty().Length(2, 60);
        RuleFor(c => c.Ordem).InclusiveBetween(0, 999);
        RuleFor(c => c.FatorPreco).InclusiveBetween(0.1m, 20);
        RuleFor(c => c.FatorConsumo).InclusiveBetween(0.1m, 20);
        RuleFor(c => c.FatorTempo).InclusiveBetween(0.1m, 20);
    }
}

public sealed class VeiculoHandlers(IVeiculoRepository veiculos, IPessoaRepository pessoas) :
    IRequestHandler<ListarCategoriasVeiculo, Resultado<IReadOnlyList<CategoriaVeiculoDto>>>,
    IRequestHandler<SalvarCategoriaVeiculo, Resultado<long>>,
    IRequestHandler<ListarVeiculos, Resultado<Pagina<VeiculoResumo>>>,
    IRequestHandler<ObterVeiculo, Resultado<VeiculoDto>>,
    IRequestHandler<ListarVisitasCliente, Resultado<IReadOnlyList<VisitaDto>>>,
    IRequestHandler<SalvarVeiculo, Resultado<long>>,
    IRequestHandler<VincularVeiculo, Resultado<Nada>>,
    IRequestHandler<DesvincularVeiculo, Resultado<Nada>>
{
    private const int UltimasVisitas = 20;

    public async Task<Resultado<IReadOnlyList<CategoriaVeiculoDto>>> Handle(ListarCategoriasVeiculo q, CancellationToken ct) => Resultado.De(await veiculos.CategoriasAsync(ct));

    public Task<Resultado<long>> Handle(SalvarCategoriaVeiculo c, CancellationToken ct) => veiculos.SalvarCategoriaAsync(c, ct);

    public async Task<Resultado<Pagina<VeiculoResumo>>> Handle(ListarVeiculos q, CancellationToken ct) => await veiculos.ListarAsync(q.Busca, q.ClienteId, q.IncluirInativos, q.Pagina, ct);

    public async Task<Resultado<VeiculoDto>> Handle(ObterVeiculo q, CancellationToken ct) => await veiculos.ObterAsync(q.Id, ct) is { } v
        ? new VeiculoDto(v, await veiculos.ClientesAsync(v.Id, ct), await veiculos.VisitasAsync(v.Id, null, UltimasVisitas, ct))
        : Erro.NaoEncontrado("Veículo");

    public async Task<Resultado<IReadOnlyList<VisitaDto>>> Handle(ListarVisitasCliente q, CancellationToken ct) => Resultado.De(await veiculos.VisitasAsync(null, q.ClienteId, UltimasVisitas, ct));

    public async Task<Resultado<long>> Handle(SalvarVeiculo c, CancellationToken ct)
    {
        if (await veiculos.CategoriaAsync(c.Dados.CategoriaId, ct) is null) return Erro.NaoEncontrado("Categoria de veículo");
        if (c.ClienteId is { } dono && !await pessoas.TemPapelAsync(Papel.CLIENTE, dono, ct)) return Erro.NaoEncontrado("Cliente");
        var mesmaPlaca = Placa.Normalizar(c.Dados.Placa) is { } placa ? await veiculos.PorPlacaAsync(placa, ct) : null;
        if (c.Id is { } id)
        {
            if (await veiculos.ObterAsync(id, ct) is null) return Erro.NaoEncontrado("Veículo");
            if (mesmaPlaca is not null && mesmaPlaca.Id != id) return Erro.Conflito("placa_em_uso", $"A placa {mesmaPlaca.Placa} já é de outro veículo ({mesmaPlaca.Modelo}).");
        }
        var salvo = await veiculos.SalvarAsync(c.Id ?? mesmaPlaca?.Id, c.Dados, ct);
        if (c.ClienteId is { } cliente) await veiculos.VincularAsync(cliente, salvo, ct);
        return salvo;
    }

    public async Task<Resultado<Nada>> Handle(VincularVeiculo c, CancellationToken ct)
    {
        if (await veiculos.ObterAsync(c.VeiculoId, ct) is null) return Erro.NaoEncontrado("Veículo");
        if (!await pessoas.TemPapelAsync(Papel.CLIENTE, c.ClienteId, ct)) return Erro.NaoEncontrado("Cliente");
        await veiculos.VincularAsync(c.ClienteId, c.VeiculoId, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(DesvincularVeiculo c, CancellationToken ct) =>
        await veiculos.DesvincularAsync(c.ClienteId, c.VeiculoId, ct) ? Nada.Valor : Erro.NaoEncontrado("Vínculo");
}
