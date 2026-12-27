using LavaRapidoMRP.Domain.Comum;

namespace LavaRapidoMRP.Domain.Vendas;

public sealed class ItemVenda
{
    public long Id { get; init; }
    public long ProdutoId { get; init; }
    public TipoProduto Tipo { get; init; }
    public decimal Quantidade { get; init; }
    public decimal PrecoUnitario { get; init; }
    public int DuracaoMin { get; init; }
    public bool Cancelado { get; init; }

    public decimal Subtotal => Cancelado ? 0 : Dinheiro.Arredondar(Quantidade * PrecoUnitario);
}

/// <summary>
/// Ordem de serviço. O carro passa por FILA → LAVANDO → PRONTO → ENTREGUE; o dinheiro é outra conta, porque há quem pague antes e quem pague depois.
/// A venda fecha quando as duas terminam. Sem veículo é venda só de mercadoria: não tem etapa e fecha ao quitar.
/// </summary>
public sealed class Venda
{
    public long Id { get; init; }
    public long ClienteId { get; init; }
    public long? VeiculoId { get; init; }
    public long? CategoriaVeiculoId { get; init; }
    public long? BoxId { get; private set; }
    public StatusVenda Status { get; private set; }
    public EtapaServico? Etapa { get; private set; }
    public DateTime AbertaEm { get; init; }
    public DateTime? PrometidaPara { get; init; }
    public DateTime? IniciadaEm { get; private set; }
    public DateTime? ProntaEm { get; private set; }
    public DateTime? EntregueEm { get; private set; }
    public decimal Recebido { get; init; }
    public decimal TaxaLevaTraz { get; init; }
    public string? Motivo { get; private set; }
    public IReadOnlyList<ItemVenda> Itens { get; set; } = [];

    public decimal Total => Itens.Sum(i => i.Subtotal) + TaxaLevaTraz;
    public decimal Saldo => Total - Recebido;
    /// <summary>O carro já saiu (ou não havia carro): falta só o dinheiro.</summary>
    public bool PodeEncerrar => Etapa is null or EtapaServico.ENTREGUE;

    public Erro? ExigirAberta() => Status == StatusVenda.ABERTA ? null : Erro.Regra("venda_encerrada", "Este atendimento já foi encerrado.");

    public Erro? ExigirAlteravel() => ExigirAberta() ?? (Etapa == EtapaServico.ENTREGUE
        ? Erro.Regra("carro_entregue", "O carro já foi entregue. Abra outro atendimento para lançar mais itens.")
        : null);

    public Resultado<Nada> Iniciar(long boxId, DateTime agora)
    {
        if (ExigirAberta() is { } erro) return erro;
        if (Etapa != EtapaServico.FILA) return Invalida("Só um carro que está na fila pode entrar no box.");
        if (!Itens.Any(i => !i.Cancelado)) return Erro.Regra("sem_itens", "Lance ao menos um serviço antes de começar.");
        (Etapa, BoxId, IniciadaEm) = (EtapaServico.LAVANDO, boxId, agora);
        return Nada.Valor;
    }

    public Resultado<Nada> Concluir(DateTime agora)
    {
        if (ExigirAberta() is { } erro) return erro;
        if (Etapa != EtapaServico.LAVANDO) return Invalida("Só um carro que está no box pode ficar pronto.");
        (Etapa, ProntaEm) = (EtapaServico.PRONTO, agora);
        return Nada.Valor;
    }

    /// <summary>Toque errado ou retrabalho. Do pronto volta ao mesmo box; do box, à fila.</summary>
    public Resultado<Nada> Voltar()
    {
        if (ExigirAberta() is { } erro) return erro;
        switch (Etapa)
        {
            case EtapaServico.LAVANDO: (Etapa, BoxId, IniciadaEm) = (EtapaServico.FILA, null, null); return Nada.Valor;
            case EtapaServico.PRONTO: (Etapa, ProntaEm) = (EtapaServico.LAVANDO, null); return Nada.Valor;
            default: return Invalida("Este atendimento não pode voltar de etapa.");
        }
    }

    /// <summary>Entregar sem receber é permitido: o saldo continua em aberto e a venda não fecha.</summary>
    public Resultado<Nada> Entregar(DateTime agora)
    {
        if (ExigirAberta() is { } erro) return erro;
        if (Etapa != EtapaServico.PRONTO) return Invalida("O carro ainda não está pronto.");
        (Etapa, EntregueEm) = (EtapaServico.ENTREGUE, agora);
        return Nada.Valor;
    }

    public bool Encerrar()
    {
        if (Status != StatusVenda.ABERTA || !PodeEncerrar || Saldo != 0 || Total == 0) return false;
        Status = StatusVenda.FECHADA;
        return true;
    }

    /// <summary>Depois que a lavagem começa o produto já foi gasto, e por isso não volta ao estoque.</summary>
    public bool DevolveEstoque => Etapa is null or EtapaServico.FILA;

    public Resultado<Nada> Cancelar(string motivo)
    {
        if (ExigirAlteravel() is { } erro) return erro;
        if (Recebido > 0) return Erro.Regra("ja_recebido", $"Já foram recebidos R$ {Recebido:N2}. Atendimento com pagamento não pode ser cancelado.");
        (Status, Motivo) = (StatusVenda.CANCELADA, motivo);
        return Nada.Valor;
    }

    /// <summary>Item que ainda pode ser alterado.</summary>
    public Resultado<ItemVenda> ItemAlteravel(long itemId)
    {
        if (ExigirAlteravel() is { } erro) return erro;
        var item = Itens.FirstOrDefault(i => i.Id == itemId && !i.Cancelado);
        return item is null ? Erro.NaoEncontrado("Item") : item;
    }

    /// <summary>
    /// Impede que o total fique abaixo do que o cliente já pagou.
    /// </summary>
    public Erro? ValidarReducao(ItemVenda item, decimal novaQuantidade)
    {
        var novoTotal = Total - item.Subtotal + Dinheiro.Arredondar(novaQuantidade * item.PrecoUnitario);
        return novoTotal < Recebido
            ? Erro.Regra("abaixo_do_recebido", $"O total ficaria abaixo do valor já recebido (R$ {Recebido:N2}).")
            : null;
    }

    private static Erro Invalida(string mensagem) => Erro.Regra("etapa_invalida", mensagem);
}

public static class Dinheiro
{
    public static decimal Arredondar(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    /// <summary>Divide em parcelas; a diferença de centavos fica na última.</summary>
    public static IReadOnlyList<decimal> Parcelar(decimal valor, int parcelas)
    {
        var parcela = Math.Floor(valor / parcelas * 100) / 100;
        var lista = Enumerable.Repeat(parcela, parcelas).ToArray();
        lista[^1] = valor - parcela * (parcelas - 1);
        return lista;
    }
}
