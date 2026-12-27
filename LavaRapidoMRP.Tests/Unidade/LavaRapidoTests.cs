using LavaRapidoMRP.Domain.Agenda;
using LavaRapidoMRP.Domain.Cadastros;
using LavaRapidoMRP.Domain.Comum;
using LavaRapidoMRP.Domain.LevaETraz;
using LavaRapidoMRP.Domain.Vendas;

namespace LavaRapidoMRP.Tests.Unidade;

public sealed class LavaRapidoTests
{
    // ------------------------------------------------------------ placa
    [Theory]
    [InlineData("abc-1d23", "ABC1D23")]
    [InlineData("ABC 1234", "ABC1234")]
    [InlineData("AB1C234", null)]
    [InlineData("ABC12345", null)]
    [InlineData("", null)]
    public void Aceita_placa_antiga_e_mercosul(string digitada, string? esperada)
    {
        Assert.Equal(esperada is not null, Placa.Valida(digitada));
        if (esperada is not null) Assert.Equal(esperada, Placa.Normalizar(digitada));
    }

    [Theory]
    [InlineData("QTP5F71", "QTP5F71", false)]
    [InlineData("BRQTP5F71", "QTP5F71", false)] // o "BR" da tarja entrou na leitura
    [InlineData("0TP5F71", "OTP5F71", true)] // só cabe letra: 0 é O
    [InlineData("QTP5F7I", "QTP5F71", true)] // só cabe número: I é 1
    public void Leitura_e_ajustada_ao_formato(string lida, string placa, bool ajustada) => Assert.Equal((placa, ajustada), Placa.Corrigir(lida));

    [Theory]
    [InlineData("NOVOHB20")]
    [InlineData("0TP5F7I")] // dois ajustes já é adivinhação
    [InlineData("LAVA")]
    public void Texto_que_nao_e_placa_e_recusado(string lida) => Assert.Null(Placa.Corrigir(lida));

    // ------------------------------------------------------------ preço e tempo por veículo
    private static readonly CategoriaVeiculo Suv = new(4, TipoVeiculo.CARRO, "SUV", 1.3m, 1.3m, 1.25m), Seda = new(3, TipoVeiculo.CARRO, "Sedã", 1, 1, 1);

    [Fact]
    public void Preco_segue_o_fator_em_reais_inteiros_e_a_mercadoria_nao_muda()
    {
        Assert.Equal(46, TabelaPreco.Preco(TipoProduto.SERVICO, 35, Suv, null)); // 45,50
        Assert.Equal(35.50m, TabelaPreco.Preco(TipoProduto.SERVICO, 35.50m, Seda, null));
        Assert.Equal(12.50m, TabelaPreco.Preco(TipoProduto.MERCADORIA, 12.50m, Suv, null));
    }

    [Fact]
    public void Preco_e_tempo_proprios_valem_mais_que_o_fator()
    {
        Assert.Equal(60, TabelaPreco.Preco(TipoProduto.SERVICO, 35, Suv, new ExcecaoCategoria(4, 60, null)));
        Assert.Equal((50, 90), (TabelaPreco.Duracao(40, Suv, null), TabelaPreco.Duracao(40, Suv, new ExcecaoCategoria(4, null, 90))));
    }

    // ------------------------------------------------------------ etapas do carro
    private static readonly DateTime Agora = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
    private static Venda Carro(decimal recebido = 0) => Montar(EtapaServico.FILA, recebido);

    private static Venda Montar(EtapaServico? etapa, decimal recebido)
    {
        var v = new Venda { Id = 1, ClienteId = 1, VeiculoId = 1, Recebido = recebido, AbertaEm = Agora, Itens = [new ItemVenda { Id = 1, ProdutoId = 1, Tipo = TipoProduto.SERVICO, Quantidade = 1, PrecoUnitario = 80 }] };
        // As etapas só mudam pelas regras; o banco preenche pelo mesmo caminho, por reflexão.
        typeof(Venda).GetProperty(nameof(Venda.Etapa))!.SetValue(v, etapa);
        return v;
    }

