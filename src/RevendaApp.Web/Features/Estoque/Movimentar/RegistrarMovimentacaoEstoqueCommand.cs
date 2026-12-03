using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Estoque.Movimentar;

/// <summary>
/// Registra uma movimentação de estoque (entrada, saída ou ajuste) de um produto.
/// Em produtos que <see cref="Produto.ControlaVasilhame"/>, a entrada (compra) exige a entrega de
/// <c>Quantidade</c> vasilhames vazios ao fornecedor (Estoque +N e Vasilhames −N) e a saída
/// manual não mexe em vazios (as vendas tratam troca/empréstimo no RegistrarVendaCommandHandler).
/// </summary>
/// <remarks>
/// Os parâmetros de despesa são opcionais: quando <see cref="ValorDespesa"/> é informado numa
/// entrada, o handler cria também uma despesa de compra de estoque vinculada ao produto, no mesmo
/// <c>SaveChanges</c>. <see cref="DespesaPagaNoAto"/> = <c>true</c> (à vista) grava o pagamento na
/// data do movimento; <c>false</c> (boleto/a prazo) exige <see cref="DataVencimentoDespesa"/> e
/// deixa a despesa em aberto.
/// </remarks>
public sealed record RegistrarMovimentacaoEstoqueCommand(
    Guid ProdutoId,
    TipoMovimentacaoEstoque Tipo,
    int Quantidade,
    string? Motivo,
    decimal? ValorDespesa = null,
    DateOnly? DataVencimentoDespesa = null,
    bool DespesaPagaNoAto = true) : ICommand<bool>;