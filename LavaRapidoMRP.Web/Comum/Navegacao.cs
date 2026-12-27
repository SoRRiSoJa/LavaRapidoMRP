using System.Security.Claims;

namespace LavaRapidoMRP.Web.Comum;

public sealed record Aba(string Url, string Nome);

/// <summary>Uma área do menu. O menu mostra só as áreas; as páginas de cada uma aparecem como abas.</summary>
public sealed record Area(string Nome, string Icone, Aba[] Abas, string? Prefixo = null)
{
    public string Url => Abas[0].Url;
}

public static class Navegacao
{
    private static readonly Area
        Hoje = new("Hoje", "chart-column", [new("/", "Hoje")]),
        PainelBsc = new("Painel BSC", "target", [new("/Bsc", "Metas do mês"), new("/Bsc/Metas", "Definir metas")]),
        Garagem = new("Garagem", "car", [new("/Garagem", "Agora"), new("/Garagem/Historico", "Histórico")]),
        Agenda = new("Agenda", "calendar", [new("/Agenda", "Agenda")]),
        Corridas = new("Leva e traz", "route", [new("/Corridas", "Leva e traz")]),
        Caixa = new("Caixa", "wallet", [new("/Caixa", "Caixa")]),
        Clientes = new("Clientes", "users", [new("/Pessoas/clientes", "Clientes"), new("/Veiculos", "Veículos")]),
        Servicos = new("Serviços", "droplets", [new("/Servicos", "Preços e tempos"), new("/Servicos/Fichas", "Fichas técnicas"), new("/Servicos/Producao", "Pré-preparo"), new("/Servicos/Combos", "Combos")]),
        Estoque = new("Estoque", "package", [new("/Estoque", "Saldos"), new("/Produtos", "Produtos"), new("/Estoque/Movimentos", "Movimentos"), new("/Notas", "Notas de entrada"), new("/Pessoas/fornecedores", "Fornecedores")]),
        Financeiro = new("Financeiro", "landmark", [new("/Financeiro/Pagar", "A pagar"), new("/Financeiro/Receber", "A receber")]),
        Relatorios = new("Relatórios", "file-text", [new("/Relatorios/Faturamento", "Faturamento"), new("/Relatorios/Ranking", "Serviços e produtos"), new("/Relatorios/Veiculos", "Tipos de veículo"), new("/Relatorios/LevaTraz", "Leva e traz"), new("/Relatorios/Fluxo", "Fluxo de caixa"), new("/Relatorios/Clientes", "Clientes por bairro")]),
        // O que se define uma vez e quase não muda fica junto, fora do caminho do dia a dia.
        AjustesDaCasa = new("Ajustes", "settings",
        [
            new("/Administracao/Parametros", "Estabelecimento"), new("/Administracao/Categorias", "Tipos de veículo"), new("/Administracao/Horarios", "Horários"), new("/Administracao/LevaTraz", "Preço do leva e traz"),
            new("/Administracao/Boxes", "Boxes"), new("/Pessoas/entregadores", "Motoristas"), new("/Cadastros/Grupos", "Grupos e categorias"), new("/Financeiro/Meios", "Formas de pagamento"),
            new("/Financeiro/Contas", "Contas correntes"), new("/Administracao/Usuarios", "Usuários"), new("/DadosPessoais", "Privacidade")
        ]);

    public static (Area[] Principais, Area? Ajustes) Para(ClaimsPrincipal usuario) => usuario.IsInRole("ADMINISTRADOR")
        ? ([Hoje, PainelBsc, Garagem, Agenda, Corridas, Caixa, Clientes, Servicos, Estoque, Financeiro, Relatorios], AjustesDaCasa)
        : ([Garagem, Agenda, Corridas, Caixa, Clientes], null);

    /// <summary>Atalhos da barra de baixo no celular: dois de cada lado do botão de entrada.</summary>
    public static (Area[] Antes, Area[] Depois) Polegar(ClaimsPrincipal usuario) => usuario.IsInRole("ADMINISTRADOR") ? ([Garagem, Agenda], [Hoje]) : ([Garagem, Agenda], [Caixa]);

    /// <summary>Área da página aberta. O endereço mais específico vence: /Financeiro/Contas é Ajustes, não Financeiro.</summary>
    public static Area? Atual(IEnumerable<Area> areas, string caminho) => areas
        .SelectMany(a => a.Abas.Select(b => b.Url).Append(a.Prefixo ?? a.Url).Select(url => (Area: a, Url: url)))
        .Where(x => Dentro(caminho, x.Url)).OrderByDescending(x => x.Url.Length).Select(x => x.Area).FirstOrDefault();

    public static bool Mesma(string caminho, string url) => caminho.TrimEnd('/').Equals(url.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    private static bool Dentro(string caminho, string url) => Mesma(caminho, url) || (url != "/" && caminho.StartsWith(url + "/", StringComparison.OrdinalIgnoreCase));
}
