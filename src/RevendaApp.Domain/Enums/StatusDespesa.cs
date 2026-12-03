namespace RevendaApp.Domain.Enums;

/// <summary>
/// Situação de uma despesa, <b>derivada</b> (nunca gravada): paga quando há data de pagamento;
/// atrasada quando o vencimento já passou sem pagamento; em aberto nos demais casos.
/// </summary>
public enum StatusDespesa
{
    /// <summary>Ainda dentro do prazo e não paga.</summary>
    EmAberto,

    /// <summary>Venceu e continua sem pagamento.</summary>
    Atrasada,

    /// <summary>Possui data de pagamento.</summary>
    Paga,
}