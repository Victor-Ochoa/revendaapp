using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.IntegrationTests.TestHelpers;
using RevendaApp.Web.Common.Despesas;
using RevendaApp.Web.Features.Despesas.Seed;

namespace RevendaApp.IntegrationTests.Tests;

/// <summary>
/// Prova, contra o Postgres real, que o backfill de bootstrap semeia os tipos de despesa padrão
/// nas empresas que já existiam sem tipos — o cenário exato do deploy do módulo de despesas.
/// </summary>
/// <remarks>
/// <b>Por que importa:</b> em Produção a migração criou as tabelas <c>TiposDespesa</c>/<c>Despesas</c>
/// mas a empresa existente ficou sem os tipos padrão (a semeadura só rodava na criação de empresa e
/// no seed demo, desligado em Produção). Este teste pina a separação central/tenant da correção: a
/// leitura das empresas é cross-tenant (contexto central) e a escrita é tenant-bound, sem vazar
/// tipos de uma empresa para outra.
/// </remarks>
public class BackfillTiposDespesaBootstrapTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Semeia_tipos_padrao_em_empresa_existente_sem_tipos_e_isola_por_empresa()
    {
        var empresaA = fixture.EmpresaIdPadrao;
        Guid empresaB;
        using (var central = fixture.CreateDbContextCentral())
        {
            empresaB = (await EmpresaTestHelper.CriarEmpresaAsync(central, "Empresa Backfill")).Id;
        }

        // Cenário do deploy: a empresa A existe mas ficou sem tipos de despesa.
        Assert.Empty(await LerTiposAsync(empresaA));

        // Empresa B já tem um tipo próprio: o backfill não pode tocar nela.
        await using (var dbB = fixture.CreateDbContext(empresaB))
        {
            dbB.TiposDespesa.Add(new TipoDespesa("Configurado pela B", VinculoDespesa.Nenhum));
            await dbB.SaveChangesAsync();
        }

        ResultadoBackfillTiposDespesa resultado;
        using (var central = fixture.CreateDbContextCentral())
        {
            resultado = await SemearTiposDespesaPadraoBackfill.ExecutarAsync(
                central, id => fixture.CreateDbContext(id), CancellationToken.None);
        }

        var tiposA = await LerTiposAsync(empresaA);
        var tiposB = await LerTiposAsync(empresaB);

        Assert.Equal(2, resultado.EmpresasAnalisadas);
        Assert.Equal(1, resultado.EmpresasSemeadas);

        // Empresa A recebeu os 10 padrão, todos com o próprio EmpresaId.
        Assert.Equal(TiposDespesaPadrao.Todos.Count, tiposA.Count);
        Assert.All(tiposA, t => Assert.Equal(empresaA, t.EmpresaId));

        // Empresa B ficou com o único tipo que já tinha — nenhum vazamento entre tenants.
        Assert.Single(tiposB);
        Assert.Equal("Configurado pela B", tiposB[0].Nome);
    }

    [Fact]
    public async Task E_idempotente_contra_Postgres()
    {
        var empresa = fixture.EmpresaIdPadrao;

        using (var central = fixture.CreateDbContextCentral())
        {
            await SemearTiposDespesaPadraoBackfill.ExecutarAsync(
                central, id => fixture.CreateDbContext(id), CancellationToken.None);
        }

        ResultadoBackfillTiposDespesa segundo;
        using (var central = fixture.CreateDbContextCentral())
        {
            segundo = await SemearTiposDespesaPadraoBackfill.ExecutarAsync(
                central, id => fixture.CreateDbContext(id), CancellationToken.None);
        }

        Assert.Equal(0, segundo.EmpresasSemeadas);
        Assert.Equal(TiposDespesaPadrao.Todos.Count, (await LerTiposAsync(empresa)).Count);
    }

    private async Task<List<TipoDespesa>> LerTiposAsync(Guid empresaId)
    {
        await using var db = fixture.CreateDbContext(empresaId);
        return await db.TiposDespesa.OrderBy(t => t.Nome).ToListAsync();
    }
}