using LavaRapidoMRP.Application.Privacidade;
using LavaRapidoMRP.Infrastructure.Privacidade;
using Microsoft.Extensions.Options;

namespace LavaRapidoMRP.Infrastructure.Repositorios;

public sealed class PrivacidadeRepository(SessaoDb db, IUsuarioAtual usuario, IOptions<PrivacidadeOpcoes> opcoes) : IPrivacidadeRepository
{
    // Bairro e distância continuam: servem aos relatórios e, sozinhos, não apontam uma pessoa.
    private const string LimparCorrida = "update corrida set endereco = 'Removido', motivo = null, anonimizada_em = now()";
    private const string OutroPapel = "(exists (select 1 from fornecedor x where x.pessoa_id = p.id) or exists (select 1 from entregador x where x.pessoa_id = p.id))";
    private const string EmAberto = """
        (exists (select 1 from venda v where v.cliente_id = p.id and v.status = 'ABERTA') or exists (select 1 from agendamento a where a.cliente_id = p.id and a.status in ('AGENDADO', 'CONFIRMADO')))
        """;

    public async Task<AvisoPrivacidade> AvisoAsync(CancellationToken ct) => (await db.ObterAsync<AvisoPrivacidade>(
        "select nome_fantasia as loja, razao_social, cnpj, email, telefone, @dias as dias_de_endereco from parametros_sistema", new { dias = opcoes.Value.DiasDeEndereco }, ct))!;

    public Task<SituacaoTitular?> SituacaoAsync(long pessoaId, CancellationToken ct) => db.ObterAsync<SituacaoTitular>($"""
        select p.nome, p.anonimizada_em is not null as anonimizada, {OutroPapel} as contrato, {EmAberto} as em_atendimento from pessoa p where p.id = @pessoaId for update of p
        """, new { pessoaId }, ct);

    public Task<string> ExportarAsync(long pessoaId, CancellationToken ct) => db.ValorAsync<string>("""
        select jsonb_pretty(jsonb_strip_nulls(jsonb_build_object(
            'cadastro', to_jsonb(p) - 'id' - 'cidade_id' - 'anonimizada_em' || jsonb_build_object('cidade', (select c.nome || '/' || c.uf from cidade c where c.id = p.cidade_id)),
            'cliente', (select to_jsonb(c) - 'pessoa_id' from cliente c where c.pessoa_id = p.id),
            'fornecedor', (select to_jsonb(f) - 'pessoa_id' from fornecedor f where f.pessoa_id = p.id),
            'entregador', (select to_jsonb(e) - 'pessoa_id' || jsonb_build_object('corridas', (select jsonb_agg(jsonb_build_object('tipo', r.tipo, 'saiu_em', r.saiu_em, 'concluida_em', r.concluida_em, 'repasse', r.repasse) order by r.id)
                    from corrida r where r.entregador_id = p.id)) from entregador e where e.pessoa_id = p.id),
            'veiculos', (select jsonb_agg(jsonb_build_object('placa', v.placa, 'marca', v.marca, 'modelo', v.modelo, 'cor', v.cor, 'ano', v.ano, 'categoria', k.descricao, 'observacao', v.observacao, 'desde', l.desde, 'ate', l.ate) order by l.desde)
                from cliente_veiculo l join veiculo v on v.id = l.veiculo_id join categoria_veiculo k on k.id = v.categoria_id where l.cliente_id = p.id),
            'agendamentos', (select jsonb_agg(jsonb_build_object('inicio', a.inicio, 'situacao', a.status, 'leva_e_traz', a.leva_traz, 'observacao', a.observacao, 'motivo', a.motivo) order by a.id) from agendamento a where a.cliente_id = p.id),
            'atendimentos', (select jsonb_agg(jsonb_build_object('numero', v.id, 'em', v.aberta_em, 'situacao', v.status, 'total', x.total, 'observacao', v.observacao,
                    'itens', (select jsonb_agg(jsonb_strip_nulls(jsonb_build_object('produto', d.descricao, 'quantidade', i.quantidade, 'observacao', i.observacao)) order by i.id)
                        from venda_item i join produto d on d.id = i.produto_id where i.venda_id = v.id),
                    'check_in', (select jsonb_build_object('origem', h.origem, 'placa_lida', h.placa_lida, 'quilometragem', h.quilometragem, 'avarias', h.avarias) from checkin h where h.venda_id = v.id),
                    'corridas', (select jsonb_agg(jsonb_build_object('tipo', r.tipo, 'endereco', r.endereco, 'bairro', r.bairro, 'concluida_em', r.concluida_em, 'motivo', r.motivo) order by r.id) from corrida r where r.venda_id = v.id)) order by v.id)
                from venda v join vw_venda_valor x on x.venda_id = v.id where v.cliente_id = p.id)
        ))) from pessoa p where p.id = @pessoaId
        """, new { pessoaId }, ct)!;

