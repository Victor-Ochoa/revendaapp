using System.Linq.Expressions;

using RevendaApp.Domain.Entities;

namespace RevendaApp.Web.Common.Despesas;

/// <summary>
/// Despesa que é <b>custo de mercadoria</b>: a compra de estoque lançada com vínculo a um produto
/// (<see cref="Despesa.ProdutoId"/> preenchido). O custo dessa mercadoria já entra no lucro de cada
/// venda por <c>ItemVenda.PrecoCustoUnitario</c>, então subtraí-la de novo do lucro líquido conta o
/// custo duas vezes — transformando lucro em prejuízo. Ela continua somando no total de despesas do
/// período; só não reduz o líquido.
/// </summary>
/// <remarks>
/// Regra única usada pelo dashboard e pelo relatório de despesas para não existirem duas verdades.
/// Despesas sem vínculo de produto (conta de luz, combustível, vale...) continuam sendo descontadas
/// normalmente.
/// </remarks>
public static class CustoDeMercadoria
{
    /// <summary>
    /// Expressão EF-traduzível: verdadeira para despesa que <b>não</b> é custo de mercadoria (ou
    /// seja, que deve ser descontada do lucro líquido). Uso típico:
    /// <c>db.Despesas.Where(CustoDeMercadoria.NaoEhCustoDeMercadoria)</c>.
    /// </summary>
    public static Expression<Func<Despesa, bool>> NaoEhCustoDeMercadoria => d => d.ProdutoId == null;

    /// <summary>
    /// Versão em memória para consultas que projetam colunas antes de somar (dashboard):
    /// <c>true</c> quando a despesa é custo de mercadoria e não pode ser subtraída do líquido.
    /// </summary>
    public static bool EhCustoDeMercadoria(Guid? produtoId) => produtoId is not null;
}