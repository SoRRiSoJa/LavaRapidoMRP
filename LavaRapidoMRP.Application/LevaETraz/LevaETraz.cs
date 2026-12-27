using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Financeiro;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Financeiro;
using LavaRapidoMRP.Domain.LevaETraz;

namespace LavaRapidoMRP.Application.LevaETraz;

public sealed class CorridaResumo
{
    public long Id { get; init; }
    public TipoCorrida Tipo { get; init; }
    public StatusCorrida Status { get; init; }
    public long? AgendamentoId { get; init; }
    public long? VendaId { get; init; }
    public string Cliente { get; init; } = "";
    public string? Celular { get; init; }
    public string? Placa { get; init; }
    public string? Modelo { get; init; }
    public string Endereco { get; init; } = "";
    public string? Bairro { get; init; }
    public decimal DistanciaKm { get; init; }
    public decimal Taxa { get; init; }
    public DateTime PrometidaPara { get; init; }
    public DateTime? SaiuEm { get; init; }
    public DateTime? ConcluidaEm { get; init; }
    public string? Entregador { get; init; }
    public decimal Repasse { get; init; }
    public int Tentativas { get; init; }
    public string? Motivo { get; init; }
    /// <summary>Só faz sentido na devolução: o carro já está pronto para sair.</summary>
    public bool CarroPronto { get; init; }
    public decimal SaldoVenda { get; init; }
}

public sealed class EntregadorSituacao
{
    public long Id { get; init; }
    public string Nome { get; init; } = "";
    public string? Celular { get; init; }
    public decimal ValorCorrida { get; init; }
    public int EmRota { get; init; }
    public int CorridasAAcertar { get; init; }
    public decimal AAcertar { get; init; }
}

public sealed record PainelCorridas(IReadOnlyList<CorridaResumo> EmAndamento, IReadOnlyList<CorridaResumo> ConcluidasHoje, IReadOnlyList<EntregadorSituacao> Entregadores);

public sealed record EnderecoCliente(string? Endereco, string? Bairro, decimal? Latitude, decimal? Longitude);

/// <summary>Endereço e ponto aproximado do CEP, normalmente o meio da rua.</summary>
public sealed record EnderecoCep(string Cep, string? Endereco, string? Bairro, string? Cidade, string? Uf, decimal? Latitude, decimal? Longitude)
{
    /// <summary>Código IBGE, já no formato do cadastro. Nulo quando a cidade não foi reconhecida.</summary>
    public int? CidadeId { get; init; }
}

/// <summary>Consulta externa de CEP. Nulo quando não existe ou o serviço está fora do ar: o endereço pode ser digitado.</summary>
public interface IConsultaCep
{
    Task<EnderecoCep?> BuscarAsync(string cep, CancellationToken ct);
}

public interface ICorridaRepository
{
    Task<RegrasLevaTraz> RegrasAsync(CancellationToken ct);
    Task SalvarRegrasAsync(RegrasLevaTraz regras, CancellationToken ct);
    Task<Ponto?> LojaAsync(CancellationToken ct);
    Task<EnderecoCliente?> EnderecoAsync(long clienteId, CancellationToken ct);
    Task<int> VisitasAsync(long clienteId, int dias, CancellationToken ct);
    Task<PainelCorridas> PainelAsync(DateOnly hoje, CancellationToken ct);
    Task<Corrida?> TravarAsync(long id, CancellationToken ct);
    Task InserirAsync(TipoCorrida tipo, long? agendamentoId, long? vendaId, string endereco, string? bairro, decimal km, decimal taxa, DateTime prometidaPara, CancellationToken ct);
    Task GravarAsync(Corrida corrida, CancellationToken ct);
    Task LigarVendaAsync(long agendamentoId, long vendaId, CancellationToken ct);
    Task RemarcarAsync(long agendamentoId, TimeSpan busca, TimeSpan devolucao, CancellationToken ct);
    Task<IReadOnlyList<long>> AbertasAsync(long? agendamentoId, long? vendaId, CancellationToken ct);
    Task<decimal> TaxaAsync(long id, CancellationToken ct);
    Task<bool> PendenteDaVendaAsync(long vendaId, CancellationToken ct);
    Task<bool> EmRotaDaVendaAsync(long vendaId, CancellationToken ct);
    Task<decimal?> ValorCorridaAsync(long entregadorId, CancellationToken ct);
    Task<(string Nome, int Corridas, decimal Total)?> AAcertarAsync(long entregadorId, CancellationToken ct);
    Task MarcarAcertadasAsync(long entregadorId, long tituloId, CancellationToken ct);
}

