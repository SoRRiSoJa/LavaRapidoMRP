using LavaRapidoMRP.Domain.Financeiro;
using LavaRapidoMRP.Application.Vendas;

namespace LavaRapidoMRP.Application.Cadastros;

public sealed class EstadoDto { public string Uf { get; init; } = ""; public string Nome { get; init; } = ""; }
public sealed class ItemLista { public long Id { get; init; } public string Nome { get; init; } = ""; }

public sealed class GrupoDto
{
    public long Id { get; init; }
    public string Descricao { get; init; } = "";
    public long CategoriaId { get; init; }
    public string Categoria { get; init; } = "";
    public int Produtos { get; init; }
}

public sealed class ContaCorrenteDto
{
    public long Id { get; init; }
    public string Descricao { get; init; } = "";
    public string? Agencia { get; init; }
    public string? Conta { get; init; }
    public int? BancoId { get; init; }
    public string? Banco { get; init; }
    public bool ContaCaixa { get; init; }
    public decimal SaldoInicial { get; init; }
    public decimal Saldo { get; init; }
    public bool Ativo { get; init; }
}

public sealed class MeioPagamentoDto
{
    public long Id { get; init; }
    public string Descricao { get; init; } = "";
    public TipoMeioPagamento Tipo { get; init; }
    public int PrazoRecebimento { get; init; }
    public int MaxParcelas { get; init; }
    public decimal Taxa { get; init; }
    public long ContaCorrenteId { get; init; }
    public string ContaCorrente { get; init; } = "";
    public bool Ativo { get; init; }
}

public sealed class ParametrosDto
{
    public string RazaoSocial { get; init; } = "";
    public string NomeFantasia { get; init; } = "";
    public string? Cnpj { get; init; }
    public string? InscricaoEstadual { get; init; }
    public string? Email { get; init; }
    public string? Telefone { get; init; }
    public string? Endereco { get; init; }
    public string? Numero { get; init; }
    public string? Complemento { get; init; }
    public string? Bairro { get; init; }
    public string? Cep { get; init; }
    public int? CidadeId { get; init; }
    public string? Uf { get; init; }
    public string? Cidade { get; init; }
    /// <summary>Chave que recebe os pagamentos. Sem ela, o recibo sai sem QR Code.</summary>
    public TipoChavePix? PixTipo { get; init; }
    public string? PixChave { get; init; }
    /// <summary>Quem recebe, como o banco mostra. Vazio usa o nome fantasia.</summary>
    public string? PixNome { get; init; }
    /// <summary>PNG ou JPEG. Nulo no salvamento mantém a logo atual.</summary>
    public byte[]? Logo { get; set; }
    /// <summary>Meta de custo dos insumos sobre o faturamento, em %.</summary>
    public decimal InsumosAlvo { get; init; } = 15;
    /// <summary>Quanto vale uma hora de trabalho. Entra na margem dos serviços, não no estoque.</summary>
    public decimal CustoHora { get; init; }
    /// <summary>Ponto do CEP da loja: origem das distâncias do leva-e-traz.</summary>
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
}

/// <summary>Cadastros com exclusão lógica.</summary>
public enum Cadastro { CLIENTE, FORNECEDOR, ENTREGADOR, PRODUTO, VEICULO, CATEGORIA_VEICULO, BOX, CONTA_CORRENTE, MEIO_PAGAMENTO }

public interface ICadastroRepository
{
    Task<IReadOnlyList<EstadoDto>> EstadosAsync(CancellationToken ct);
    Task<IReadOnlyList<ItemLista>> CidadesAsync(string uf, CancellationToken ct);
    Task<IReadOnlyList<ItemLista>> BancosAsync(CancellationToken ct);
    Task<IReadOnlyList<ItemLista>> CategoriasAsync(CancellationToken ct);
    Task<IReadOnlyList<GrupoDto>> GruposAsync(CancellationToken ct);
    Task<IReadOnlyList<ContaCorrenteDto>> ContasAsync(CancellationToken ct);
    Task<IReadOnlyList<MeioPagamentoDto>> MeiosAsync(CancellationToken ct);
    Task<IReadOnlyList<BoxDto>> BoxesAsync(CancellationToken ct);
    Task<int?> CidadeIdAsync(string nome, string uf, CancellationToken ct);
    Task<ParametrosDto> ParametrosAsync(CancellationToken ct);
    Task<Resultado<long>> SalvarCategoriaAsync(SalvarCategoria c, CancellationToken ct);
    Task<Resultado<long>> SalvarGrupoAsync(SalvarGrupo c, CancellationToken ct);
    Task<Resultado<long>> SalvarContaAsync(SalvarContaCorrente c, CancellationToken ct);
    Task<Resultado<long>> SalvarMeioAsync(SalvarMeioPagamento c, CancellationToken ct);
    Task<Resultado<long>> SalvarBoxAsync(SalvarBox c, CancellationToken ct);
    Task SalvarParametrosAsync(ParametrosDto p, CancellationToken ct);
    Task<Resultado<Nada>> ExcluirCategoriaAsync(long id, CancellationToken ct);
    Task<Resultado<Nada>> ExcluirGrupoAsync(long id, CancellationToken ct);
    Task<bool> AlterarAtivoAsync(Cadastro cadastro, long id, bool ativo, CancellationToken ct);
    /// <summary>Motivo que impede a inativação, ou nulo.</summary>
    Task<string?> ImpedimentoInativarAsync(Cadastro cadastro, long id, CancellationToken ct);
}

