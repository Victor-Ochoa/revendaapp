using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Assinatura;

/// <summary>
/// Responde o plano/status da empresa do tenant via <see cref="IAssinaturaContext"/>. Roda no
/// pipeline do Mediator, então participa do portão de serialização do <c>AppDbContext</c>.
/// </summary>
public sealed class ObterMinhaAssinaturaQueryHandler(IAssinaturaContext assinatura)
    : IQueryHandler<ObterMinhaAssinaturaQuery, MinhaAssinaturaResult>
{
    public async ValueTask<MinhaAssinaturaResult> Handle(
        ObterMinhaAssinaturaQuery query, CancellationToken cancellationToken)
    {
        var empresa = await assinatura.ObterAsync(cancellationToken);

        return assinatura.ModoCentral || empresa is null
            ? new MinhaAssinaturaResult(true, PlanoAssinatura.Ouro, StatusAssinatura.Isenta, null, 0m, true)
            : new MinhaAssinaturaResult(
                false,
                empresa.Plano,
                assinatura.Status,
                empresa.VencimentoEm,
                empresa.ValorMensal,
                empresa.Isento);
    }
}