    [Fact]
    public void Carro_passa_pelas_etapas_em_ordem_e_so_encerra_pago_e_entregue()
    {
        var v = Carro();
        Assert.False(v.Concluir(Agora).Sucesso);
        Assert.False(v.Entregar(Agora).Sucesso);
        Assert.True(v.DevolveEstoque);
        Assert.True(v.Iniciar(1, Agora).Sucesso);
        Assert.False(v.DevolveEstoque); // o shampoo já foi para o carro
        Assert.False(v.Iniciar(2, Agora).Sucesso);
        Assert.True(v.Concluir(Agora).Sucesso);
        Assert.True(v.Voltar().Sucesso);
        Assert.Equal((EtapaServico.LAVANDO, 1L), (v.Etapa, v.BoxId));
        Assert.True(v.Concluir(Agora).Sucesso);
        Assert.True(v.Entregar(Agora).Sucesso);
        Assert.False(v.Encerrar()); // faltam 80,00
    }

    [Fact]
    public void Pago_adiantado_encerra_na_entrega()
    {
        var v = Carro(80);
        v.Iniciar(1, Agora); v.Concluir(Agora);
        Assert.False(v.Encerrar());
        v.Entregar(Agora);
        Assert.True(v.Encerrar());
    }

    [Fact]
    public void Quem_ja_pagou_nao_e_cancelado_nem_fica_com_total_menor()
    {
        var v = Carro(50);
        Assert.Equal("ja_recebido", v.Cancelar("Desistiu").Erro!.Codigo);
        Assert.Equal("abaixo_do_recebido", v.ValidarReducao(v.Itens[0], 0)!.Codigo);
    }

    // ------------------------------------------------------------ agenda
    private static readonly DateOnly Segunda = new(2026, 12, 28);
    private static CalendarioAgenda Calendario(int simultaneos = 1, params DateOnly[] fechados) => new(
        [.. Enumerable.Range(1, 5).Select(d => new Expediente(d, new(8, 0), new(18, 0), new(12, 0), new(13, 0))), new(6, new(8, 0), new(14, 0)), new(7, null, null)], fechados, simultaneos, 30);
    private static DateTime As(int hora, int minuto = 0, int dia = 0) => Segunda.AddDays(dia).ToDateTime(new(hora, minuto));

    [Fact]
    public void Servico_pula_o_almoco() => Assert.Equal(As(13, 30), Calendario().Terminar(As(11, 30), 60));

    [Fact]
    public void Servico_longo_continua_no_dia_seguinte()
    {
        Assert.Equal(As(9, dia: 1), Calendario().Terminar(As(8), 600));
        Assert.True(Calendario().Reservar(As(8), 600, []).Sucesso);
        Assert.Equal("passa_do_expediente", Calendario().Reservar(As(17, 30), 60, []).Erro!.Codigo);
    }

    [Theory]
    [InlineData(6, 9, "dia_fechado")]
    [InlineData(0, 12, "fora_do_expediente")]
    [InlineData(0, 7, "fora_do_expediente")]
    [InlineData(1, 9, "dia_fechado")] // bloqueio
    public void Recusa_fora_do_expediente(int dia, int hora, string codigo) => Assert.Equal(codigo, Calendario(1, Segunda.AddDays(1)).Reservar(As(hora, dia: dia), 30, []).Erro!.Codigo);

    [Fact]
    public void Vaga_respeita_quantos_carros_cabem_ao_mesmo_tempo()
    {
        Ocupacao[] ocupados = [new(As(9), As(10)), new(As(9, 30), As(10, 30))];
        Assert.Equal("horario_ocupado", Calendario().Reservar(As(9, 30), 30, ocupados).Erro!.Codigo);
        Assert.Equal("horario_ocupado", Calendario(2).Reservar(As(9), 60, ocupados).Erro!.Codigo);
        Assert.True(Calendario(2).Reservar(As(10), 30, ocupados).Sucesso);
        Assert.True(Calendario().Reservar(As(10, 30), 30, ocupados).Sucesso); // encostado não é conflito
    }