    public async Task<long[]> ClientesInativosAsync(int meses, CancellationToken ct) => [.. await db.ListarAsync<long>($"""
        select p.id from cliente c join pessoa p on p.id = c.pessoa_id
         where p.anonimizada_em is null and p.criado_em < now() - make_interval(months => @meses) and not {OutroPapel} and not {EmAberto}
           and not exists (select 1 from venda v where v.cliente_id = p.id and v.aberta_em > now() - make_interval(months => @meses))
         order by p.id
        """, new { meses }, ct)];

    // A placa aponta o dono: sai junto, a não ser que outro cliente identificado ainda use o veículo.
    public Task AnonimizarAsync(long[] pessoaIds, CancellationToken ct) => db.ExecutarAsync($"""
        update pessoa set natureza = 'F', nome = 'Cliente anonimizado', nome_fantasia = null, documento = null, inscricao_estadual = null, celular = null, telefone = null, email = null, endereco = null,
               numero = null, complemento = null, cep = null, latitude = null, longitude = null, atualizado_em = now(), anonimizada_em = now() where id = any(@pessoaIds);
        update cliente set observacao = null, ativo = false where pessoa_id = any(@pessoaIds);
        update cliente_veiculo set ate = now() where cliente_id = any(@pessoaIds) and ate is null;
        update veiculo v set placa = null, observacao = null, ativo = false
         where exists (select 1 from cliente_veiculo l where l.veiculo_id = v.id and l.cliente_id = any(@pessoaIds)) and not exists (select 1 from cliente_veiculo l where l.veiculo_id = v.id and l.ate is null);
        update checkin set placa_lida = null, avarias = null where cliente_id = any(@pessoaIds);
        update agendamento set observacao = null, motivo = null where cliente_id = any(@pessoaIds);
        update venda set observacao = null where observacao is not null and cliente_id = any(@pessoaIds);
        update venda_item set observacao = null where observacao is not null and venda_id in (select id from venda where cliente_id = any(@pessoaIds));
        {LimparCorrida} where anonimizada_em is null and (venda_id in (select id from venda where cliente_id = any(@pessoaIds)) or agendamento_id in (select id from agendamento where cliente_id = any(@pessoaIds)));
        """, new { pessoaIds }, ct);

    public Task<int> AnonimizarCorridasAntigasAsync(CancellationToken ct) => db.ExecutarAsync(
        $"{LimparCorrida} where anonimizada_em is null and concluida_em < now() - make_interval(days => @dias)", new { dias = opcoes.Value.DiasDeEndereco }, ct);

    public Task RegistrarAsync(OperacaoPrivacidade operacao, long? pessoaId, int quantidade, CancellationToken ct) => db.ExecutarAsync(
        "insert into privacidade_registro (operacao, pessoa_id, usuario_id, quantidade) values (@operacao, @pessoaId, @usuarioId, @quantidade)",
        new { operacao = operacao.ToString(), pessoaId, usuarioId = operacao == OperacaoPrivacidade.PRAZO_VENCIDO ? (long?)null : usuario.Id, quantidade }, ct);

    public Task<IReadOnlyList<RegistroPrivacidade>> RegistrosAsync(CancellationToken ct) => db.ListarAsync<RegistroPrivacidade>("""
        select r.operacao, r.pessoa_id, u.login as usuario, r.quantidade, r.criado_em from privacidade_registro r left join usuario u on u.id = r.usuario_id order by r.criado_em desc, r.id desc limit 50
        """, null, ct);
}