public sealed record ListarCategorias : IQuery<IReadOnlyList<ItemLista>>;
public sealed record ListarBancos : IQuery<IReadOnlyList<ItemLista>>;
public sealed record ListarCidades(string Uf) : IQuery<IReadOnlyList<ItemLista>>;
public sealed record ListarEstados : IQuery<IReadOnlyList<EstadoDto>>;
public sealed record ListarGrupos : IQuery<IReadOnlyList<GrupoDto>>;
public sealed record ListarContas : IQuery<IReadOnlyList<ContaCorrenteDto>>;
public sealed record ListarMeios : IQuery<IReadOnlyList<MeioPagamentoDto>>;
public sealed record ListarBoxes : IQuery<IReadOnlyList<BoxDto>>;
public sealed record ObterParametros : IQuery<ParametrosDto>;

public sealed record SalvarCategoria(long? Id, string Descricao) : ICommand<long>;
public sealed record SalvarGrupo(long? Id, string Descricao, long CategoriaId) : ICommand<long>;
public sealed record SalvarContaCorrente(long? Id, string Descricao, string? Agencia, string? Conta, int? BancoId, bool ContaCaixa, decimal SaldoInicial) : ICommand<long>;
public sealed record SalvarMeioPagamento(long? Id, string Descricao, TipoMeioPagamento Tipo, int PrazoRecebimento, int MaxParcelas, decimal Taxa, long ContaCorrenteId) : ICommand<long>;
public sealed record SalvarBox(long? Id, string Nome) : ICommand<long>;
public sealed record SalvarParametros(ParametrosDto Dados) : ICommand<Nada>;
public sealed record ExcluirCategoria(long Id) : ICommand<Nada>;
public sealed record ExcluirGrupo(long Id) : ICommand<Nada>;
public sealed record AlterarAtivo(Cadastro Cadastro, long Id, bool Ativo) : ICommand<Nada>;

public sealed class SalvarCategoriaValidator : AbstractValidator<SalvarCategoria>
{
    public SalvarCategoriaValidator() => RuleFor(c => c.Descricao).NotEmpty().Length(2, 80);
}

public sealed class SalvarGrupoValidator : AbstractValidator<SalvarGrupo>
{
    public SalvarGrupoValidator()
    {
        RuleFor(c => c.Descricao).NotEmpty().Length(2, 80);
        RuleFor(c => c.CategoriaId).GreaterThan(0).WithMessage("Selecione a categoria.");
    }
}

public sealed class SalvarContaCorrenteValidator : AbstractValidator<SalvarContaCorrente>
{
    public SalvarContaCorrenteValidator()
    {
        RuleFor(c => c.Descricao).NotEmpty().Length(2, 80);
        RuleFor(c => c.Agencia).MaximumLength(10);
        RuleFor(c => c.Conta).MaximumLength(20);
    }
}

public sealed class SalvarMeioPagamentoValidator : AbstractValidator<SalvarMeioPagamento>
{
    public SalvarMeioPagamentoValidator()
    {
        RuleFor(c => c.Descricao).NotEmpty().Length(2, 80);
        RuleFor(c => c.Tipo).IsInEnum();
        RuleFor(c => c.PrazoRecebimento).InclusiveBetween(0, 365);
        RuleFor(c => c.MaxParcelas).InclusiveBetween(1, 24);
        RuleFor(c => c.Taxa).GreaterThanOrEqualTo(0).LessThan(100);
        RuleFor(c => c.ContaCorrenteId).GreaterThan(0).WithMessage("Selecione a conta corrente.");
        RuleFor(c => c).Must(c => c.PrazoRecebimento == 0 && c.MaxParcelas == 1).When(c => c.Tipo == TipoMeioPagamento.DINHEIRO)
            .WithName("Tipo").WithMessage("Dinheiro não tem prazo nem parcelas.");
    }
}

