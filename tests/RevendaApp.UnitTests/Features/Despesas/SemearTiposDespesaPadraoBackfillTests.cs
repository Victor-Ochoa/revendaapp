using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common.Despesas;
using RevendaApp.Web.Features.Despesas.Seed;

namespace RevendaApp.UnitTests.Features.Despesas;

/// <summary>
/// Backfill de bootstrap: garante os tipos de despesa padrão em TODAS as empresas existentes,
/// não só nas criadas a partir de agora.
/// </summary>
/// <remarks>
/// <b>Por que importa:</b> o módulo de despesas foi entregue depois de empresas já existirem em
/// Produção. A semeadura só rodava no caminho de criação de empresa e no seed demo (desligado em
/// Produção), então a empresa antiga ficou sem os tipos padrão e a tela de despesas inutilizável.
/// O backfill é idempotente e se auto-cura em qualquer empresa sem tipos.
/// </remarks>
public class SemearTiposDespesaPadraoBackfillTests
{
    /// <summary>
    /// Fábrica que abre um contexto NOVO e tenant-bound na mesma base InMemory do cenário — o
    /// backfill faz <c>await using</c> no contexto que recebe, então não pode devolver o mesmo.
    /// </summary>
    private static Func<Guid, AppDbContext> Fabrica(string banco) =>
        empresaId => InMemoryDbContextFactory.Create(empresaId, nomeBanco: banco);

    private static async Task<Guid> CriarEmpresaAsync(string banco, string identificador, string nome)
    {
        await using var central = InMemoryDbContextFactory.Create(nomeBanco: banco);
        var empresa = new Empresa(identificador, nome);
        central.Set<Empresa>().Add(empresa);
        await central.SaveChangesAsync();
        return empresa.Id;
    }

    [Fact]
    public async Task Semeia_tipos_padrao_para_empresa_que_ja_existia_sem_tipos()
    {
        var banco = Guid.NewGuid().ToString();
        var empresaId = await CriarEmpresaAsync(banco, "andre-gas", "André Gas e Água");

        await using var central = InMemoryDbContextFactory.Create(nomeBanco: banco);
        var resultado = await SemearTiposDespesaPadraoBackfill.ExecutarAsync(
            central, Fabrica(banco), CancellationToken.None);

        await using var leitura = InMemoryDbContextFactory.Create(empresaId, nomeBanco: banco);
        var tipos = await leitura.TiposDespesa.ToListAsync();

        Assert.Equal(1, resultado.EmpresasSemeadas);
        Assert.Equal(TiposDespesaPadrao.Todos.Count, tipos.Count);
        Assert.All(tipos, tipo =>
        {
            Assert.Equal(empresaId, tipo.EmpresaId);
            Assert.True(tipo.Padrao);
        });
    }

    [Fact]
    public async Task Nao_toca_empresa_que_ja_tem_tipos()
    {
        var banco = Guid.NewGuid().ToString();
        var empresaId = await CriarEmpresaAsync(banco, "andre-gas", "André Gas e Água");

        // A empresa já organizou os próprios tipos: o backfill não pode semear por cima.
        await using (var db = InMemoryDbContextFactory.Create(empresaId, nomeBanco: banco))
        {
            db.TiposDespesa.Add(new TipoDespesa("Meu tipo", RevendaApp.Domain.Enums.VinculoDespesa.Nenhum));
            await db.SaveChangesAsync();
        }

        await using var central = InMemoryDbContextFactory.Create(nomeBanco: banco);
        var resultado = await SemearTiposDespesaPadraoBackfill.ExecutarAsync(
            central, Fabrica(banco), CancellationToken.None);

        await using var leitura = InMemoryDbContextFactory.Create(empresaId, nomeBanco: banco);
        var tipos = await leitura.TiposDespesa.ToListAsync();

        Assert.Equal(0, resultado.EmpresasSemeadas);
        Assert.Single(tipos);
        Assert.Equal("Meu tipo", tipos[0].Nome);
    }

    [Fact]
    public async Task Semeia_apenas_empresas_sem_tipos_quando_ha_varias()
    {
        var banco = Guid.NewGuid().ToString();
        var comTipos = await CriarEmpresaAsync(banco, "empresa-a", "Empresa A");
        var semTipos = await CriarEmpresaAsync(banco, "empresa-b", "Empresa B");

        await using (var db = InMemoryDbContextFactory.Create(comTipos, nomeBanco: banco))
        {
            db.TiposDespesa.Add(new TipoDespesa("Já configurado", RevendaApp.Domain.Enums.VinculoDespesa.Nenhum));
            await db.SaveChangesAsync();
        }

        await using var central = InMemoryDbContextFactory.Create(nomeBanco: banco);
        var resultado = await SemearTiposDespesaPadraoBackfill.ExecutarAsync(
            central, Fabrica(banco), CancellationToken.None);

        await using var leituraA = InMemoryDbContextFactory.Create(comTipos, nomeBanco: banco);
        await using var leituraB = InMemoryDbContextFactory.Create(semTipos, nomeBanco: banco);

        Assert.Equal(2, resultado.EmpresasAnalisadas);
        Assert.Equal(1, resultado.EmpresasSemeadas);
        Assert.Single(await leituraA.TiposDespesa.ToListAsync());
        Assert.Equal(TiposDespesaPadrao.Todos.Count, await leituraB.TiposDespesa.CountAsync());
    }

    [Fact]
    public async Task E_idempotente_ao_rodar_duas_vezes()
    {
        var banco = Guid.NewGuid().ToString();
        var empresaId = await CriarEmpresaAsync(banco, "andre-gas", "André Gas e Água");

        await using var central = InMemoryDbContextFactory.Create(nomeBanco: banco);
        await SemearTiposDespesaPadraoBackfill.ExecutarAsync(central, Fabrica(banco), CancellationToken.None);
        var segundo = await SemearTiposDespesaPadraoBackfill.ExecutarAsync(central, Fabrica(banco), CancellationToken.None);

        await using var leitura = InMemoryDbContextFactory.Create(empresaId, nomeBanco: banco);

        Assert.Equal(0, segundo.EmpresasSemeadas);
        Assert.Equal(TiposDespesaPadrao.Todos.Count, await leitura.TiposDespesa.CountAsync());
    }
}