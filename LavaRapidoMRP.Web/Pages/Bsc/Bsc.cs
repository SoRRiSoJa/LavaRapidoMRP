using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.Indicadores;
using LavaRapidoMRP.Web.Api;
using LavaRapidoMRP.Web.Comum;
using Microsoft.AspNetCore.Mvc;

namespace LavaRapidoMRP.Web.Pages;

/// <param name="Conta">Como o número é calculado.</param>
/// <param name="Acao">O que fazer quando está fora da meta.</param>
public sealed record TextoIndicador(string Nome, string Conta, string Acao, string Url, string Link);

public static class TextosBsc
{
    public static readonly (Perspectiva Perspectiva, string Nome, string Pergunta)[] Perspectivas =
    [
        (Perspectiva.FINANCEIRA, "Financeira", "O negócio se paga e cresce?"),
        (Perspectiva.CLIENTES, "Clientes", "Quem vem gosta e volta?"),
        (Perspectiva.PROCESSOS, "Processos internos", "O trabalho rende, sem atraso e sem desperdício?"),
        (Perspectiva.APRENDIZADO, "Aprendizado e crescimento", "O jeito de trabalhar está melhorando?")
    ];

    public static TextoIndicador De(Indicador i) => i switch
    {
        Indicador.FATURAMENTO => new("Faturamento", "Soma dos atendimentos encerrados no mês.", "Chame quem está sumido e preencha os horários vazios da semana.", "/", "Ver clientes sumidos"),
        Indicador.CONTAS_COBERTAS => new("Contas cobertas", "Vendas menos produtos usados e taxas de cartão, dividido pelas contas que vencem no mês. Em 100%, a casa empata. Compras com nota ficam fora, porque o produto já conta quando é usado. O seu próprio pagamento só entra se estiver lançado em contas a pagar.", "Reveja as contas do mês e os preços que deixam pouca sobra.", "/Financeiro/Pagar", "Ver contas a pagar"),
        Indicador.TICKET => new("Valor por carro", "Faturamento dos atendimentos com veículo, dividido pelo número de carros.", "Confira se os preços dos carros maiores acompanham o trabalho que dão.", "/Servicos", "Ver preços"),
        Indicador.RETORNO => new("Clientes que voltam", "De quem veio entre 60 e 31 dias atrás, a parte que voltou em até 30 dias.", "Escreva para quem passou da hora de voltar.", "/", "Ver clientes sumidos"),
        Indicador.CLIENTES_NOVOS => new("Clientes novos", "Quem encerrou o primeiro atendimento com carro no mês.", "Peça indicação a quem já gosta do serviço e veja de que bairros vêm os clientes.", "/Relatorios/Clientes", "Ver clientes por bairro"),
        Indicador.NO_PRAZO => new("Prontos na hora", "Carros prontos até a hora prometida, entre os que tinham hora.", "Prometa horários com mais folga nos dias cheios.", "/Garagem/Historico", "Ver histórico"),
        Indicador.GASTO_PRODUTOS => new("Gasto com produtos", "Custo previsto nas fichas para o que foi vendido, dividido pelo faturamento.", "Procure os serviços que gastam demais e reveja quantidade e preço.", "/Servicos/Fichas", "Ver fichas técnicas"),
        Indicador.TEMPO_BOX => new("Tempo no box", "Tempo medido, do início ao pronto, dividido pelo tempo previsto. Acima de 100%, demorou mais que o previsto.", "Compare o tempo previsto com o que você leva de verdade e acerte a duração dos serviços.", "/Servicos", "Ver tempos"),
        Indicador.ESPERA => new("Espera na fila", "Média de minutos entre a entrada do carro e o início da lavagem.", "Espace os horários e combine a chegada pela agenda.", "/Agenda", "Ver agenda"),
        Indicador.CUSTO_CONHECIDO => new("Serviços com custo conhecido", "Serviços e combos vendidos que tinham ficha com custo.", "Faça a ficha técnica dos serviços que ainda não têm.", "/Servicos/Fichas", "Ver fichas técnicas"),
        Indicador.AGENDADOS => new("Carros com hora marcada", "Carros atendidos que vieram pela agenda.", "Ofereça a próxima data na hora de entregar o carro.", "/Agenda/Novo", "Agendar"),
        Indicador.EXTRAS => new("Carros que levam algo a mais", "Carros com combo, ou com mais de um serviço ou produto.", "Ofereça um acabamento ou um combo na entrada do carro.", "/Servicos/Combos", "Ver combos"),
        _ => new(i.ToString(), "", "", "/", "")
    };

    public static string Valor(Indicador i, decimal? v) => v is not { } x ? "–" : i switch
    {
        Indicador.FATURAMENTO => x.ToString("C0", Formatos.Br).Replace(' ', '\u00a0'),
        Indicador.TICKET => x.Moeda(),
        Indicador.CLIENTES_NOVOS => x.ToString("0", Formatos.Br),
        Indicador.ESPERA => v.Minutos(),
        _ => x.ToString("0", Formatos.Br) + "%"
    };

    public static string Unidade(Indicador i) => i switch { Indicador.FATURAMENTO or Indicador.TICKET => "R$", Indicador.CLIENTES_NOVOS => "clientes", Indicador.ESPERA => "minutos", _ => "%" };

    public static string Nome(this SituacaoMeta s) => s switch { SituacaoMeta.NA_META => "Na meta", SituacaoMeta.PERTO => "Perto", SituacaoMeta.FORA => "Fora", SituacaoMeta.SEM_META => "Sem meta", _ => "Poucos dados" };
}

public sealed class BscModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public DateOnly? Mes { get; set; }
    public PainelBsc Painel { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        // Mês futuro ou endereço errado: mostra o atual.
        if (Mes > Formatos.Hoje || Mes?.Year < 2000) return Redirect("/Bsc");
        Painel = await Api.BscAsync(Mes, ct);
        return Page();
    }
}

public sealed class MetasModel(ILavaRapidoMRPApi api) : PaginaBase(api)
{
    public sealed class LinhaMeta
    {
        public Indicador Indicador { get; set; }
        public decimal? Valor { get; set; }
    }

    [BindProperty] public List<LinhaMeta> Metas { get; set; } = [];
    public PainelBsc Painel { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct)
    {
        Painel = await Api.BscAsync(null, ct);
        Metas = [.. Painel.Itens.Select(i => new LinhaMeta { Indicador = i.Indicador, Valor = i.Meta })];
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarMetasAsync(new SalvarMetas([.. Metas.Select(m => new MetaIndicador(m.Indicador, m.Valor))]), ct))))
        {
            TempData["Aviso"] = "Metas salvas.";
            return Redirect("/Bsc");
        }
        Painel = await Api.BscAsync(null, ct);
        return Page();
    }
}