public sealed class SalvarBoxValidator : AbstractValidator<SalvarBox>
{
    public SalvarBoxValidator() => RuleFor(c => c.Nome).NotEmpty().Length(1, 40);
}

public sealed class SalvarParametrosValidator : AbstractValidator<SalvarParametros>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];

    public SalvarParametrosValidator()
    {
        RuleFor(c => c.Dados.RazaoSocial).NotEmpty().MaximumLength(150);
        RuleFor(c => c.Dados.NomeFantasia).NotEmpty().MaximumLength(150);
        RuleFor(c => c.Dados.Cnpj).Must(Documento.Valido).When(c => !string.IsNullOrWhiteSpace(c.Dados.Cnpj)).WithMessage("CNPJ inválido.");
        RuleFor(c => c.Dados.Email).EmailAddress().When(c => !string.IsNullOrWhiteSpace(c.Dados.Email));
        RuleFor(c => c.Dados.Cep).Must(c => Documento.SoDigitos(c)?.Length == 8).When(c => !string.IsNullOrWhiteSpace(c.Dados.Cep)).WithMessage("O CEP deve ter 8 dígitos.");
        RuleFor(c => c.Dados.InsumosAlvo).InclusiveBetween(1, 99);
        RuleFor(c => c.Dados.CustoHora).InclusiveBetween(0, 10_000);
        RuleFor(c => c.Dados.Longitude).Must((c, o) => c.Dados.Latitude is null == o is null).WithMessage("Informe latitude e longitude juntas.");
        RuleFor(c => c.Dados.Telefone).MaximumLength(20);
        RuleFor(c => c.Dados.Numero).MaximumLength(10);
        RuleFor(c => c.Dados.InscricaoEstadual).MaximumLength(20);
        When(c => !string.IsNullOrWhiteSpace(c.Dados.PixChave), () =>
        {
            RuleFor(c => c.Dados.PixTipo).NotNull().WithMessage("Escolha o tipo da chave Pix.");
            RuleFor(c => c.Dados.PixChave).Must((c, chave) => c.Dados.PixTipo is not { } tipo || Pix.Normalizar(tipo, chave) is not null).WithMessage("A chave Pix não confere com o tipo escolhido.");
            RuleFor(c => c.Dados.CidadeId).NotNull().WithMessage("Escolha a cidade do estabelecimento: ela faz parte do código Pix.");
            RuleFor(c => c.Dados.PixNome).Must((c, nome) => Pix.Limpar(string.IsNullOrWhiteSpace(nome) ? c.Dados.NomeFantasia ?? "" : nome, Pix.MaximoNome).Length > 0).WithMessage("O nome de quem recebe o Pix precisa ter letras.");
        }).Otherwise(() => RuleFor(c => c.Dados.PixTipo).Null().WithMessage("Informe a chave Pix, ou deixe o tipo em branco."));
        RuleFor(c => c.Dados.PixNome).MaximumLength(Pix.MaximoNome).WithMessage("O nome de quem recebe o Pix deve ter até 25 letras.");
        RuleFor(c => c.Dados.Logo).Must(l => l!.Length <= 1_000_000 && (l.AsSpan().StartsWith(Png) || l.AsSpan().StartsWith(Jpeg)))
            .When(c => c.Dados.Logo is not null).WithMessage("A logo deve ser PNG ou JPEG de até 1 MB.");
    }
}

