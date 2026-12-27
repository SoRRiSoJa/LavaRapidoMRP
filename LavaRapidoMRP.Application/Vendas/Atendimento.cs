using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.Estoque;
using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Domain.Cadastros;
using LavaRapidoMRP.Domain.Fichas;
using LavaRapidoMRP.Domain.Vendas;

namespace LavaRapidoMRP.Application.Vendas;

/// <summary>
/// De quem e de que carro se trata. Cada um é achado pelo id ou cadastrado na hora; o cliente nunca pode faltar.
/// </summary>
public sealed record Atendido(long? ClienteId = null, long? VeiculoId = null, ClienteRapido? NovoCliente = null, VeiculoDados? NovoVeiculo = null);

public sealed class AtendidoValidator : AbstractValidator<Atendido>
{
    public AtendidoValidator()
    {
        RuleFor(a => a.NovoCliente!).SetValidator(new ClienteRapidoValidator()).When(a => a is { ClienteId: null, NovoCliente: not null });
        RuleFor(a => a.NovoVeiculo!).SetValidator(new VeiculoDadosValidator()).When(a => a is { VeiculoId: null, NovoVeiculo: not null });
    }
}

/// <summary>Como o carro entrou na loja.</summary>
public sealed record DadosEntrada(OrigemCheckIn Origem, string? PlacaLida = null, decimal? Confianca = null, int? Quilometragem = null, string? Avarias = null);

