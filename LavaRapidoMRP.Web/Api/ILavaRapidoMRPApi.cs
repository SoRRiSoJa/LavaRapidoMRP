using LavaRapidoMRP.Application.Agenda;
using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Caixas;
using LavaRapidoMRP.Application.Comum;
using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Application.Estoque;
using LavaRapidoMRP.Application.Fichas;
using LavaRapidoMRP.Application.Financeiro;
using LavaRapidoMRP.Application.LevaETraz;
using LavaRapidoMRP.Application.Notas;
using LavaRapidoMRP.Application.Privacidade;
using LavaRapidoMRP.Application.Produtos;
using LavaRapidoMRP.Application.Relatorios;
using LavaRapidoMRP.Application.Seguranca;
using LavaRapidoMRP.Application.Veiculos;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.LevaETraz;
using Refit;

namespace LavaRapidoMRP.Web.Api;

/// <summary>
/// Toda a API do LavaRapidoMRP, por área. O Refit gera a implementação na compilação.
/// Falha vira exceção (ver <see cref="ConfiguracaoApi"/>); em comandos, <see cref="Chamadas.Tentar{T}"/> a transforma em Resultado.
/// </summary>
public interface ILavaRapidoMRPApi : ISegurancaApi, ICadastrosApi, IProdutosApi, IEstoqueApi, INotasApi, IFinanceiroApi, ICaixaApi, IVeiculosApi, IGaragemApi, IAgendaApi, ILevaTrazApi, IPrivacidadeApi, IRelatoriosApi;

public interface ISegurancaApi
{
    [Post("/auth/login")] Task<SessaoDto> EntrarAsync([Body] Entrar comando, CancellationToken ct);
    [Get("/usuarios")] Task<IReadOnlyList<UsuarioDto>> UsuariosAsync(CancellationToken ct);
    [Post("/usuarios")] Task<long> CriarUsuarioAsync([Body] SalvarUsuario comando, CancellationToken ct);
    [Put("/usuarios/{id}")] Task<long> AlterarUsuarioAsync(long id, [Body] SalvarUsuario comando, CancellationToken ct);
}

public interface ICadastrosApi
{
    /// <param name="papel">clientes, fornecedores ou entregadores.</param>
    [Get("/{papel}")] Task<Pagina<PessoaResumo>> PessoasAsync(string papel, string? busca, bool inativos, int pagina, int tamanho, CancellationToken ct);
    [Get("/{papel}/{id}")] Task<ParceiroDto> ParceiroAsync(string papel, long id, CancellationToken ct);
    [Post("/{papel}")] Task<long> CriarParceiroAsync(string papel, [Body] SalvarParceiro comando, CancellationToken ct);
    [Put("/{papel}/{id}")] Task<long> AlterarParceiroAsync(string papel, long id, [Body] SalvarParceiro comando, CancellationToken ct);

    [Get("/estados")] Task<IReadOnlyList<EstadoDto>> EstadosAsync(CancellationToken ct);
    [Get("/estados/{uf}/cidades")] Task<IReadOnlyList<ItemLista>> CidadesAsync(string uf, CancellationToken ct);
    [Get("/bancos")] Task<IReadOnlyList<ItemLista>> BancosAsync(CancellationToken ct);

    [Get("/categorias")] Task<IReadOnlyList<ItemLista>> CategoriasAsync(CancellationToken ct);
    [Post("/categorias")] Task<long> CriarCategoriaAsync([Body] SalvarCategoria comando, CancellationToken ct);
    [Put("/categorias/{id}")] Task<long> AlterarCategoriaAsync(long id, [Body] SalvarCategoria comando, CancellationToken ct);
    [Delete("/categorias/{id}")] Task ExcluirCategoriaAsync(long id, CancellationToken ct);

    [Get("/grupos")] Task<IReadOnlyList<GrupoDto>> GruposAsync(CancellationToken ct);
    [Post("/grupos")] Task<long> CriarGrupoAsync([Body] SalvarGrupo comando, CancellationToken ct);
    [Put("/grupos/{id}")] Task<long> AlterarGrupoAsync(long id, [Body] SalvarGrupo comando, CancellationToken ct);
    [Delete("/grupos/{id}")] Task ExcluirGrupoAsync(long id, CancellationToken ct);