public sealed class LevaTrazServico(ICorridaRepository corridas, IVendaRepository vendas, AgendaServico agenda, IRelogio relogio)
{
    public async Task<Resultado<Orcamento>> OrcarAsync(long? clienteId, LevaTrazPedido pedido, DateOnly dia, CancellationToken ct)
    {
        var regras = await corridas.RegrasAsync(ct);
        var km = pedido.DistanciaKm;
        if (km is null)
        {
            if (clienteId is not { } id || await corridas.EnderecoAsync(id, ct) is not { } e || Ponto.De(e.Latitude, e.Longitude) is not { } destino)
                return Erro.Regra("sem_distancia", "O endereço do cliente não tem localização. Informe a distância em km ou complete o CEP no cadastro.");
            if (await corridas.LojaAsync(ct) is not { } loja) return Erro.Regra("sem_ponto_da_loja", "Informe o CEP da loja em Administração, Estabelecimento, ou digite a distância.");
            km = CalculadoraLevaTraz.DistanciaPelasRuas(loja, destino, regras);
        }
        var visitas = clienteId is { } c ? await corridas.VisitasAsync(c, CalculadoraLevaTraz.DiasDeFrequencia, ct) : 0;
        return CalculadoraLevaTraz.Calcular(regras, pedido.Modo, km.Value, await agenda.PercentualOcupadoAsync(dia, ct), visitas);
    }

    public async Task AgendarAsync(long agendamentoId, long clienteId, ModoLevaTraz modo, Orcamento o, decimal taxa, DateTime inicioUtc, DateTime fimUtc, CancellationToken ct)
    {
        var e = await corridas.EnderecoAsync(clienteId, ct);
        var minutosPorCorrida = o.Minutos / o.Corridas;
        var partes = Domain.Vendas.Dinheiro.Parcelar(taxa, o.Corridas);
        var km = o.KmRodados / o.Corridas;
        if (modo is ModoLevaTraz.BUSCAR or ModoLevaTraz.BUSCAR_E_ENTREGAR)
            await corridas.InserirAsync(TipoCorrida.BUSCA, agendamentoId, null, Texto(e), e?.Bairro, km, partes[0], inicioUtc.AddMinutes(minutosPorCorrida), ct);
        if (modo is ModoLevaTraz.ENTREGAR or ModoLevaTraz.BUSCAR_E_ENTREGAR)
            await corridas.InserirAsync(TipoCorrida.DEVOLUCAO, agendamentoId, null, Texto(e), e?.Bairro, km, partes[^1], fimUtc.AddMinutes(-minutosPorCorrida / 2.0), ct);
    }

    /// <summary>Devolução combinada com o carro já na loja: a taxa entra na conta do atendimento.</summary>
    public async Task<Resultado<Nada>> CombinarDevolucaoAsync(Domain.Vendas.Venda venda, LevaTrazPedido pedido, CancellationToken ct)
    {
        if (venda.ExigirAlteravel() is { } erro) return erro;
        if (venda.VeiculoId is null) return Erro.Regra("sem_veiculo", "Esta venda não tem carro para devolver.");
        if (await corridas.PendenteDaVendaAsync(venda.Id, ct)) return Erro.Conflito("devolucao_existente", "Já existe uma devolução combinada para este carro.");
        var orcamento = await OrcarAsync(venda.ClienteId, pedido with { Modo = ModoLevaTraz.ENTREGAR }, relogio.Hoje, ct);
        if (!orcamento.Sucesso) return orcamento.Erro!;
        var o = orcamento.Valor;
        var taxa = pedido.TaxaCombinada ?? o.Taxa;
        var e = await corridas.EnderecoAsync(venda.ClienteId, ct);
        var pronto = venda.ProntaEm is not null ? relogio.Agora.UtcDateTime
            : await agenda.PreverAsync((int)Math.Ceiling(venda.Itens.Where(i => !i.Cancelado).Sum(i => i.Quantidade * i.DuracaoMin)), ct) ?? relogio.Agora.UtcDateTime;
        await corridas.InserirAsync(TipoCorrida.DEVOLUCAO, null, venda.Id, Texto(e), e?.Bairro, o.KmRodados, taxa, pronto.AddMinutes(o.Minutos / 2.0), ct);
        await vendas.SomarTaxaAsync(venda.Id, taxa, ct);
        return Nada.Valor;
    }

    public Task RemarcarAsync(long agendamentoId, TimeSpan inicio, TimeSpan fim, CancellationToken ct) => corridas.RemarcarAsync(agendamentoId, inicio, fim, ct);

