using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Despesas.Listar;

/// <summary>Filtro comum à listagem e ao resumo de despesas.</summary>
public sealed record FiltroDespesas(
    StatusDespesa? Status = null,
    Guid? TipoDespesaId = null,
    DateOnly? De = null,
    DateOnly? Ate = null);

/// <summary>Lista as despesas da empresa respeitando o filtro.</summary>
public sealed record ListarDespesasQuery(FiltroDespesas Filtro) : IQuery<IReadOnlyList<DespesaListItem>>;

public sealed record DespesaListItem(
    Guid Id,
    string Descricao,
    string TipoNome,
    VinculoDespesa Vinculo,
    string? VinculoDescricao,
    decimal Valor,
    DateOnly DataVencimento,
    DateOnly? DataPagamento,
    StatusDespesa Status,
    string QuemLancouNome,
    string? Observacao);

/// <summary>KPIs da tela de despesas: total em aberto, atrasado e pago no período do filtro.</summary>
public sealed record ObterResumoDespesasQuery(FiltroDespesas Filtro) : IQuery<ResumoDespesas>;

public sealed record ResumoDespesas(decimal EmAberto, decimal Atrasadas, decimal Pagas);