using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Admin.Vendas;

/// <summary>
/// Lista as vendas (não excluídas) de forma paginada para a gestão administrativa em
/// Configurações → Vendas. Todos os filtros são opcionais e combináveis; nulo/vazio não
/// restringe a consulta.
/// </summary>
/// <param name="PeriodoDe">Início do período (data de Brasília, inclusive).</param>
/// <param name="PeriodoAte">Fim do período (data de Brasília, inclusive — o dia inteiro).</param>
/// <param name="TermoCliente">Busca parcial e case-insensitive por nome ou telefone do cliente.</param>
/// <param name="ClienteId">Cliente exato a filtrar (usado pelo relatório de vendas).</param>
/// <param name="ClienteIdExcluido">
/// Cliente a <b>excluir</b> do resultado (usado pelo canal "Tele-entrega" do relatório de vendas).
/// Ignorado quando <paramref name="ClienteId"/> está preenchido: os dois juntos seriam um filtro
/// vazio e a tela nunca os envia juntos.
/// </param>
/// <param name="FuncionarioId">Funcionário que fez a venda (usado pelo relatório de vendas).</param>
/// <param name="FormaPagamento">Forma de pagamento exata a filtrar.</param>
/// <param name="Status">Situação da venda a filtrar.</param>
/// <param name="Pagina">Página (1-based).</param>
/// <param name="TamanhoPagina">Itens por página (limitado a 100).</param>
public sealed record ListarVendasPaginadoQuery(
    DateTime? PeriodoDe = null,
    DateTime? PeriodoAte = null,
    string? TermoCliente = null,
    Guid? ClienteId = null,
    Guid? ClienteIdExcluido = null,
    Guid? FuncionarioId = null,
    FormaPagamento? FormaPagamento = null,
    VendaStatus? Status = null,
    int Pagina = 1,
    int TamanhoPagina = 20) : IQuery<VendasPaginadas>;

/// <summary>Resultado paginado da listagem administrativa de vendas.</summary>
/// <param name="Itens">Linhas da página atual.</param>
/// <param name="Total">Total de vendas que casam com os filtros (não só da página).</param>
/// <param name="TotalPaginas">Total de páginas (0 quando não há registros).</param>
public sealed record VendasPaginadas(IReadOnlyList<VendaAdminListItem> Itens, int Total, int TotalPaginas);

/// <summary>Linha da aba Vendas: valores já calculados pela consulta, sem carregar os itens.</summary>
public sealed record VendaAdminListItem(
    Guid Id,
    DateTime DataHora,
    string ClienteNome,
    string? ClienteTelefone,
    FormaPagamento FormaPagamento,
    VendaStatus Status,
    decimal ValorTotal,
    decimal LucroTotal,
    decimal Desconto,
    decimal ValorEntrega,
    int QuantidadeItens,
    string? VendedorNome);