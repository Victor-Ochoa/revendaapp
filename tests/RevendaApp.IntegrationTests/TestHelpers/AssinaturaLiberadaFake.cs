using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.IntegrationTests.TestHelpers;

/// <summary>
/// <see cref="IAssinaturaContext"/> liberado (Ouro/ilimitado) para testes de integração que não
/// existem para exercitar plano. O cenário comercial é provado em <c>AssinaturaFeatureTests</c>.
/// </summary>
public sealed class AssinaturaLiberadaFake : IAssinaturaContext
{
    public PlanoAssinatura Plano => PlanoAssinatura.Ouro;

    public StatusAssinatura Status => StatusAssinatura.Isenta;

    public bool PodeEscrever => true;

    public bool ModoCentral => false;

    public bool PermiteModulo(ModuloPlano modulo) => true;

    public ValueTask<Empresa?> ObterAsync(CancellationToken cancellationToken = default) =>
        new((Empresa?)null);
}