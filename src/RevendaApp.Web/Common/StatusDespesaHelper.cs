using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Common;

/// <summary>
/// Regra única de status de despesa, compartilhada por tela, dashboard e relatório — para não
/// existirem duas verdades sobre "esta conta está atrasada?".
/// </summary>
public static class StatusDespesaHelper
{
    /// <summary>
    /// Calcula o status a partir da data de pagamento e do vencimento, comparando o vencimento
    /// com <paramref name="hoje"/> (dia civil de Brasília).
    /// </summary>
    public static StatusDespesa Calcular(DateOnly? dataPagamento, DateOnly dataVencimento, DateOnly hoje)
    {
        if (dataPagamento is not null)
        {
            return StatusDespesa.Paga;
        }

        return dataVencimento < hoje ? StatusDespesa.Atrasada : StatusDespesa.EmAberto;
    }
}