    [Get("/contas-correntes")] Task<IReadOnlyList<ContaCorrenteDto>> ContasAsync(CancellationToken ct);
    [Post("/contas-correntes")] Task<long> CriarContaAsync([Body] SalvarContaCorrente comando, CancellationToken ct);
    [Put("/contas-correntes/{id}")] Task<long> AlterarContaAsync(long id, [Body] SalvarContaCorrente comando, CancellationToken ct);

    [Get("/meios-pagamento")] Task<IReadOnlyList<MeioPagamentoDto>> MeiosAsync(CancellationToken ct);
    [Post("/meios-pagamento")] Task<long> CriarMeioAsync([Body] SalvarMeioPagamento comando, CancellationToken ct);
    [Put("/meios-pagamento/{id}")] Task<long> AlterarMeioAsync(long id, [Body] SalvarMeioPagamento comando, CancellationToken ct);


    [Get("/boxes")] Task<IReadOnlyList<BoxDto>> BoxesAsync(CancellationToken ct);
    [Post("/boxes")] Task<long> CriarBoxAsync([Body] SalvarBox comando, CancellationToken ct);
    [Put("/boxes/{id}")] Task<long> AlterarBoxAsync(long id, [Body] SalvarBox comando, CancellationToken ct);

    [Get("/ceps/{cep}")] Task<EnderecoCep?> CepAsync(string cep, CancellationToken ct);

    [Get("/parametros")] Task<ParametrosDto> ParametrosAsync(CancellationToken ct);
    [Put("/parametros")] Task SalvarParametrosAsync([Body] ParametrosDto dados, CancellationToken ct);
    [Put("/cadastros/{cadastro}/{id}/ativo")] Task AlterarAtivoAsync(Cadastro cadastro, long id, [Body] bool ativo, CancellationToken ct);
}

public interface IProdutosApi
{
    [Get("/produtos")]
    Task<Pagina<ProdutoResumo>> ProdutosAsync(string? busca, [Query(CollectionFormat.Multi)] TipoProduto[]? tipos, long? grupoId, bool inativos, bool estoqueBaixo, int pagina, int tamanho, CancellationToken ct);
    [Get("/produtos/{id}")] Task<ProdutoDados> ProdutoAsync(long id, CancellationToken ct);
    [Post("/produtos")] Task<long> CriarProdutoAsync([Body] ProdutoDados dados, CancellationToken ct);
    [Put("/produtos/{id}")] Task<long> AlterarProdutoAsync(long id, [Body] ProdutoDados dados, CancellationToken ct);

    [Get("/fichas-tecnicas")] Task<IReadOnlyList<FichaResumo>> FichasAsync(string? busca, TipoProduto? tipo, CancellationToken ct);
    [Get("/fichas-tecnicas/{produtoId}")] Task<FichaDto> FichaAsync(long produtoId, CancellationToken ct);
    [Post("/fichas-tecnicas")] Task<long> CriarFichaAsync([Body] CriarFicha comando, CancellationToken ct);
    [Put("/fichas-tecnicas/{produtoId}/nome")] Task RenomearFichaAsync(long produtoId, [Body] RenomearFicha comando, CancellationToken ct);
    [Delete("/fichas-tecnicas/{produtoId}")] Task ExcluirFichaAsync(long produtoId, CancellationToken ct);
    [Get("/produtos/{produtoId}/custos")] Task<IReadOnlyList<CustoPorTipo>> CustosPorTipoAsync(long produtoId, CancellationToken ct);
    [Put("/fichas-tecnicas/{produtoId}")] Task<long> SalvarFichaAsync(long produtoId, [Body] SalvarFicha comando, CancellationToken ct);
    [Get("/producoes")] Task<Pagina<ProducaoDto>> ProducoesAsync(int pagina, CancellationToken ct);
    [Post("/producoes")] Task<long> ProduzirAsync([Body] RegistrarProducao comando, CancellationToken ct);
    [Get("/combos/{produtoId}")] Task<ComboDto> ComboAsync(long produtoId, CancellationToken ct);
    [Put("/combos/{produtoId}")] Task SalvarComboAsync(long produtoId, [Body] SalvarCombo comando, CancellationToken ct);
}

