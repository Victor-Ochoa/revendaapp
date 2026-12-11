using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Clientes.Detalhe;

/// <summary>
/// Histórico de compras de um cliente, paginado, para a tela do cliente. As vendas excluídas
/// logicamente ficam de fora e a mais recente vem primeiro.
/// </summary>
/// <param name="ClienteId">Cliente dono das compras.</param>
/// <param name="Pagina">Página (1-based).</param>
/// <param name="TamanhoPagina">Itens por página (limitado a 100).</param>
public sealed record ListarComprasClientePaginadoQuery(
    Guid ClienteId,
    int Pagina = 1,
    int TamanhoPagina = 10) : IQuery<ComprasClientePaginadas>;

/// <summary>Resultado paginado do histórico de compras do cliente.</summary>
/// <param name="Itens">Vendas da página atual.</param>
/// <param name="Total">Total de compras do cliente (não só da página).</param>
/// <param name="TotalPaginas">Total de páginas (0 quando não há compras).</param>
public sealed record ComprasClientePaginadas(
    IReadOnlyList<VendaHistoricoItem> Itens, int Total, int TotalPaginas);

/// <summary>Uma compra do histórico do cliente, com os valores já calculados pela consulta.</summary>
public sealed record VendaHistoricoItem(
    Guid VendaId,
    DateTime DataHora,
    FormaPagamento FormaPagamento,
    VendaStatus Status,
    decimal ValorTotal,
    decimal LucroTotal,
    decimal ValorEntrega);