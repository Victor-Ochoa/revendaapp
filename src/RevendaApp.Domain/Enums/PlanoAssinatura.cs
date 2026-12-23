namespace RevendaApp.Domain.Enums;

/// <summary>
/// Plano comercial da empresa (tenant). Define o que a empresa pode fazer no app e quantos
/// usuários pode ter — ver <see cref="Assinatura.PlanoDefinicao"/>.
/// </summary>
public enum PlanoAssinatura
{
    /// <summary>Gratuito e limitado: só o núcleo operacional, 1 usuário.</summary>
    Gratis = 0,

    /// <summary>Pago e barato: acrescenta fiado, vasilhames, recorrência e relatórios, até 3 usuários.</summary>
    Prata = 1,

    /// <summary>Pago completo: todos os módulos e usuários ilimitados.</summary>
    Ouro = 2,
}