/// <summary>Passos comuns a balcão, check-in, agenda e leva-e-traz. Roda sempre dentro da transação de quem chama.</summary>
public sealed class AtendimentoServico(IVendaRepository vendas, IPessoaRepository pessoas, IVeiculoRepository veiculos, ICheckInRepository checkins, IAgendaRepository agendamentos, ICorridaRepository corridas,
    IFichaRepository fichas, IProdutoRepository produtos, EstoqueServico estoque, AgendaServico agenda, IRelogio relogio)
{
    public static readonly Erro SemCliente = Erro.Regra("cliente_obrigatorio", "Toda venda precisa de um cliente. Escolha um cadastro ou faça um novo.");

    public async Task<Resultado<long>> ClienteAsync(Atendido quem, CancellationToken ct)
    {
        if (quem.ClienteId is { } id) return await pessoas.TemPapelAsync(Papel.CLIENTE, id, ct) ? id : Erro.NaoEncontrado("Cliente");
        if (quem.NovoCliente is not { } novo) return SemCliente;
        // Quem já veio antes e não foi reconhecido: o celular aponta o cadastro certo.
        if (await pessoas.ClientePorCelularAsync(Documento.SoDigitos(novo.Celular)!, ct) is { } dono) return dono.Id;
        var pessoa = await pessoas.SalvarPessoaAsync(null, new PessoaDados { Nome = novo.Nome, Celular = novo.Celular }, ct);
        await pessoas.SalvarParceiroAsync(Papel.CLIENTE, pessoa, null, 0, ct);
        return pessoa;
    }

    /// <summary>Acha ou cadastra o veículo e o liga ao cliente. Nulo quando nenhum foi informado.</summary>
    public async Task<Resultado<VeiculoResumo?>> VeiculoAsync(Atendido quem, long clienteId, CancellationToken ct)
    {
        VeiculoResumo? veiculo;
        if (quem.VeiculoId is { } id) veiculo = await veiculos.ObterAsync(id, ct);
        else if (quem.NovoVeiculo is { } novo)
        {
            if (await veiculos.CategoriaAsync(novo.CategoriaId, ct) is null) return Erro.NaoEncontrado("Categoria de veículo");
            var existente = Placa.Normalizar(novo.Placa) is { } placa ? await veiculos.PorPlacaAsync(placa, ct) : null;
            veiculo = await veiculos.ObterAsync(await veiculos.SalvarAsync(existente?.Id, novo, ct), ct);
        }
        else return (VeiculoResumo?)null;
        if (veiculo is null) return Erro.NaoEncontrado("Veículo");
        await veiculos.VincularAsync(clienteId, veiculo.Id, ct);
        return veiculo;
    }

    /// <summary>Entrada do carro: abre a ordem de serviço, lança os itens e registra o check-in.</summary>
    public async Task<Resultado<long>> ReceberVeiculoAsync(long clienteId, VeiculoResumo veiculo, DadosEntrada entrada, IReadOnlyList<ItemCotado> itens, string? observacao, long? agendamentoId, decimal taxaLevaTraz, CancellationToken ct)
    {
        if (await vendas.AbertaDoVeiculoAsync(veiculo.Id, ct) is not null)
            return Erro.Conflito("veiculo_na_garagem", $"{veiculo.Modelo} {veiculo.Placa} já está em atendimento.");
        var minutos = itens.Sum(i => i.Minutos) + await vendas.MinutosNaFilaAsync(ct);
        var vendaId = await vendas.AbrirAsync(clienteId, veiculo.Id, veiculo.CategoriaId, await agenda.PreverAsync(minutos, ct), observacao, taxaLevaTraz, ct);
        if (await LancarAsync(vendaId, veiculo.CategoriaId, itens, ct) is { } erro) return erro;
        await checkins.InserirAsync(vendaId, veiculo.Id, clienteId, agendamentoId, entrada, ct);
        return vendaId;
    }

    /// <summary>Transforma o agendamento em atendimento, pelos preços combinados.</summary>
    public async Task<Resultado<long>> ReceberAgendadoAsync(long agendamentoId, DadosEntrada entrada, IReadOnlyList<ItemCotado>? extras, string? observacao, CancellationToken ct)
    {
        if (await agendamentos.TravarAsync(agendamentoId, ct) is not { } marcado) return Erro.NaoEncontrado("Agendamento");
        if (!marcado.Pendente) return Erro.Regra("situacao_invalida", "Este agendamento já foi encerrado.");
        var veiculo = (await veiculos.ObterAsync(marcado.VeiculoId, ct))!;
        var taxa = marcado.TaxaLevaTraz;
        if (entrada.Origem != OrigemCheckIn.BUSCA)
        {
            // O cliente trouxe o carro que seria buscado: a busca deixa de existir e sai da conta.
            foreach (var id in await corridas.AbertasAsync(agendamentoId, null, ct))
            {
                var corrida = (await corridas.TravarAsync(id, ct))!;
                if (corrida.Tipo != TipoCorrida.BUSCA) continue;
                if (corrida.Cancelar("O cliente trouxe o carro", relogio.Agora.UtcDateTime) is { Sucesso: false } falha) return falha.Erro!;
                await corridas.GravarAsync(corrida, ct);
                taxa -= await corridas.TaxaAsync(id, ct);
            }
        }
        var combinados = await agendamentos.ItensCotadosAsync(agendamentoId, ct);
        var venda = await ReceberVeiculoAsync(marcado.ClienteId, veiculo, entrada, [.. combinados, .. extras ?? []], observacao ?? marcado.Observacao, agendamentoId, taxa, ct);
        if (!venda.Sucesso) return venda;
        var chegada = marcado.Chegar(venda.Valor);
        if (!chegada.Sucesso) return chegada.Erro!;
        await agendamentos.GravarAsync(marcado, ct);
        await corridas.LigarVendaAsync(agendamentoId, venda.Valor, ct);
        return venda;
    }

    /// <summary>Grava os itens e baixa o estoque da composição de cada um.</summary>
    public async Task<Erro?> LancarAsync(long vendaId, long? categoriaId, IReadOnlyList<ItemCotado> itens, CancellationToken ct)
    {
        if (itens.Count == 0) return null;
        var grafo = await fichas.CarregarGrafoAsync(ct);
        foreach (var item in itens)
        {
            var itemId = await vendas.InserirItemAsync(vendaId, item, ct);
            var custo = await BaixarItemAsync(grafo, categoriaId, item.Produto.Id, itemId, item.Quantidade, item.Escolhas, ct);
            if (!custo.Sucesso) return custo.Erro;
            await vendas.GravarCustoAsync(itemId, Math.Round(custo.Valor / item.Quantidade, 6), ct);
        }
        return null;
    }

    /// <summary>Explode a composição, baixa o estoque e devolve o custo. Vale a ficha escolhida para o tipo do veículo ou, sem ela, a do serviço com o fator de consumo.</summary>
    public async Task<Resultado<decimal>> BaixarItemAsync(GrafoFichas grafo, long? categoriaId, long produtoId, long itemId, decimal quantidade, IReadOnlyList<Escolha> escolhas, CancellationToken ct)
    {
        var categoria = categoriaId is { } c ? await veiculos.CategoriaAsync(c, ct) : null;
        IEnumerable<(long Id, decimal Quantidade)> partes = escolhas.Count > 0 ? escolhas.Select(e => (e.ProdutoId, e.Quantidade * quantidade)) : [(produtoId, quantidade)];
        var excecoes = categoria is null ? new Dictionary<long, ExcecaoCategoria>() : await produtos.ExcecoesAsync([.. partes.Select(p => p.Id)], categoria.Id, ct);
        var total = new SortedDictionary<long, decimal>();
        foreach (var (id, qtde) in partes)
        {
            var consumos = grafo.Consumir(id, qtde, categoria, excecoes.GetValueOrDefault(id));
            if (!consumos.Sucesso) return consumos.Erro!;
            foreach (var consumo in consumos.Valor) total[consumo.ProdutoId] = total.GetValueOrDefault(consumo.ProdutoId) + consumo.Quantidade;
        }
        return await estoque.BaixarAsync([.. total.Select(t => new Consumo(t.Key, t.Value))], OrigemMovimento.VENDA, ct, vendaItemId: itemId);
    }

    public async Task<Resultado<Venda>> AbertaAsync(long id, CancellationToken ct)
    {
        if (await vendas.TravarAsync(id, ct) is not { } venda) return Erro.NaoEncontrado("Atendimento");
        return venda.ExigirAberta() is { } erro ? erro : venda;
    }

    /// <summary>Devolve o carro. Usado no balcão e no fim da corrida de devolução.</summary>
    public async Task<Resultado<Nada>> EntregarAsync(Venda venda, CancellationToken ct)
    {
        var entrega = venda.Entregar(relogio.Agora.UtcDateTime);
        if (!entrega.Sucesso) return entrega;
        await vendas.GravarEtapaAsync(venda, ct);
        await EncerrarSePuderAsync(venda.Id, ct);
        return Nada.Valor;
    }

    /// <summary>Fecha a venda quando o carro já saiu e não há saldo. Relê do banco: o pagamento pode ter acabado de entrar.</summary>
    public async Task<bool> EncerrarSePuderAsync(long vendaId, CancellationToken ct)
    {
        var venda = (await vendas.TravarAsync(vendaId, ct))!;
        if (!venda.Encerrar()) return false;
        await vendas.EncerrarAsync(venda, ct);
        return true;
    }
}
