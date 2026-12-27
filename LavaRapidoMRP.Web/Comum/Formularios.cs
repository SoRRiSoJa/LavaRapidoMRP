using System.Text.Json;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.LevaETraz;

namespace LavaRapidoMRP.Web.Comum;

/// <summary>Quem está sendo atendido e em que carro: cadastro existente ou o mínimo para criar um na hora.</summary>
public sealed class QuemForm
{
    public long? ClienteId { get; set; }
    /// <summary>Só para mostrar de novo quem estava escolhido.</summary>
    public string? ClienteNome { get; set; }
    public string? NovoNome { get; set; }
    public string? NovoCelular { get; set; }

    public long? VeiculoId { get; set; }
    public string? Placa { get; set; }
    public string? Marca { get; set; }
    public string? Modelo { get; set; }
    public string? Cor { get; set; }
    public long CategoriaId { get; set; }

    public Atendido Atendido(bool comVeiculo) => new(
        ClienteId, comVeiculo ? VeiculoId : null,
        ClienteId is null && !(string.IsNullOrWhiteSpace(NovoNome) && string.IsNullOrWhiteSpace(NovoCelular)) ? new ClienteRapido(NovoNome ?? "", NovoCelular ?? "") : null,
        comVeiculo && VeiculoId is null ? new VeiculoDados { Placa = Placa, Marca = Marca, Modelo = Modelo ?? "", Cor = Cor, CategoriaId = CategoriaId } : null);
}

/// <summary>Combinação do leva e traz numa tela. Modo vazio quer dizer que o cliente vem e volta sozinho.</summary>
public sealed class LevaTrazForm
{
    public ModoLevaTraz? Modo { get; set; }
    public decimal? DistanciaKm { get; set; }
    public decimal? TaxaCombinada { get; set; }

    public LevaTrazPedido? Pedido => Modo is { } m ? new(m, DistanciaKm, TaxaCombinada) : null;
}

public static class Escolhidos
{
    /// <summary>Os serviços marcados chegam como JSON; a API valida produto, preço e estoque.</summary>
    public static List<ItemPedido> Ler(string? itens)
    {
        try { return JsonSerializer.Deserialize<List<ItemPedido>>(string.IsNullOrWhiteSpace(itens) ? "[]" : itens, ConfiguracaoApi.Json) ?? []; }
        catch (JsonException) { return []; }
    }
}

/// <summary>O que a lista de serviços precisa para abrir. Itens traz de volta a escolha quando o formulário é recusado.</summary>
public sealed record CatalogoForm(string? Itens, long? Categoria, bool SoMercadoria = false);
