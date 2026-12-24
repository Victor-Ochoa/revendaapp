using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;
using RevendaApp.Web.Common.Relatorios;

namespace RevendaApp.Web.Features.Relatorios.Vendas;

/// <summary>
/// Faturamento, lucro, desconto e ticket do período, por dia, por forma de pagamento e por
/// funcionário. <see cref="FuncionarioId"/> e <see cref="ClienteId"/> filtram todos os agregados
/// (nulo = todos) — a tabela de vendas individuais da tela usa os mesmos filtros, então os totais
/// da tabela fecham com os cards.
/// </summary>
/// <param name="Periodo">Intervalo de datas de Brasília (inclusive nas duas pontas).</param>
/// <param name="FuncionarioId">Vendedor a filtrar (nulo = todos).</param>
/// <param name="ClienteId">Cliente exato a filtrar (nulo = todos).</param>
/// <param name="Canal">
/// Recorte portaria × tele-entrega. <see cref="FiltroCanalVenda.Portaria"/> e
/// <see cref="FiltroCanalVenda.TeleEntrega"/> exigem o cliente de portaria configurado na empresa;
/// sem ele, o handler lança em vez de devolver um número sem significado.
/// </param>
public sealed record ObterRelatorioVendasQuery(
    PeriodoRelatorio Periodo,
    Guid? FuncionarioId = null,
    Guid? ClienteId = null,
    FiltroCanalVenda Canal = FiltroCanalVenda.Todas)
    : IQuery<RelatorioVendasResult>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.RelatorioPeriodo;
}

/// <summary>Recorte do relatório de vendas entre as vendas de portaria e as de tele-entrega.</summary>
public enum FiltroCanalVenda
{
    /// <summary>Todas as vendas (comportamento padrão).</summary>
    Todas,

    /// <summary>Somente as vendas do cliente de portaria da empresa.</summary>
    Portaria,

    /// <summary>Todas as vendas, exceto as do cliente de portaria.</summary>
    TeleEntrega,
}

/// <summary>Rótulos de exibição pt-BR de <see cref="FiltroCanalVenda"/>.</summary>
public static class FiltroCanalVendaExtensions
{
    /// <summary>Rótulo amigável do recorte portaria × tele-entrega (ex.: "Tele-entrega").</summary>
    public static string Rotulo(this FiltroCanalVenda canal) => canal switch
    {
        FiltroCanalVenda.Todas => "Todas as vendas",
        FiltroCanalVenda.Portaria => "Portaria",
        FiltroCanalVenda.TeleEntrega => "Tele-entrega",
        _ => canal.ToString(),
    };
}

public sealed record RelatorioVendasResult(
    PeriodoRelatorio Periodo,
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

/// <summary>
/// Um dia do período. <see cref="Dia"/> é a data (e não o número do dia) porque o intervalo pode
/// cruzar meses. O lucro segue <c>VendaLucro.Reconhecido</c> (fiado só na proporção paga).
/// </summary>
public sealed record VendaDoDia(DateOnly Dia, int Quantidade, decimal Faturamento, decimal Lucro, decimal Desconto);

public sealed record VendaPorFormaNoMes(FormaPagamento Forma, int Quantidade, decimal Valor);