using LavaRapidoMRP.Application.Veiculos;

namespace LavaRapidoMRP.Application.Cadastros;

/// <summary>Dados comuns a cliente, fornecedor e entregador. Do cliente só o nome e o celular são obrigatórios.</summary>
public sealed class PessoaDados
{
    public string Nome { get; init; } = "";
    public string? NomeFantasia { get; init; }
    public string? Documento { get; init; }
    public string? InscricaoEstadual { get; init; }
    /// <summary>DDD e número. É o WhatsApp usado nos avisos.</summary>
    public string? Celular { get; init; }
    /// <summary>Residencial ou comercial.</summary>
    public string? Telefone { get; init; }
    public string? Email { get; init; }
    public string? Endereco { get; init; }
    public string? Numero { get; init; }
    public string? Complemento { get; init; }
    public string? Bairro { get; init; }
    public string? Cep { get; init; }
    public int? CidadeId { get; init; }
    public string? Uf { get; init; }
    /// <summary>Ponto do CEP. Serve para calcular a distância do leva-e-traz.</summary>
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
}

public enum Papel { CLIENTE, FORNECEDOR, ENTREGADOR }

public sealed class PessoaResumo
{
    public long Id { get; init; }
    public string Nome { get; init; } = "";
    public string? NomeFantasia { get; init; }
    public string? Documento { get; init; }
    public string? Email { get; init; }
    public string? Celular { get; init; }
    public string? Telefone { get; init; }
    public string? Cidade { get; init; }
    /// <summary>Só em cliente: "Onix ABC1D23, Biz".</summary>
    public string? Veiculos { get; init; }
    public DateTime? UltimaVisita { get; init; }
    public decimal ValorCorrida { get; init; }
    public bool Ativo { get; init; }
}

public sealed record ParceiroDto(long Id, PessoaDados Pessoa, string? Observacao, bool Ativo, decimal ValorCorrida = 0);

/// <summary>O que cabe em um cadastro feito com o carro esperando. O resto se completa depois.</summary>
public sealed record ClienteRapido(string Nome, string Celular);

public interface IPessoaRepository
{
    Task<Pagina<PessoaResumo>> ListarParceirosAsync(Papel papel, string? busca, bool incluirInativos, Paginacao pagina, CancellationToken ct);
    Task<ParceiroDto?> ObterParceiroAsync(Papel papel, long id, CancellationToken ct);
    Task<long?> IdPorDocumentoAsync(string documento, CancellationToken ct);
    /// <summary>Cliente ativo com este celular.</summary>
    Task<(long Id, string Nome)?> ClientePorCelularAsync(string celular, CancellationToken ct);
    Task<bool> TemPapelAsync(Papel papel, long id, CancellationToken ct);
    Task<long> SalvarPessoaAsync(long? id, PessoaDados pessoa, CancellationToken ct);
    Task SalvarParceiroAsync(Papel papel, long pessoaId, string? observacao, decimal valorCorrida, CancellationToken ct);
}

public sealed class PessoaDadosValidator : AbstractValidator<PessoaDados>
{
    public PessoaDadosValidator()
    {
        RuleFor(p => p.Nome).NotEmpty().Length(2, 150);
        RuleFor(p => p.NomeFantasia).MaximumLength(150);
        RuleFor(p => p.Documento).Must(Documento.Valido).When(p => !string.IsNullOrWhiteSpace(p.Documento)).WithMessage("CPF ou CNPJ inválido.");
        RuleFor(p => p.Celular).Must(Telefones.Celular).When(p => !string.IsNullOrWhiteSpace(p.Celular)).WithMessage("O celular deve ter DDD e 9 dígitos, como (11) 99999-0000.");
        RuleFor(p => p.Telefone).Must(Telefones.Valido).When(p => !string.IsNullOrWhiteSpace(p.Telefone)).WithMessage("O telefone deve ter DDD e 8 ou 9 dígitos.");
        RuleFor(p => p.Email).EmailAddress().MaximumLength(150).When(p => !string.IsNullOrWhiteSpace(p.Email));
        RuleFor(p => p.Cep).Must(c => Documento.SoDigitos(c)?.Length == 8).When(p => !string.IsNullOrWhiteSpace(p.Cep)).WithMessage("O CEP deve ter 8 dígitos.");
        RuleFor(p => p.InscricaoEstadual).MaximumLength(20);
        RuleFor(p => p.Endereco).MaximumLength(150);
        RuleFor(p => p.Numero).MaximumLength(10);
        RuleFor(p => p.Complemento).MaximumLength(80);
        RuleFor(p => p.Bairro).MaximumLength(80);
        RuleFor(p => p.Latitude).InclusiveBetween(-90, 90).When(p => p.Latitude is not null);
        RuleFor(p => p.Longitude).InclusiveBetween(-180, 180).When(p => p.Longitude is not null);
        RuleFor(p => p.Longitude).Must((p, o) => p.Latitude is null == o is null).WithMessage("Informe latitude e longitude juntas.");
    }
}

