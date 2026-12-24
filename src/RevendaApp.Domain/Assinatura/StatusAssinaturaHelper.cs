using RevendaApp.Domain.Enums;

namespace RevendaApp.Domain.Assinatura;

/// <summary>
/// Regra única de status da assinatura, compartilhada por handler, interceptor e tela — para não
/// existirem duas verdades sobre "esta empresa está em dia?".
/// </summary>
public static class StatusAssinaturaHelper
{
    /// <summary>
    /// Dias de tolerância após o vencimento em que a empresa continua operando normalmente (só com
    /// aviso na tela). Depois disso entra em somente leitura.
    /// </summary>
    public const int DiasDeCarencia = 30;

    /// <summary>
    /// Calcula o status a partir do plano, do vencimento e da isenção, comparando o vencimento com
    /// <paramref name="hoje"/> (dia civil de Brasília).
    /// </summary>
    /// <remarks>
    /// A ordem das regras importa: <b>isento</b> vence tudo (nunca bloqueia), e <b>gratuito</b> nunca
    /// tem vencimento, então também nunca bloqueia. Só plano pago com vencimento pode entrar em
    /// carência ou vencer.
    /// </remarks>
    public static StatusAssinatura Calcular(
        PlanoAssinatura plano,
        DateOnly? vencimentoEm,
        bool isento,
        DateOnly hoje)
    {
        if (isento)
        {
            return StatusAssinatura.Isenta;
        }

        if (plano == PlanoAssinatura.Gratis || vencimentoEm is not { } vencimento)
        {
            return StatusAssinatura.Ativa;
        }

        if (vencimento >= hoje)
        {
            return StatusAssinatura.Ativa;
        }

        var diasVencido = hoje.DayNumber - vencimento.DayNumber;
        return diasVencido <= DiasDeCarencia
            ? StatusAssinatura.EmCarencia
            : StatusAssinatura.Vencida;
    }

    /// <summary>Indica se o status permite gravar dados de domínio.</summary>
    public static bool PermiteEscrita(StatusAssinatura status) => status != StatusAssinatura.Vencida;
}