public interface IEstoqueApi
{
    [Get("/estoque/movimentos")]
    Task<Pagina<MovimentoDto>> MovimentosAsync(long? produtoId, OrigemMovimento? origem, [Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, int pagina, CancellationToken ct);
    [Post("/estoque/ajustes")] Task AjustarEstoqueAsync([Body] AjustarEstoque comando, CancellationToken ct);
}

public interface INotasApi
{
    [Get("/notas")]
    Task<Pagina<NotaResumo>> NotasAsync(string? busca, [Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, int pagina, CancellationToken ct);
    [Get("/notas/{id}")] Task<NotaDto> NotaAsync(long id, CancellationToken ct);
    [Post("/notas")] Task<long> ReceberNotaAsync([Body] ReceberNota comando, CancellationToken ct);
    [Get("/notas/importacoes")] Task<IReadOnlyList<ImportacaoResumo>> ImportacoesAsync(CancellationToken ct);
    [Multipart, Post("/notas/importacoes")] Task<Guid> ImportarXmlAsync([AliasAs("arquivo")] StreamPart arquivo, CancellationToken ct);
    [Get("/notas/importacoes/{id}")] Task<PreviaImportacao> PreviaAsync(Guid id, CancellationToken ct);
    [Post("/notas/importacoes/{id}/confirmar")] Task<long> ConfirmarImportacaoAsync(Guid id, [Body] ConfirmarImportacao comando, CancellationToken ct);
    [Delete("/notas/importacoes/{id}")] Task DescartarImportacaoAsync(Guid id, CancellationToken ct);
}

public interface IFinanceiroApi
{
    [Get("/titulos")]
    Task<ListaTitulos> TitulosAsync(TipoTitulo tipo, StatusTitulo? status, long? contaCorrenteId, string? busca, [Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, int pagina, CancellationToken ct);
    [Post("/titulos")] Task<int> LancarTituloAsync([Body] LancarTitulo comando, CancellationToken ct);
    [Post("/titulos/{id}/quitar")] Task QuitarTituloAsync(long id, [Body] QuitarTitulo comando, CancellationToken ct);
    [Post("/titulos/{id}/cancelar")] Task CancelarTituloAsync(long id, CancellationToken ct);
}

public interface ICaixaApi
{
    [Get("/caixa/atual")] Task<CaixaDto?> CaixaAtualAsync(CancellationToken ct);
    [Get("/caixa/{id}")] Task<CaixaDto> CaixaAsync(long id, CancellationToken ct);
    [Get("/caixa")] Task<Pagina<CaixaResumo>> CaixasAsync(int pagina, CancellationToken ct);
    [Post("/caixa/abrir")] Task<long> AbrirCaixaAsync([Body] AbrirCaixa comando, CancellationToken ct);
    [Post("/caixa/movimentos")] Task MovimentarCaixaAsync([Body] MovimentarCaixa comando, CancellationToken ct);
    [Post("/caixa/fechar")] Task<CaixaDto> FecharCaixaAsync([Body] FecharCaixa comando, CancellationToken ct);
    [Post("/caixa/{id}/conferir")] Task ConferirCaixaAsync(long id, CancellationToken ct);
}

public interface IVeiculosApi
{
    [Get("/categorias-veiculo")] Task<IReadOnlyList<CategoriaVeiculoDto>> CategoriasVeiculoAsync(CancellationToken ct);
    [Post("/categorias-veiculo")] Task<long> CriarCategoriaVeiculoAsync([Body] SalvarCategoriaVeiculo comando, CancellationToken ct);
    [Put("/categorias-veiculo/{id}")] Task<long> AlterarCategoriaVeiculoAsync(long id, [Body] SalvarCategoriaVeiculo comando, CancellationToken ct);

    [Get("/veiculos")] Task<Pagina<VeiculoResumo>> VeiculosAsync(string? busca, long? clienteId, bool inativos, int pagina, int tamanho, CancellationToken ct);
    [Get("/veiculos/{id}")] Task<VeiculoDto> VeiculoAsync(long id, CancellationToken ct);
    [Post("/veiculos")] Task<long> CriarVeiculoAsync([Body] SalvarVeiculo comando, CancellationToken ct);
    [Put("/veiculos/{id}")] Task<long> AlterarVeiculoAsync(long id, [Body] SalvarVeiculo comando, CancellationToken ct);
    [Put("/veiculos/{id}/clientes/{clienteId}")] Task VincularVeiculoAsync(long id, long clienteId, CancellationToken ct);
    [Delete("/veiculos/{id}/clientes/{clienteId}")] Task DesvincularVeiculoAsync(long id, long clienteId, CancellationToken ct);
    [Get("/clientes/{id}/visitas")] Task<IReadOnlyList<VisitaDto>> VisitasClienteAsync(long id, CancellationToken ct);
}

public interface IGaragemApi
{
    [Get("/check-ins/placas/{placa}")] Task<IdentificacaoPlaca> IdentificarPlacaAsync(string placa, CancellationToken ct);
    [Multipart, Post("/check-ins/leitura")] Task<IdentificacaoPlaca> LerPlacaAsync([AliasAs("foto")] StreamPart foto, CancellationToken ct);
    [Post("/check-ins")] Task<long> FazerCheckInAsync([Body] FazerCheckIn comando, CancellationToken ct);

