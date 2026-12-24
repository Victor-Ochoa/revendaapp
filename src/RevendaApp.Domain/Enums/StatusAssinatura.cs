namespace RevendaApp.Domain.Enums;

/// <summary>
/// Situação da assinatura de uma empresa, <b>derivada</b> (nunca gravada) a partir do plano, do
/// vencimento e da isenção — mesmo padrão de <see cref="StatusDespesa"/>. É o que decide se a
/// empresa pode escrever dados de domínio.
/// </summary>
public enum StatusAssinatura
{
    /// <summary>Dentro do prazo, plano gratuito ou sem vencimento definido.</summary>
    Ativa,

    /// <summary>Empresa isenta (fundador/design partner): nunca vence, nunca bloqueia.</summary>
    Isenta,

    /// <summary>Venceu há pouco: continua escrevendo, com aviso na tela.</summary>
    EmCarencia,

    /// <summary>Venceu além da carência: somente leitura até regularizar o pagamento.</summary>
    Vencida,
}