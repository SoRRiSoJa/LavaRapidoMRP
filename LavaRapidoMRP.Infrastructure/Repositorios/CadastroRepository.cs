using LavaRapidoMRP.Application.Cadastros;
using LavaRapidoMRP.Application.Vendas;
using LavaRapidoMRP.Domain.Financeiro;
using Npgsql;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class CadastroRepository(SessaoDb db) : ICadastroRepository
{
    public Task<IReadOnlyList<EstadoDto>> EstadosAsync(CancellationToken ct) => db.ListarAsync<EstadoDto>("select uf, nome from estado order by nome", null, ct);
    public Task<IReadOnlyList<ItemLista>> CidadesAsync(string uf, CancellationToken ct) =>
        db.ListarAsync<ItemLista>("select id::bigint as id, nome from cidade where uf = upper(@uf) order by nome", new { uf }, ct);
    public Task<IReadOnlyList<ItemLista>> BancosAsync(CancellationToken ct) => db.ListarAsync<ItemLista>("select id::bigint as id, nome from banco order by nome", null, ct);
    public Task<IReadOnlyList<ItemLista>> CategoriasAsync(CancellationToken ct) => db.ListarAsync<ItemLista>("select id, descricao as nome from categoria order by descricao", null, ct);

    public Task<IReadOnlyList<GrupoDto>> GruposAsync(CancellationToken ct) => db.ListarAsync<GrupoDto>("""
        select g.id, g.descricao, g.categoria_id, c.descricao as categoria, (select count(*)::int from produto p where p.grupo_id = g.id) as produtos
          from grupo g join categoria c on c.id = g.categoria_id order by c.descricao, g.descricao
        """, null, ct);

    public Task<IReadOnlyList<ContaCorrenteDto>> ContasAsync(CancellationToken ct) => db.ListarAsync<ContaCorrenteDto>("""
        select c.id, c.descricao, c.agencia, c.conta, c.banco_id, b.nome as banco, c.conta_caixa, c.saldo_inicial, s.saldo, c.ativo
          from conta_corrente c join vw_saldo_conta s on s.conta_corrente_id = c.id left join banco b on b.id = c.banco_id order by c.descricao
        """, null, ct);

    public Task<IReadOnlyList<MeioPagamentoDto>> MeiosAsync(CancellationToken ct) => db.ListarAsync<MeioPagamentoDto>("""
        select m.id, m.descricao, m.tipo, m.prazo_recebimento, m.max_parcelas, m.taxa, m.conta_corrente_id, c.descricao as conta_corrente, m.ativo
          from meio_pagamento m join conta_corrente c on c.id = m.conta_corrente_id order by m.tipo = 'DINHEIRO' desc, m.descricao
        """, null, ct);

    public Task<IReadOnlyList<BoxDto>> BoxesAsync(CancellationToken ct) => db.ListarAsync<BoxDto>("select id, nome, ativo from box order by nome", null, ct);
    public Task<int?> CidadeIdAsync(string nome, string uf, CancellationToken ct) =>
        db.ObterAsync<int?>("select id from cidade where uf = upper(@uf) and normalizar(nome) = normalizar(@nome) limit 1", new { nome, uf }, ct);

    public async Task<ParametrosDto> ParametrosAsync(CancellationToken ct) =>
        (await db.ObterAsync<ParametrosDto>("select p.*, c.uf, c.nome as cidade from parametros_sistema p left join cidade c on c.id = p.cidade_id", null, ct))!;

    public Task<Resultado<long>> SalvarCategoriaAsync(SalvarCategoria c, CancellationToken ct) => SalvarAsync("Categoria", c.Id,
        "insert into categoria (descricao) values (@Descricao) returning id",
        "update categoria set descricao = @Descricao where id = @Id returning id", new { c.Id, Descricao = c.Descricao.Trim() }, ct);

    public Task<Resultado<long>> SalvarGrupoAsync(SalvarGrupo c, CancellationToken ct) => SalvarAsync("Grupo", c.Id,
        "insert into grupo (descricao, categoria_id) values (@Descricao, @CategoriaId) returning id",
        "update grupo set descricao = @Descricao, categoria_id = @CategoriaId where id = @Id returning id", new { c.Id, Descricao = c.Descricao.Trim(), c.CategoriaId }, ct);

    public Task<Resultado<long>> SalvarContaAsync(SalvarContaCorrente c, CancellationToken ct) => SalvarAsync("Conta corrente", c.Id,
        """
        insert into conta_corrente (descricao, agencia, conta, banco_id, conta_caixa, saldo_inicial)
        values (@Descricao, @Agencia, @Conta, @BancoId, @ContaCaixa, @SaldoInicial) returning id
        """,
        """
        update conta_corrente set descricao = @Descricao, agencia = @Agencia, conta = @Conta, banco_id = @BancoId, conta_caixa = @ContaCaixa,
               saldo_inicial = @SaldoInicial where id = @Id returning id
        """, new { c.Id, Descricao = c.Descricao.Trim(), Agencia = Sql.Nulo(c.Agencia), Conta = Sql.Nulo(c.Conta), c.BancoId, c.ContaCaixa, c.SaldoInicial }, ct);

    public Task<Resultado<long>> SalvarMeioAsync(SalvarMeioPagamento c, CancellationToken ct) => SalvarAsync("Meio de pagamento", c.Id,
        """
        insert into meio_pagamento (descricao, tipo, prazo_recebimento, max_parcelas, taxa, conta_corrente_id)
        values (@Descricao, @Tipo, @PrazoRecebimento, @MaxParcelas, @Taxa, @ContaCorrenteId) returning id
        """,
        """
        update meio_pagamento set descricao = @Descricao, tipo = @Tipo, prazo_recebimento = @PrazoRecebimento, max_parcelas = @MaxParcelas, taxa = @Taxa,
               conta_corrente_id = @ContaCorrenteId where id = @Id returning id
        """, new { c.Id, Descricao = c.Descricao.Trim(), Tipo = c.Tipo.ToString(), c.PrazoRecebimento, c.MaxParcelas, c.Taxa, c.ContaCorrenteId }, ct);

    public Task<Resultado<long>> SalvarBoxAsync(SalvarBox c, CancellationToken ct) => SalvarAsync("Box", c.Id,
        "insert into box (nome) values (@Nome) returning id",
        "update box set nome = @Nome where id = @Id returning id", new { c.Id, Nome = c.Nome.Trim() }, ct);

    public Task SalvarParametrosAsync(ParametrosDto d, CancellationToken ct)
    {
        var chave = d.PixTipo is { } tipo ? Pix.Normalizar(tipo, d.PixChave) : null;
        return db.ExecutarAsync("""
        update parametros_sistema set razao_social = @RazaoSocial, nome_fantasia = @NomeFantasia, cnpj = @cnpj, inscricao_estadual = @ie, email = @email,
               telefone = @telefone, endereco = @endereco, numero = @numero, complemento = @complemento, bairro = @bairro, cep = @cep, cidade_id = @CidadeId,
               logo = coalesce(@Logo, logo), insumos_alvo = @InsumosAlvo, custo_hora = @CustoHora,
               latitude = @Latitude, longitude = @Longitude, pix_tipo = @pixTipo, pix_chave = @pixChave, pix_nome = @pixNome
        """, new
    {
        d.RazaoSocial, d.NomeFantasia, cnpj = Documento.Normalizar(d.Cnpj), ie = Sql.Nulo(d.InscricaoEstadual), email = Sql.Nulo(d.Email), telefone = Sql.Nulo(d.Telefone),
        endereco = Sql.Nulo(d.Endereco), numero = Sql.Nulo(d.Numero), complemento = Sql.Nulo(d.Complemento), bairro = Sql.Nulo(d.Bairro),
        cep = Documento.SoDigitos(d.Cep), d.CidadeId, d.Logo, d.InsumosAlvo, d.CustoHora, d.Latitude, d.Longitude,
        pixTipo = chave is null ? null : d.PixTipo.ToString(), pixChave = chave, pixNome = Sql.Nulo(d.PixNome)
    }, ct);
    }

    public Task<Resultado<Nada>> ExcluirCategoriaAsync(long id, CancellationToken ct) => ExcluirAsync("categoria", "A categoria tem grupos vinculados.", id, ct);
    public Task<Resultado<Nada>> ExcluirGrupoAsync(long id, CancellationToken ct) => ExcluirAsync("grupo", "O grupo tem produtos vinculados.", id, ct);

    public async Task<bool> AlterarAtivoAsync(Cadastro cadastro, long id, bool ativo, CancellationToken ct)
    {
        var (tabela, chave) = Tabela(cadastro);
        return await db.ExecutarAsync($"update {tabela} set ativo = @ativo where {chave} = @id", new { id, ativo }, ct) == 1;
    }

    public async Task<string?> ImpedimentoInativarAsync(Cadastro cadastro, long id, CancellationToken ct)
    {
        (string Sql, string Motivo)? regra = cadastro switch
        {
            Cadastro.BOX => ("select exists (select 1 from venda where box_id = @id and status = 'ABERTA' and etapa = 'LAVANDO')", "Há um carro neste box."),
            Cadastro.CLIENTE => ("select exists (select 1 from venda where cliente_id = @id and status = 'ABERTA') or exists (select 1 from agendamento where cliente_id = @id and status in ('AGENDADO', 'CONFIRMADO'))",
                "O cliente tem um atendimento ou agendamento em aberto."),
            Cadastro.VEICULO => ("select exists (select 1 from venda where veiculo_id = @id and status = 'ABERTA') or exists (select 1 from agendamento where veiculo_id = @id and status in ('AGENDADO', 'CONFIRMADO'))",
                "O veículo tem um atendimento ou agendamento em aberto."),
            Cadastro.CATEGORIA_VEICULO => ("select exists (select 1 from veiculo where categoria_id = @id and ativo)", "Há veículos ativos nesta categoria."),
            Cadastro.ENTREGADOR => ("select exists (select 1 from corrida where entregador_id = @id and status = 'EM_ROTA')", "O entregador está em rota."),
            Cadastro.PRODUTO => ("""
                select exists (select 1 from ficha_tecnica_item i join ficha_tecnica f on f.id = i.ficha_id and f.ativo where i.produto_id = @id)
                    or exists (select 1 from combo_item i join produto p on p.id = i.combo_id and p.ativo where i.produto_id = @id)
                """, "O produto faz parte de uma ficha técnica vigente ou de um combo."),
            Cadastro.CONTA_CORRENTE => ("select exists (select 1 from meio_pagamento where conta_corrente_id = @id and ativo)", "Há meios de pagamento ativos nesta conta."),
            Cadastro.MEIO_PAGAMENTO => ("""
                select (select tipo from meio_pagamento where id = @id) = 'DINHEIRO'
                   and not exists (select 1 from meio_pagamento where tipo = 'DINHEIRO' and ativo and id <> @id)
                """, "O caixa precisa de ao menos um meio de pagamento em dinheiro."),
            _ => null
        };
        return regra is { } r && await db.ValorAsync<bool>(r.Sql, new { id }, ct) ? r.Motivo : null;
    }

    private static (string Tabela, string Chave) Tabela(Cadastro cadastro) => cadastro switch
    {
        Cadastro.CLIENTE => ("cliente", "pessoa_id"),
        Cadastro.FORNECEDOR => ("fornecedor", "pessoa_id"),
        Cadastro.ENTREGADOR => ("entregador", "pessoa_id"),
        Cadastro.PRODUTO => ("produto", "id"),
        Cadastro.BOX => ("box", "id"),
        Cadastro.VEICULO => ("veiculo", "id"),
        Cadastro.CATEGORIA_VEICULO => ("categoria_veiculo", "id"),
        Cadastro.CONTA_CORRENTE => ("conta_corrente", "id"),
        Cadastro.MEIO_PAGAMENTO => ("meio_pagamento", "id"),
        _ => throw new ArgumentOutOfRangeException(nameof(cadastro))
    };

    private async Task<Resultado<long>> SalvarAsync(string nome, long? id, string insert, string update, object p, CancellationToken ct)
    {
        try
        {
            var salvo = await db.ObterAsync<long?>(id is null ? insert : update, p, ct);
            return salvo is { } s ? s : Erro.NaoEncontrado(nome);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Erro.Conflito("registro_duplicado", $"{nome}: já existe um registro com estes dados.");
        }
    }

    private async Task<Resultado<Nada>> ExcluirAsync(string tabela, string emUso, long id, CancellationToken ct)
    {
        try
        {
            return await db.ExecutarAsync($"delete from {tabela} where id = @id", new { id }, ct) == 1 ? Nada.Valor : Erro.NaoEncontrado("Registro");
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Erro.Regra("em_uso", emUso);
        }
    }
}
