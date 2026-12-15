using Mediator;

namespace RevendaApp.Web.Features.Clientes.Detalhe;

/// <summary>
/// Histórico de pagamentos de um cliente, paginado, para a tela do cliente. O pagamento mais
/// recente vem primeiro.
/// </summary>
/// <param name="ClienteId">Cliente dono dos pagamentos.</param>
/// <param name="Pagina">Página (1-based).</param>
/// <param name="TamanhoPagina">Itens por página (limitado a 100).</param>
public sealed record ListarPagamentosClientePaginadoQuery(
    Guid ClienteId,
    int Pagina = 1,
    int TamanhoPagina = 10) : IQuery<PagamentosClientePaginados>;

/// <summary>Resultado paginado do histórico de pagamentos do cliente.</summary>
/// <param name="Itens">Pagamentos da página atual.</param>
/// <param name="Total">Total de pagamentos do cliente (não só da página).</param>
/// <param name="TotalPaginas">Total de páginas (0 quando não há pagamentos).</param>
public sealed record PagamentosClientePaginados(
    IReadOnlyList<PagamentoHistoricoItem> Itens, int Total, int TotalPaginas);