    public async Task<Erro?> CancelarDoAgendamentoAsync(long agendamentoId, string motivo, CancellationToken ct) => await CancelarAsync(await corridas.AbertasAsync(agendamentoId, null, ct), motivo, ct);
    public async Task CancelarDaVendaAsync(long vendaId, string motivo, CancellationToken ct) => await CancelarAsync(await corridas.AbertasAsync(null, vendaId, ct), motivo, ct);

    private async Task<Erro?> CancelarAsync(IReadOnlyList<long> ids, string motivo, CancellationToken ct)
    {
        foreach (var id in ids)
        {
            var corrida = (await corridas.TravarAsync(id, ct))!;
            if (corrida.Status == StatusCorrida.EM_ROTA) return Erro.Regra("em_rota", "Há uma corrida em rota para este cliente. Conclua ou registre a falha antes.");
            if (corrida.Cancelar(motivo, relogio.Agora.UtcDateTime) is { Sucesso: false } r) return r.Erro;
            await corridas.GravarAsync(corrida, ct);
        }
        return null;
    }

    private static string Texto(EnderecoCliente? e) => string.IsNullOrWhiteSpace(e?.Endereco) ? "Endereço a confirmar com o cliente" : e.Endereco;
}

public sealed record BuscarCep(string Cep) : IQuery<EnderecoCep?>;
public sealed record ObterPainelCorridas : IQuery<PainelCorridas>;
public sealed record OrcarLevaTraz(long? ClienteId, LevaTrazPedido Pedido, DateOnly? Dia = null) : IQuery<Orcamento>;
public sealed record CombinarDevolucao(long VendaId, LevaTrazPedido Pedido) : ICommand<Nada>;
/// <summary>Sem entregador, quem dirige é a própria equipe e não há repasse.</summary>
public sealed record SairCorrida(long Id, long? EntregadorId = null) : ICommand<Nada>;
/// <summary>A busca concluída faz o check-in do carro; a devolução concluída entrega o carro.</summary>
public sealed record ConcluirCorrida(long Id) : ICommand<Nada>;
public sealed record FalharCorrida(long Id, string Motivo) : ICommand<Nada>;
public sealed record RepetirCorrida(long Id) : ICommand<Nada>;
/// <summary>Cancela a viagem e tira a parte dela da taxa.</summary>
public sealed record CancelarCorrida(long Id, string? Motivo) : ICommand<Nada>;
/// <summary>Paga as corridas concluídas do entregador: gera uma conta a pagar com vencimento hoje.</summary>
public sealed record AcertarEntregador(long EntregadorId, long MeioPagamentoId, bool Quitado = true, Guid? ChaveIdempotencia = null) : ICommand<decimal>, IIdempotente;
public sealed record ObterRegrasLevaTraz : IQuery<RegrasLevaTraz>;
public sealed record SalvarRegrasLevaTraz(RegrasLevaTraz Regras) : ICommand<Nada>;

public sealed class OrcarLevaTrazValidator : AbstractValidator<OrcarLevaTraz>
{
    public OrcarLevaTrazValidator() => RuleFor(c => c.Pedido).NotNull().SetValidator(new LevaTrazPedidoValidator());
}

public sealed class CombinarDevolucaoValidator : AbstractValidator<CombinarDevolucao>
{
    public CombinarDevolucaoValidator() => RuleFor(c => c.Pedido).NotNull().SetValidator(new LevaTrazPedidoValidator());
}

public sealed class FalharCorridaValidator : AbstractValidator<FalharCorrida>
{
    public FalharCorridaValidator() => RuleFor(c => c.Motivo).NotEmpty().Length(3, 200).WithMessage("Diga o que aconteceu.");
}

public sealed class AcertarEntregadorValidator : AbstractValidator<AcertarEntregador>
{
    public AcertarEntregadorValidator() => RuleFor(c => c.MeioPagamentoId).GreaterThan(0).WithMessage("Selecione a forma de pagamento.");
}

