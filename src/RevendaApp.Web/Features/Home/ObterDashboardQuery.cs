using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Home;

/// <summary>
/// Agrega os dados exibidos no dashboard da home, filtrados por uma janela de tempo
/// (<see cref="PeriodoDashboard"/>).
/// </summary>
public sealed record ObterDashboardQuery(PeriodoDashboard Periodo = PeriodoDashboard.Hoje) : IQuery<DashboardResult>;

public sealed record DashboardResult(
    PeriodoDashboard Periodo,
    decimal VendasTotal,
    int VendasQuantidade,
    decimal LucroTotal,
    decimal DescontoTotal,
    decimal TotalDevedor,
    IReadOnlyList<VendaPeriodo> VendasPorPeriodo,
    IReadOnlyList<ProdutoEstoqueBaixoItem> ProdutosEstoqueBaixo,
    IReadOnlyList<VendaDetalhe> Vendas,
    IReadOnlyList<PagamentoDetalhe> Pagamentos,
    IReadOnlyList<VendaPorFormaItem> VendasPorForma,
    IReadOnlyList<TopProdutoItem> TopProdutos,
    IReadOnlyList<TopDevedorItem> TopDevedores,
    IReadOnlyList<VasilhameDashboardItem> Vasilhames,
    IReadOnlyList<RecompraItem> Recompras,
    decimal DespesasPagasNoPeriodo,
    decimal DespesasEmAbertoTotal,
    int DespesasAtrasadasQuantidade,
    decimal DespesasAtrasadasTotal,
    int DespesasAVencerQuantidade,
    decimal DespesasAVencerTotal,
    decimal LucroLiquido,
    // Despesas pagas no período que efetivamente reduzem o lucro: exclui a compra de estoque
    // (vínculo Produto), cujo custo já está no lucro de cada venda. Usado na legenda do card.
    decimal DespesasDeduzidasNoLucro)
{
    /// <summary>O plano libera o módulo Despesas (Ouro) — sem ele os blocos vêm zerados.</summary>
    public bool PermiteDespesas { get; init; }

    /// <summary>O plano libera o módulo Recorrência (Prata) — sem ele a lista de recompra vem vazia.</summary>
    public bool PermiteRecorrencia { get; init; }

    /// <summary>O plano libera o módulo Vasilhames (Prata) — sem ele os contadores vêm zerados.</summary>
    public bool PermiteVasilhames { get; init; }

    /// <summary>O plano libera o módulo Fiado (Prata) — sem ele o saldo devedor vem zerado.</summary>
    public bool PermiteFiado { get; init; }
}

/// <summary>
/// Estado físico de um produto para o gráfico da Home: cheios em estoque (<see cref="Estoque"/>),
/// vasilhames vazios disponíveis no depósito (<see cref="Vasilhame"/>) e vasilhames emprestados a
/// clientes (<see cref="Emprestado"/>). Cobre <b>todos</b> os produtos, inclusive os sem controle
/// de vasilhame (que ficam com Vasilhame e Emprestado zerados) e os inativos.
/// </summary>
public sealed record VasilhameDashboardItem(
    Guid ProdutoId,
    string Nome,
    int Estoque,
    int Vasilhame,
    int Emprestado);

public sealed record VendaPeriodo(string Rotulo, decimal Total, decimal Lucro);

public sealed record ProdutoEstoqueBaixoItem(Guid Id, string Nome, int QuantidadeEstoque, int EstoqueMinimo);

/// <summary>Linha da tabela de vendas do dashboard, respeitando o período selecionado.</summary>
public sealed record VendaDetalhe(
    Guid VendaId,
    DateTime DataHora,
    string ClienteNome,
    string ClienteTelefone,
    FormaPagamento FormaPagamento,
    VendaStatus Status,
    int QuantidadeItens,
    decimal ValorTotal,
    decimal Lucro,
    decimal Desconto,
    decimal ValorEntrega,
    IReadOnlyList<Guid> ProdutoIds);

/// <summary>Linha da tabela de pagamentos do dashboard, respeitando o período selecionado.</summary>
public sealed record PagamentoDetalhe(
    DateTime Data,
    string ClienteNome,
    string ClienteTelefone,
    FormaPagamento FormaPagamento,
    decimal Valor,
    string? Observacao);

/// <summary>Total de vendas por forma de pagamento no período (para o gráfico donut).</summary>
public sealed record VendaPorFormaItem(FormaPagamento FormaPagamento, decimal Valor);

/// <summary>Produto mais vendido no período (por quantidade), com receita e lucro.</summary>
public sealed record TopProdutoItem(Guid ProdutoId, string Nome, int QuantidadeTotal, decimal Receita, decimal Lucro);

/// <summary>Cliente com saldo devedor em aberto (fiado), ordenado do maior para o menor.</summary>
public sealed record TopDevedorItem(Guid ClienteId, string Nome, decimal SaldoDevedor);

/// <summary>
/// Aviso de recompra: cliente que já passou da data prevista de nova compra de um produto com
/// <see cref="RevendaApp.Domain.Entities.Produto.AvisarRecompra"/>. A data prevista é
/// <c>DataUltimaCompra + IntervaloMedioDias</c> (intervalo aprendido das vendas).
/// </summary>
public sealed record RecompraItem(
    Guid ClienteId,
    string ClienteNome,
    string ClienteTelefone,
    Guid ProdutoId,
    string ProdutoNome,
    DateTime DataUltimaCompra,
    decimal IntervaloMedioDias,
    DateTime DataPrevista,
    int DiasDecorridos,
    int QuantidadeCompras);