public sealed class ClienteRapidoValidator : AbstractValidator<ClienteRapido>
{
    public ClienteRapidoValidator()
    {
        RuleFor(c => c.Nome).NotEmpty().Length(2, 150).WithMessage("Informe o nome do cliente.");
        RuleFor(c => c.Celular).Must(Telefones.Celular).WithMessage("O celular deve ter DDD e 9 dígitos, como (11) 99999-0000.");
    }
}

public sealed record ListarParceiros(Papel Papel, string? Busca, bool IncluirInativos, Paginacao Pagina) : IQuery<Pagina<PessoaResumo>>;
public sealed record ObterParceiro(Papel Papel, long Id) : IQuery<ParceiroDto>;
public sealed record SalvarParceiro(Papel Papel, long? Id, PessoaDados Pessoa, string? Observacao, decimal ValorCorrida = 0) : ICommand<long>;

public sealed class SalvarParceiroValidator : AbstractValidator<SalvarParceiro>
{
    public SalvarParceiroValidator()
    {
        RuleFor(c => c.Pessoa).NotNull().SetValidator(new PessoaDadosValidator());
        RuleFor(c => c.Pessoa.Documento).NotEmpty().WithMessage("Informe o CNPJ ou CPF do fornecedor.").When(c => c.Papel == Papel.FORNECEDOR && c.Pessoa is not null);
        RuleFor(c => c.Pessoa.Celular).NotEmpty().WithMessage("Informe o celular do cliente.").When(c => c.Papel == Papel.CLIENTE && c.Pessoa is not null);
        RuleFor(c => c.ValorCorrida).GreaterThanOrEqualTo(0);
        RuleFor(c => c.Observacao).MaximumLength(2000);
    }
}

public sealed class PessoaHandlers(IPessoaRepository pessoas) :
    IRequestHandler<ListarParceiros, Resultado<Pagina<PessoaResumo>>>,
    IRequestHandler<ObterParceiro, Resultado<ParceiroDto>>,
    IRequestHandler<SalvarParceiro, Resultado<long>>
{
    public async Task<Resultado<Pagina<PessoaResumo>>> Handle(ListarParceiros q, CancellationToken ct) =>
        await pessoas.ListarParceirosAsync(q.Papel, q.Busca, q.IncluirInativos, q.Pagina, ct);

    public async Task<Resultado<ParceiroDto>> Handle(ObterParceiro q, CancellationToken ct) =>
        await pessoas.ObterParceiroAsync(q.Papel, q.Id, ct) is { } p ? p : Erro.NaoEncontrado(Nome(q.Papel));

    public async Task<Resultado<long>> Handle(SalvarParceiro c, CancellationToken ct)
    {
        if (c.Id is { } id && !await pessoas.TemPapelAsync(c.Papel, id, ct)) return Erro.NaoEncontrado(Nome(c.Papel));
        // O celular é por onde se acha o cliente: dois cadastros com o mesmo número dividiriam o histórico.
        if (c.Papel == Papel.CLIENTE && await pessoas.ClientePorCelularAsync(Documento.SoDigitos(c.Pessoa.Celular)!, ct) is { } dono && dono.Id != c.Id)
            return Erro.Conflito("celular_em_uso", $"Este celular já é de {dono.Nome}.");

        // Um documento já cadastrado com outro papel (ex.: cliente que vira fornecedor) reaproveita a pessoa.
        var alvo = c.Id;
        if (Documento.Normalizar(c.Pessoa.Documento) is { } documento && await pessoas.IdPorDocumentoAsync(documento, ct) is { } existente && existente != alvo)
        {
            if (alvo is not null || await pessoas.TemPapelAsync(c.Papel, existente, ct)) return Erro.Conflito("documento_em_uso", "Já existe um cadastro com este CPF ou CNPJ.");
            alvo = existente;
        }
        var pessoa = await pessoas.SalvarPessoaAsync(alvo, c.Pessoa, ct);
        await pessoas.SalvarParceiroAsync(c.Papel, pessoa, c.Observacao, c.ValorCorrida, ct);
        return pessoa;
    }

    private static string Nome(Papel papel) => papel switch { Papel.CLIENTE => "Cliente", Papel.FORNECEDOR => "Fornecedor", _ => "Entregador" };
}
