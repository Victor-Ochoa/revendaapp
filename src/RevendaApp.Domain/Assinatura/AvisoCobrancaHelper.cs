using RevendaApp.Domain.Enums;

namespace RevendaApp.Domain.Assinatura;

/// <summary>Urgência de cobrança de uma assinatura, para a central.</summary>
public enum AvisoCobranca
{
    /// <summary>Sem nada a cobrar: em dia, plano gratuito, isenta ou sem vencimento.</summary>
    Nenhum,

    /// <summary>Vence dentro da janela de antecedência — hora de avisar o cliente.</summary>
    AVencer,

    /// <summary>Já venceu (carência ou somente leitura) — cobrar agora.</summary>
    Vencida,
}

/// <summary>
/// Regra única do aviso de cobrança da central: quando a assinatura de uma empresa exige ação.
/// </summary>
/// <remarks>
/// <para>
/// Separado de <see cref="StatusAssinaturaHelper"/> de propósito: o status responde "a empresa pode
/// operar?" (e bloqueia a escrita), enquanto o aviso responde "a central deve cobrar?" — uma
/// assinatura <see cref="StatusAssinatura.Ativa"/> que vence em três dias está operando normalmente e
/// mesmo assim precisa de cobrança.
/// </para>
/// <para>
/// <b>Plano Grátis e empresa isenta nunca geram aviso:</b> não há o que cobrar. Sem vencimento também
/// não há data para avisar — evitar inventar urgência a partir de dado ausente.
/// </para>
/// </remarks>
public static class AvisoCobrancaHelper
{
    /// <summary>
    /// Dias de antecedência com que a central começa a avisar sobre o vencimento. Uma semana dá
    /// tempo de contatar o cliente e receber antes de a operação entrar em carência.
    /// </summary>
    public const int DiasDeAviso = 7;

    /// <summary>Avalia a urgência de cobrança de uma assinatura.</summary>
    public static AvisoCobranca Avaliar(
        PlanoAssinatura plano,
        DateOnly? vencimentoEm,
        bool isento,
        DateOnly hoje)
    {
        if (isento || plano == PlanoAssinatura.Gratis || vencimentoEm is not { } vencimento)
        {
            return AvisoCobranca.Nenhum;
        }

        if (vencimento < hoje)
        {
            return AvisoCobranca.Vencida;
        }

        return vencimento.DayNumber - hoje.DayNumber <= DiasDeAviso
            ? AvisoCobranca.AVencer
            : AvisoCobranca.Nenhum;
    }

    /// <summary>
    /// Dias até o vencimento (negativo quando já venceu); <c>null</c> quando não há vencimento.
    /// </summary>
    public static int? DiasRestantes(DateOnly? vencimentoEm, DateOnly hoje) =>
        vencimentoEm is { } vencimento ? vencimento.DayNumber - hoje.DayNumber : null;
}