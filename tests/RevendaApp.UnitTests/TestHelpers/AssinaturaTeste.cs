using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.UnitTests.TestHelpers;

/// <summary>
/// Cria um <see cref="IAssinaturaContext"/> "liberado" para testes que não existem para exercitar
/// plano. Usa um <see cref="AssinaturaContext"/> real sobre o mesmo <see cref="AppDbContext"/> com
/// o plano mais completo, de modo que as checagens de módulo passem sem tocar no banco de tenant.
/// </summary>
public static class AssinaturaTeste
{
    /// <summary>Contexto liberado (Ouro/ilimitado) sobre o <paramref name="db"/> informado.</summary>
    public static IAssinaturaContext Liberada(AppDbContext db, ITenantContext tenant) =>
        new AssinaturaContextFakePlano();
}