public sealed class CadastroHandlers(ICadastroRepository repo) :
    IRequestHandler<ListarEstados, Resultado<IReadOnlyList<EstadoDto>>>,
    IRequestHandler<ListarCidades, Resultado<IReadOnlyList<ItemLista>>>,
    IRequestHandler<ListarBancos, Resultado<IReadOnlyList<ItemLista>>>,
    IRequestHandler<ListarCategorias, Resultado<IReadOnlyList<ItemLista>>>,
    IRequestHandler<ListarGrupos, Resultado<IReadOnlyList<GrupoDto>>>,
    IRequestHandler<ListarContas, Resultado<IReadOnlyList<ContaCorrenteDto>>>,
    IRequestHandler<ListarMeios, Resultado<IReadOnlyList<MeioPagamentoDto>>>,
    IRequestHandler<ListarBoxes, Resultado<IReadOnlyList<BoxDto>>>,
    IRequestHandler<ObterParametros, Resultado<ParametrosDto>>,
    IRequestHandler<SalvarCategoria, Resultado<long>>,
    IRequestHandler<SalvarGrupo, Resultado<long>>,
    IRequestHandler<SalvarContaCorrente, Resultado<long>>,
    IRequestHandler<SalvarMeioPagamento, Resultado<long>>,
    IRequestHandler<SalvarBox, Resultado<long>>,
    IRequestHandler<SalvarParametros, Resultado<Nada>>,
    IRequestHandler<ExcluirCategoria, Resultado<Nada>>,
    IRequestHandler<ExcluirGrupo, Resultado<Nada>>,
    IRequestHandler<AlterarAtivo, Resultado<Nada>>
{
    public async Task<Resultado<IReadOnlyList<EstadoDto>>> Handle(ListarEstados q, CancellationToken ct) => Resultado.De(await repo.EstadosAsync(ct));
    public async Task<Resultado<IReadOnlyList<ItemLista>>> Handle(ListarCidades q, CancellationToken ct) => Resultado.De(await repo.CidadesAsync(q.Uf, ct));
    public async Task<Resultado<IReadOnlyList<ItemLista>>> Handle(ListarBancos q, CancellationToken ct) => Resultado.De(await repo.BancosAsync(ct));
    public async Task<Resultado<IReadOnlyList<ItemLista>>> Handle(ListarCategorias q, CancellationToken ct) => Resultado.De(await repo.CategoriasAsync(ct));
    public async Task<Resultado<IReadOnlyList<GrupoDto>>> Handle(ListarGrupos q, CancellationToken ct) => Resultado.De(await repo.GruposAsync(ct));
    public async Task<Resultado<IReadOnlyList<ContaCorrenteDto>>> Handle(ListarContas q, CancellationToken ct) => Resultado.De(await repo.ContasAsync(ct));
    public async Task<Resultado<IReadOnlyList<MeioPagamentoDto>>> Handle(ListarMeios q, CancellationToken ct) => Resultado.De(await repo.MeiosAsync(ct));
    public async Task<Resultado<IReadOnlyList<BoxDto>>> Handle(ListarBoxes q, CancellationToken ct) => Resultado.De(await repo.BoxesAsync(ct));
    public async Task<Resultado<ParametrosDto>> Handle(ObterParametros q, CancellationToken ct) => await repo.ParametrosAsync(ct);

    public Task<Resultado<long>> Handle(SalvarCategoria c, CancellationToken ct) => repo.SalvarCategoriaAsync(c, ct);
    public Task<Resultado<long>> Handle(SalvarGrupo c, CancellationToken ct) => repo.SalvarGrupoAsync(c, ct);
    public Task<Resultado<long>> Handle(SalvarContaCorrente c, CancellationToken ct) => repo.SalvarContaAsync(c, ct);
    public Task<Resultado<long>> Handle(SalvarMeioPagamento c, CancellationToken ct) => repo.SalvarMeioAsync(c, ct);
    public Task<Resultado<long>> Handle(SalvarBox c, CancellationToken ct) => repo.SalvarBoxAsync(c, ct);

    public async Task<Resultado<Nada>> Handle(SalvarParametros c, CancellationToken ct)
    {
        await repo.SalvarParametrosAsync(c.Dados, ct);
        return Nada.Valor;
    }

    public Task<Resultado<Nada>> Handle(ExcluirCategoria c, CancellationToken ct) => repo.ExcluirCategoriaAsync(c.Id, ct);
    public Task<Resultado<Nada>> Handle(ExcluirGrupo c, CancellationToken ct) => repo.ExcluirGrupoAsync(c.Id, ct);

    public async Task<Resultado<Nada>> Handle(AlterarAtivo c, CancellationToken ct)
    {
        if (!c.Ativo && await repo.ImpedimentoInativarAsync(c.Cadastro, c.Id, ct) is { } motivo)
            return Erro.Regra("em_uso", motivo);
        return await repo.AlterarAtivoAsync(c.Cadastro, c.Id, c.Ativo, ct) ? Nada.Valor : Erro.NaoEncontrado("Cadastro");
    }
}