public sealed class SalvarRegrasLevaTrazValidator : AbstractValidator<SalvarRegrasLevaTraz>
{
    public SalvarRegrasLevaTrazValidator()
    {
        RuleFor(c => c.Regras).NotNull().ChildRules(r =>
        {
            r.RuleFor(x => x.Minimo).GreaterThanOrEqualTo(0);
            r.RuleFor(x => x.ValorKm).GreaterThanOrEqualTo(0);
            r.RuleFor(x => x.ValorMinuto).GreaterThanOrEqualTo(0);
            r.RuleFor(x => x.CustoKm).GreaterThanOrEqualTo(0);
            r.RuleFor(x => x.Velocidade).InclusiveBetween(5, 100);
            r.RuleFor(x => x.FatorRota).InclusiveBetween(1, 3);
            r.RuleFor(x => x.RaioKm).GreaterThan(0).LessThanOrEqualTo(500);
            r.RuleFor(x => x.OcupacaoAlta).InclusiveBetween(1, 100);
            r.RuleFor(x => x.OcupacaoBaixa).InclusiveBetween(0, 100).LessThan(x => x.OcupacaoAlta).WithMessage("A ocupação de dia vazio deve ser menor que a de dia cheio.");
            r.RuleFor(x => x.AcrescimoAlta).InclusiveBetween(0, 200);
            r.RuleFor(x => x.DescontoBaixa).InclusiveBetween(0, 90);
            r.RuleFor(x => x.DescontoVisita).InclusiveBetween(0, 90);
            r.RuleFor(x => x.DescontoVisitaMax).InclusiveBetween(0, 90);
        });
    }
}