    [Fact]
    public void Lista_so_horarios_futuros_em_que_o_servico_cabe()
    {
        var livres = Calendario().Livres(Segunda, 60, [new(As(15), As(16))], As(14));
        Assert.Equal([As(14), As(16), As(16, 30), As(17)], livres);
        Assert.Equal(11.1m, Calendario().PercentualOcupado(Segunda, [new(As(15), As(16))])); // 1 de 9 horas
    }

    // ------------------------------------------------------------ leva e traz
    private static readonly RegrasLevaTraz Regras = new() { Minimo = 15, ValorKm = 1.5m, ValorMinuto = 0.5m, Velocidade = 30, RaioKm = 10, OcupacaoAlta = 80, AcrescimoAlta = 20, OcupacaoBaixa = 30, DescontoBaixa = 10, DescontoVisita = 2, DescontoVisitaMax = 10 };

    [Fact]
    public void Preco_soma_distancia_e_tempo_de_ida_e_volta()
    {
        // 5 km × 2 viagens × ida e volta = 20 km e 40 min: 30 + 20.
        var o = CalculadoraLevaTraz.Calcular(Regras, ModoLevaTraz.BUSCAR_E_ENTREGAR, 5, 50, 0).Valor;
        Assert.Equal((2, 20m, 40, 50m, false), (o.Corridas, o.KmRodados, o.Minutos, o.Taxa, o.NoMinimo));
        Assert.Equal(25m, CalculadoraLevaTraz.Calcular(Regras, ModoLevaTraz.BUSCAR, 5, 50, 0).Valor.Taxa);
    }

    [Theory]
    [InlineData(80, 0, 60)] // dia cheio
    [InlineData(30, 0, 45)] // dia vazio
    [InlineData(50, 3, 47)] // três visitas, 6%
    [InlineData(50, 40, 45)] // desconto limitado a 10%
    [InlineData(80, 5, 54)] // um sobre o outro
    public void Movimento_e_frequencia_ajustam_o_preco(int ocupacao, int visitas, int esperado) =>
        Assert.Equal(esperado, CalculadoraLevaTraz.Calcular(Regras, ModoLevaTraz.BUSCAR_E_ENTREGAR, 5, ocupacao, visitas).Valor.Taxa);

    [Fact]
    public void Nunca_sai_por_menos_que_o_minimo_nem_fora_do_raio()
    {
        var perto = CalculadoraLevaTraz.Calcular(Regras, ModoLevaTraz.BUSCAR, 1, 10, 9).Valor;
        Assert.Equal((15m, true), (perto.Taxa, perto.NoMinimo));
        Assert.Equal("fora_da_area", CalculadoraLevaTraz.Calcular(Regras, ModoLevaTraz.BUSCAR, 11, 50, 0).Erro!.Codigo);
    }

    [Fact]
    public void Corrida_que_falha_volta_para_a_fila_e_conta_a_tentativa()
    {
        var c = new Corrida { Id = 1 };
        Assert.False(c.Concluir(Agora).Sucesso);
        Assert.True(c.Sair(7, 12, 0.8m, Agora).Sucesso);
        Assert.False(c.Cancelar(null, Agora).Sucesso); // está na rua
        Assert.True(c.Falhar("Ninguém em casa").Sucesso);
        Assert.True(c.TentarDeNovo().Sucesso);
        Assert.Null(c.EntregadorId);
        Assert.True(c.Sair(null, 0, 0.8m, Agora).Sucesso);
        Assert.True(c.Concluir(Agora).Sucesso);
        Assert.Equal((2, StatusCorrida.CONCLUIDA), (c.Tentativas, c.Status));
    }
}
