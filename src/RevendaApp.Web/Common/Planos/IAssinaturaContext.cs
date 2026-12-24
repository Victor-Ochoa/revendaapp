using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Common.Planos;

/// <summary>
/// Decide, para a empresa corrente, o que o plano libera e se a assinatura permite escrever.
/// É a abstração que o <see cref="AssinaturaBehavior{TMessage,TResponse}"/> e a UI consultam.
/// </summary>
public interface IAssinaturaContext
{
    /// <summary>Plano da empresa corrente (modo central = <see cref="PlanoAssinatura.Ouro"/>).</summary>
    PlanoAssinatura Plano { get; }

    /// <summary>Status derivado da assinatura da empresa corrente.</summary>
    StatusAssinatura Status { get; }

    /// <summary>Indica se a assinatura permite gravar dados de domínio (falso = somente leitura).</summary>
    bool PodeEscrever { get; }

    /// <summary>Indica se está no modo central (super admin sem empresa) — libera tudo.</summary>
    bool ModoCentral { get; }

    /// <summary>Indica se o plano atual libera o <paramref name="modulo"/>.</summary>
    bool PermiteModulo(ModuloPlano modulo);

    /// <summary>
    /// Carrega a empresa do tenant (uma vez por escopo) e recalcula plano/status. Devolve a empresa
    /// ou <c>null</c> no modo central.
    /// </summary>
    ValueTask<Empresa?> ObterAsync(CancellationToken cancellationToken = default);
}