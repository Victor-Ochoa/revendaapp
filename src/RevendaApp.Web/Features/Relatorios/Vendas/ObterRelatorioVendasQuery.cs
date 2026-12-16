using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Relatorios;

namespace RevendaApp.Web.Features.Relatorios.Vendas;

/// <summary>
/// Faturamento, lucro, desconto e ticket do mês, por dia, por forma de pagamento e por
/// funcionário. <see cref="FuncionarioId"/> e <see cref="ClienteId"/> filtram todos os agregados
/// (nulo = todos) — a tabela de vendas individuais da tela usa os mesmos filtros, então os totais
/// da tabela fecham com os cards.
/// </summary>
public sealed record ObterRelatorioVendasQuery(
    PeriodoMes Periodo, Guid? FuncionarioId = null, Guid? ClienteId = null)
    : IQuery<RelatorioVendasResult>;

public sealed record RelatorioVendasResult(
    PeriodoMes Periodo,
    IReadOnlyList<VendaDoDia> PorDia,
    IReadOnlyList<VendaPorFormaNoMes> PorForma,
    decimal FaturamentoTotal,
    decimal LucroTotal,
    decimal DescontoTotal,
    int QuantidadeVendas,
    decimal TicketMedio,
    IReadOnlyList<VendaPorFuncionario> PorFuncionario,
    IReadOnlyList<VendaPorProduto> PorProduto);

public sealed record VendaPorFuncionario(
    Guid? FuncionarioId,
    string Nome,
    int Quantidade,
    decimal Faturamento,
    decimal Lucro,
    decimal Desconto,
    decimal TicketMedio);

/// <summary>
/// Um produto vendido no mês. Os valores são dos itens (sem o valor de entrega, que não é item):
/// <see cref="Faturamento"/> já é líquido do desconto rateado e <see cref="Lucro"/> segue
/// <c>VendaLucro.Reconhecido</c> — fiado só na proporção paga. <see cref="TicketMedio"/> é o
/// preço médio praticado por unidade no período.
/// </summary>
public sealed record VendaPorProduto(
    Guid ProdutoId,
    string Nome,
    int Quantidade,
    decimal Faturamento,
    decimal Lucro,
    decimal Desconto,
    decimal TicketMedio);

/// <summary>Um dia do mês. O lucro segue <c>VendaLucro.Reconhecido</c> (fiado só na proporção paga).</summary>
public sealed record VendaDoDia(int Dia, int Quantidade, decimal Faturamento, decimal Lucro, decimal Desconto);

public sealed record VendaPorFormaNoMes(FormaPagamento Forma, int Quantidade, decimal Valor);