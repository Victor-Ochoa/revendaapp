using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.UnitTests.TestHelpers;

/// <summary>
/// <see cref="IAssinaturaContext"/> de teste: fixa o plano e, opcionalmente, o limite de escrita,
/// sem tocar no banco. Usado pelos testes de handler que agora recebem a assinatura no construtor.
/// </summary>
public sealed class AssinaturaContextFakePlano(PlanoAssinatura plano = PlanoAssinatura.Ouro, bool podeEscrever = true)
    : IAssinaturaContext
{
    public PlanoAssinatura Plano { get; } = plano;

    public StatusAssinatura Status => StatusAssinatura.Ativa;

    public bool PodeEscrever { get; } = podeEscrever;

    public bool ModoCentral => false;

    public bool PermiteModulo(ModuloPlano modulo) =>
        RevendaApp.Domain.Assinatura.PlanoDefinicao.Obter(Plano).Permite(modulo);

    public ValueTask<Empresa?> ObterAsync(CancellationToken cancellationToken = default) =>
        new((Empresa?)null);
}