using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Relatorios.Despesas;

/// <summary>
/// Relatório de despesas por período livre e filtros. Regra de período: despesa paga entra pela
/// <c>DataPagamento</c>; despesa em aberto/atrasada entra pela <c>DataVencimento</c>.
/// </summary>
public sealed record ObterRelatorioDespesasQuery(
    DateOnly De,
    DateOnly Ate,
    Guid? TipoDespesaId = null,
    Guid? VeiculoId = null,
    Guid? FuncionarioId = null,
    Guid? ProdutoId = null,
    Guid? QuemLancouUsuarioId = null,
    StatusDespesa? Status = null) : IQuery<RelatorioDespesasResult>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}

public sealed record RelatorioDespesasResult(
    decimal TotalGeral,
    int Quantidade,
    IReadOnlyList<DespesaPorTipo> PorTipo,
    IReadOnlyList<DespesaPorVinculo> PorVinculo,
    IReadOnlyList<DespesaPorStatus> PorStatus,
    IReadOnlyList<DespesaDetalheLinha> Detalhes,
    decimal LucroVendasReconhecido,
    decimal LucroLiquido);

public sealed record DespesaPorTipo(string Tipo, int Quantidade, decimal Total);

public sealed record DespesaPorVinculo(string Vinculo, string Descricao, int Quantidade, decimal Total);

public sealed record DespesaPorStatus(StatusDespesa Status, int Quantidade, decimal Total);

public sealed record DespesaDetalheLinha(
    Guid Id,
    DateOnly DataReferencia,
    string Descricao,
    string Tipo,
    string? Vinculo,
    decimal Valor,
    StatusDespesa Status,
    string QuemLancou);