using System.Text;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Comum;

namespace LavaRapidoMRP.Web.Comum;

/// <summary>O recibo em texto, para a conversa do WhatsApp.</summary>
public static class Recibo
{
    public static string Texto(VendaDto d, ParametrosDto casa, PixCobranca? pix)
    {
        var v = d.Venda;
        var t = new StringBuilder($"*{casa.NomeFantasia}*\nRecibo do atendimento {v.Id}, {v.AbertaEm.DataHora()}\n{v.Cliente}\n");
        if (v.Modelo is not null) t.Append($"{v.Modelo}, {Formatos.Placa(v.Placa)}\n");
        t.Append('\n');
        foreach (var i in d.Itens.Where(i => !i.Cancelado)) t.Append($"{(i.Quantidade == 1 ? "" : $"{i.Quantidade.Qtd()} × ")}{i.Produto}: {i.Subtotal.Moeda()}\n");
        if (v.TaxaLevaTraz > 0) t.Append($"Leva e traz: {v.TaxaLevaTraz.Moeda()}\n");
        t.Append($"*Total: {d.Total.Moeda()}*\n");
        foreach (var p in d.Pagamentos) t.Append($"Pago em {p.MeioPagamento}: {p.Valor.Moeda()}\n");
        if (d.Saldo > 0) t.Append($"*A pagar: {d.Saldo.Moeda()}*\n");
        t.Append("Não é documento fiscal.");
        // O código fica por último e sozinho, para ser fácil de selecionar.
        if (pix is not null) t.Append($"\n\n*Pix de {pix.Valor.Moeda()}* para {pix.Recebedor}\nCopie o código abaixo e cole em Pix copia e cola, no aplicativo do seu banco:\n\n{pix.CopiaECola}");
        return t.Replace('\u00a0', ' ').ToString();
    }
}

/// <summary>O quadro do Pix: na hora de receber e no recibo.</summary>
public sealed record PixVista(PixCobranca? Pix, string? ZapRecibo, string? ZapCodigo, long? ClienteId, string? Aviso)
{
    public static PixVista De(VendaDto venda, ParametrosDto casa, PixCobranca pix) => new(pix,
        Formatos.WhatsApp(venda.Venda.Celular, Recibo.Texto(venda, casa, pix)), Formatos.WhatsApp(venda.Venda.Celular, pix.CopiaECola), venda.Venda.ClienteId, null);
}
