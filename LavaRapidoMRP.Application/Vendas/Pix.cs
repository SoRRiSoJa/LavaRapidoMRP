using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Domain.Financeiro;

namespace LavaRapidoMRP.Application.Vendas;

/// <summary>O que o cliente precisa para pagar por Pix. Mostrar ou enviar não registra o pagamento.</summary>
public sealed record PixCobranca(string CopiaECola, decimal Valor, string Recebedor, string Chave);

/// <summary>Sem valor, cobra tudo o que falta.</summary>
public sealed record ObterPix(long VendaId, decimal? Valor = null) : IQuery<PixCobranca>;

public sealed class PixHandlers(IVendaRepository vendas, ICadastroRepository cadastros) : IRequestHandler<ObterPix, Resultado<PixCobranca>>
{
    public async Task<Resultado<PixCobranca>> Handle(ObterPix q, CancellationToken ct)
    {
        if (await vendas.ObterAsync(q.VendaId, ct) is not { } venda) return Erro.NaoEncontrado("Atendimento");
        if (venda.Venda.Status != StatusVenda.ABERTA || venda.Saldo <= 0) return Erro.Regra("pix_sem_saldo", "Este atendimento não tem valor a receber.");
        var valor = Math.Round(q.Valor ?? venda.Saldo, 2);
        if (valor <= 0 || valor > venda.Saldo) return Erro.Regra("pix_valor", "O valor do Pix deve ser maior que zero e não passar do que falta receber.");
        var casa = await cadastros.ParametrosAsync(ct);
        if (casa.PixChave is not { } chave || casa.Cidade is not { } cidade) return Erro.Regra("pix_sem_chave", "Cadastre a chave Pix em Ajustes > Estabelecimento.");
        var recebedor = Pix.Limpar(casa.PixNome ?? casa.NomeFantasia, Pix.MaximoNome);
        return new PixCobranca(Pix.CopiaECola(chave, recebedor, cidade, valor), valor, recebedor, chave);
    }
}