    [Get("/garagem")] Task<GaragemDto> GaragemAsync(CancellationToken ct);
    [Get("/catalogo")] Task<IReadOnlyList<ItemCatalogo>> CatalogoAsync(long? categoriaVeiculoId, CancellationToken ct);
    [Get("/vendas")] Task<Pagina<VendaResumo>> VendasAsync(string? busca, StatusVenda? status, [Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, int pagina, CancellationToken ct);
    [Get("/vendas/{id}")] Task<VendaDto> VendaAsync(long id, CancellationToken ct);
    [Get("/vendas/{id}/pix")] Task<PixCobranca> PixAsync(long id, decimal? valor, CancellationToken ct);
    [Post("/vendas")] Task<long> AbrirVendaAsync([Body] AbrirVendaBalcao comando, CancellationToken ct);
    [Post("/vendas/{id}/itens")] Task LancarItensAsync(long id, [Body] LancarItens comando, CancellationToken ct);
    [Put("/vendas/{id}/itens/{itemId}/quantidade")] Task AlterarQuantidadeAsync(long id, long itemId, [Body] decimal quantidade, CancellationToken ct);
    [Delete("/vendas/{id}/itens/{itemId}")] Task CancelarItemAsync(long id, long itemId, CancellationToken ct);
    [Post("/vendas/{id}/iniciar")] Task IniciarServicoAsync(long id, [Body] IniciarServico comando, CancellationToken ct);
    [Post("/vendas/{id}/concluir")] Task ConcluirServicoAsync(long id, CancellationToken ct);
    [Post("/vendas/{id}/voltar")] Task VoltarEtapaAsync(long id, CancellationToken ct);
    [Post("/vendas/{id}/entregar")] Task EntregarVeiculoAsync(long id, CancellationToken ct);
    [Post("/vendas/{id}/cancelar")] Task CancelarVendaAsync(long id, [Body] CancelarVenda comando, CancellationToken ct);
    [Post("/vendas/{id}/pagamentos")] Task<PagamentoRealizado> PagarAsync(long id, [Body] RegistrarPagamento comando, CancellationToken ct);
    [Post("/vendas/{id}/devolucao")] Task CombinarDevolucaoAsync(long id, [Body] LevaTrazPedido pedido, CancellationToken ct);
}

public interface IAgendaApi
{
    [Get("/agenda")] Task<AgendaDto> AgendaAsync([Query(Format = "yyyy-MM-dd")] DateOnly de, [Query(Format = "yyyy-MM-dd")] DateOnly ate, CancellationToken ct);
    [Post("/agenda/horarios")] Task<HorariosLivres> HorariosAsync([Body] BuscarHorarios consulta, CancellationToken ct);
    [Get("/agenda/agendamentos/{id}")] Task<AgendamentoDto> AgendamentoAsync(long id, CancellationToken ct);
    [Post("/agenda/agendamentos")] Task<long> AgendarAsync([Body] CriarAgendamento comando, CancellationToken ct);
    [Put("/agenda/agendamentos/{id}/horario")] Task RemarcarAsync(long id, [Body] RemarcarAgendamento comando, CancellationToken ct);
    [Post("/agenda/agendamentos/{id}/confirmar")] Task ConfirmarAgendamentoAsync(long id, CancellationToken ct);
    [Post("/agenda/agendamentos/{id}/cancelar")] Task CancelarAgendamentoAsync(long id, [Body] CancelarAgendamento comando, CancellationToken ct);
    [Post("/agenda/agendamentos/{id}/falta")] Task RegistrarFaltaAsync(long id, CancellationToken ct);
    [Get("/agenda/configuracao")] Task<ConfiguracaoAgenda> ConfiguracaoAgendaAsync(CancellationToken ct);
    [Put("/agenda/configuracao")] Task SalvarConfiguracaoAgendaAsync([Body] SalvarConfiguracaoAgenda comando, CancellationToken ct);
    [Put("/agenda/bloqueios/{data}")] Task BloquearDiaAsync(string data, [Body] BloquearDia comando, CancellationToken ct);
    [Delete("/agenda/bloqueios/{data}")] Task DesbloquearDiaAsync(string data, CancellationToken ct);
}

public interface ILevaTrazApi
{
    [Get("/leva-e-traz/corridas")] Task<PainelCorridas> CorridasAsync(CancellationToken ct);
    [Post("/leva-e-traz/orcamento")] Task<Orcamento> OrcarLevaTrazAsync([Body] OrcarLevaTraz consulta, CancellationToken ct);
    [Post("/leva-e-traz/corridas/{id}/sair")] Task SairCorridaAsync(long id, [Body] SairCorrida comando, CancellationToken ct);
    [Post("/leva-e-traz/corridas/{id}/concluir")] Task ConcluirCorridaAsync(long id, CancellationToken ct);
    [Post("/leva-e-traz/corridas/{id}/falhar")] Task FalharCorridaAsync(long id, [Body] FalharCorrida comando, CancellationToken ct);
    [Post("/leva-e-traz/corridas/{id}/repetir")] Task RepetirCorridaAsync(long id, CancellationToken ct);
    [Post("/leva-e-traz/corridas/{id}/cancelar")] Task CancelarCorridaAsync(long id, [Body] CancelarCorrida comando, CancellationToken ct);
    [Post("/leva-e-traz/entregadores/{id}/acerto")] Task<decimal> AcertarEntregadorAsync(long id, [Body] AcertarEntregador comando, CancellationToken ct);
    [Get("/leva-e-traz/regras")] Task<RegrasLevaTraz> RegrasLevaTrazAsync(CancellationToken ct);
    [Put("/leva-e-traz/regras")] Task SalvarRegrasLevaTrazAsync([Body] RegrasLevaTraz regras, CancellationToken ct);
}

public interface IPrivacidadeApi
{
    [Get("/privacidade/aviso")] Task<AvisoPrivacidade> AvisoPrivacidadeAsync(CancellationToken ct);
    [Get("/privacidade")] Task<PainelPrivacidade> PrivacidadeAsync(CancellationToken ct);
    [Post("/privacidade/pessoas/{id}/exportacao")] Task<DadosTitular> ExportarPessoaAsync(long id, CancellationToken ct);
    [Post("/privacidade/pessoas/{id}/eliminacao")] Task EliminarPessoaAsync(long id, CancellationToken ct);
    [Post("/privacidade/clientes-inativos/eliminacao")] Task<int> EliminarInativosAsync(CancellationToken ct);
}

public interface IRelatoriosApi
{
    [Get("/relatorios/leva-e-traz")] Task<RelatorioLevaTrazDto> RelatorioLevaTrazAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, CancellationToken ct);
    [Get("/relatorios/bsc")] Task<PainelBsc> BscAsync([Query(Format = "yyyy-MM-dd")] DateOnly? mes, CancellationToken ct);
    [Put("/relatorios/bsc/metas")] Task SalvarMetasAsync([Body] SalvarMetas comando, CancellationToken ct);
    [Get("/relatorios/painel")] Task<Painel> PainelAsync(PeriodoPainel periodo, CancellationToken ct);
    [Get("/relatorios/faturamento")] Task<IReadOnlyList<FaturamentoDia>> FaturamentoAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, CancellationToken ct);
    [Get("/relatorios/ranking")] Task<IReadOnlyList<RankingProduto>> RankingAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, OrdemRanking ordem, CancellationToken ct);
    [Get("/relatorios/fluxo-caixa")] Task<FluxoCaixa> FluxoCaixaAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, long? contaCorrenteId, CancellationToken ct);
    [Get("/relatorios/veiculos")] Task<IReadOnlyList<CategoriaAtendida>> RelatorioVeiculosAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, CancellationToken ct);
    [Get("/relatorios/mapa-clientes")] Task<IReadOnlyList<RegiaoClientes>> MapaClientesAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, CancellationToken ct);
}