public sealed class CorridaHandlers(ICorridaRepository corridas, IVendaRepository vendas, ITituloRepository titulos, IConsultaCep ceps, ICadastroRepository cadastros, LevaTrazServico servico,
    AtendimentoServico atendimento, IRelogio relogio) :
    IRequestHandler<BuscarCep, Resultado<EnderecoCep?>>,
    IRequestHandler<ObterPainelCorridas, Resultado<PainelCorridas>>,
    IRequestHandler<OrcarLevaTraz, Resultado<Orcamento>>,
    IRequestHandler<CombinarDevolucao, Resultado<Nada>>,
    IRequestHandler<SairCorrida, Resultado<Nada>>,
    IRequestHandler<ConcluirCorrida, Resultado<Nada>>,
    IRequestHandler<FalharCorrida, Resultado<Nada>>,
    IRequestHandler<RepetirCorrida, Resultado<Nada>>,
    IRequestHandler<CancelarCorrida, Resultado<Nada>>,
    IRequestHandler<AcertarEntregador, Resultado<decimal>>,
    IRequestHandler<ObterRegrasLevaTraz, Resultado<RegrasLevaTraz>>,
    IRequestHandler<SalvarRegrasLevaTraz, Resultado<Nada>>
{
    public async Task<Resultado<EnderecoCep?>> Handle(BuscarCep q, CancellationToken ct)
    {
        if (Documento.SoDigitos(q.Cep) is not { Length: 8 } cep || await ceps.BuscarAsync(cep, ct) is not { } e) return (EnderecoCep?)null;
        return e with { CidadeId = e is { Cidade: { } cidade, Uf: { } uf } ? await cadastros.CidadeIdAsync(cidade, uf, ct) : null };
    }

    public async Task<Resultado<PainelCorridas>> Handle(ObterPainelCorridas q, CancellationToken ct) => await corridas.PainelAsync(relogio.Hoje, ct);

    public Task<Resultado<Orcamento>> Handle(OrcarLevaTraz q, CancellationToken ct) => servico.OrcarAsync(q.ClienteId, q.Pedido, q.Dia ?? relogio.Hoje, ct);

    public async Task<Resultado<Nada>> Handle(CombinarDevolucao c, CancellationToken ct)
    {
        var aberta = await atendimento.AbertaAsync(c.VendaId, ct);
        return aberta.Sucesso ? await servico.CombinarDevolucaoAsync(aberta.Valor, c.Pedido, ct) : aberta.Erro!;
    }

    public async Task<Resultado<Nada>> Handle(SairCorrida c, CancellationToken ct)
    {
        if (await corridas.TravarAsync(c.Id, ct) is not { } corrida) return Erro.NaoEncontrado("Corrida");
        if (corrida.Tipo == TipoCorrida.DEVOLUCAO)
        {
            if (corrida.VendaId is not { } vendaId) return Erro.Regra("carro_nao_chegou", "O carro ainda não chegou à loja.");
            if ((await vendas.TravarAsync(vendaId, ct))!.Etapa != EtapaServico.PRONTO) return Erro.Regra("carro_nao_pronto", "O carro ainda não está pronto.");
        }
        decimal repasse = 0;
        if (c.EntregadorId is { } entregador)
        {
            if (await corridas.ValorCorridaAsync(entregador, ct) is not { } valor) return Erro.NaoEncontrado("Entregador");
            repasse = valor;
        }
        var r = corrida.Sair(c.EntregadorId, repasse, (await corridas.RegrasAsync(ct)).CustoKm, relogio.Agora.UtcDateTime);
        if (r.Sucesso) await corridas.GravarAsync(corrida, ct);
        return r;
    }

    public async Task<Resultado<Nada>> Handle(ConcluirCorrida c, CancellationToken ct)
    {
        if (await corridas.TravarAsync(c.Id, ct) is not { } corrida) return Erro.NaoEncontrado("Corrida");
        var r = corrida.Concluir(relogio.Agora.UtcDateTime);
        if (!r.Sucesso) return r;
        await corridas.GravarAsync(corrida, ct);
        if (corrida is { Tipo: TipoCorrida.BUSCA, AgendamentoId: { } agendamento, VendaId: null })
        {
            var entrada = await atendimento.ReceberAgendadoAsync(agendamento, new DadosEntrada(OrigemCheckIn.BUSCA), null, null, ct);
            return entrada.Sucesso ? Nada.Valor : entrada.Erro!;
        }
        if (corrida is not { Tipo: TipoCorrida.DEVOLUCAO, VendaId: { } vendaId }) return r;
        var aberta = await atendimento.AbertaAsync(vendaId, ct);
        return aberta.Sucesso ? await atendimento.EntregarAsync(aberta.Valor, ct) : aberta.Erro!;
    }

    public Task<Resultado<Nada>> Handle(FalharCorrida c, CancellationToken ct) => MudarAsync(c.Id, x => x.Falhar(c.Motivo.Trim()), ct);
    public Task<Resultado<Nada>> Handle(RepetirCorrida c, CancellationToken ct) => MudarAsync(c.Id, x => x.TentarDeNovo(), ct);

    public async Task<Resultado<Nada>> Handle(CancelarCorrida c, CancellationToken ct)
    {
        if (await corridas.TravarAsync(c.Id, ct) is not { } corrida) return Erro.NaoEncontrado("Corrida");
        var taxa = await corridas.TaxaAsync(c.Id, ct);
        if (corrida.VendaId is { } vendaId)
        {
            var aberta = await atendimento.AbertaAsync(vendaId, ct);
            if (!aberta.Sucesso) return aberta.Erro!;
            if (aberta.Valor.Total - taxa < aberta.Valor.Recebido) return Erro.Regra("abaixo_do_recebido", "A taxa desta corrida já foi paga pelo cliente.");
            await vendas.SomarTaxaAsync(vendaId, -taxa, ct);
        }
        else if (corrida.AgendamentoId is not null)
            return Erro.Regra("do_agendamento", "Esta corrida faz parte de um agendamento. Cancele o agendamento e marque outro sem leva e traz.");
        var r = corrida.Cancelar(c.Motivo, relogio.Agora.UtcDateTime);
        if (r.Sucesso) await corridas.GravarAsync(corrida, ct);
        return r;
    }

    public async Task<Resultado<decimal>> Handle(AcertarEntregador c, CancellationToken ct)
    {
        if (await corridas.AAcertarAsync(c.EntregadorId, ct) is not { Total: > 0 } acerto) return Erro.Regra("nada_a_acertar", "Este entregador não tem corridas a acertar.");
        if (await titulos.MeioAsync(c.MeioPagamentoId, ct) is not { } meio) return Erro.NaoEncontrado("Forma de pagamento");
        var titulo = Titulo.Lancar(TipoTitulo.PAGAR, acerto.Nome, $"Leva e traz: {acerto.Corridas} corrida(s)", null, relogio.Hoje, relogio.Hoje, acerto.Total, 0, 0, meio);
        if (!titulo.Sucesso) return titulo.Erro!;
        if (c.Quitado && titulo.Valor.Quitar(relogio.Hoje, acerto.Total, 0, 0, null) is { Sucesso: false } falha) return falha.Erro!;
        await corridas.MarcarAcertadasAsync(c.EntregadorId, await titulos.InserirAsync(titulo.Valor, ct), ct);
        return acerto.Total;
    }

    public async Task<Resultado<RegrasLevaTraz>> Handle(ObterRegrasLevaTraz q, CancellationToken ct) => await corridas.RegrasAsync(ct);

    public async Task<Resultado<Nada>> Handle(SalvarRegrasLevaTraz c, CancellationToken ct)
    {
        await corridas.SalvarRegrasAsync(c.Regras, ct);
        return Nada.Valor;
    }

    private async Task<Resultado<Nada>> MudarAsync(long id, Func<Corrida, Resultado<Nada>> mudanca, CancellationToken ct)
    {
        if (await corridas.TravarAsync(id, ct) is not { } corrida) return Erro.NaoEncontrado("Corrida");
        var r = mudanca(corrida);
        if (r.Sucesso) await corridas.GravarAsync(corrida, ct);
        return r;
    }
}
