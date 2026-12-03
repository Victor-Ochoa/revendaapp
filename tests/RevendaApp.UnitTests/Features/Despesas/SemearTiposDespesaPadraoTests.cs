using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Enums;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common.Despesas;
using RevendaApp.Web.Features.Despesas.Seed;

namespace RevendaApp.UnitTests.Features.Despesas;

/// <summary>
/// A semeadura dos tipos padrão roda na criação de cada empresa e é idempotente: rodar duas vezes
/// não duplica os tipos nem sobrescreve o que o admin já editou.
/// </summary>
/// <remarks>
/// <b>Por que importa:</b> a rotina é chamada do caminho de criação de empresa (contexto central,
/// sem tenant) e do seed de demonstração. Se ela dependesse do <c>ITenantContext</c>, o primeiro
/// caminho lançaria <c>EmpresaIdRequerida</c> no meio da transação de criação da empresa.
/// </remarks>
public class SemearTiposDespesaPadraoTests
{
    [Fact]
    public async Task Semeia_os_tipos_padrao_da_empresa_uma_unica_vez()
    {
        var empresaId = Guid.NewGuid();
        await using var db = InMemoryDbContextFactory.Create();

        await SemearTiposDespesaPadrao.ExecutarAsync(db, empresaId, CancellationToken.None);
        var primeira = await db.TiposDespesa.IgnoreQueryFilters().CountAsync();
        await SemearTiposDespesaPadrao.ExecutarAsync(db, empresaId, CancellationToken.None);

        Assert.Equal(TiposDespesaPadrao.Todos.Count, primeira);
        Assert.Equal(primeira, await db.TiposDespesa.IgnoreQueryFilters().CountAsync());
        Assert.All(
            await db.TiposDespesa.IgnoreQueryFilters().ToListAsync(),
            tipo =>
            {
                Assert.Equal(empresaId, tipo.EmpresaId);
                Assert.True(tipo.Padrao);
                Assert.True(tipo.Ativo);
            });
    }

    [Fact]
    public async Task Nao_semeia_nada_quando_a_empresa_ja_tem_tipo_proprio()
    {
        var empresaId = Guid.NewGuid();
        await using var db = InMemoryDbContextFactory.Create(empresaId);

        db.TiposDespesa.Add(new RevendaApp.Domain.Entities.TipoDespesa("Meu tipo", VinculoDespesa.Nenhum));
        await db.SaveChangesAsync();

        await SemearTiposDespesaPadrao.ExecutarAsync(db, empresaId, CancellationToken.None);

        // Um único tipo: o que o admin criou. Semear os padrão por cima confundiria quem já
        // organizou a lista (e o índice único de nome normalizado poderia até falhar).
        Assert.Equal(1, await db.TiposDespesa.CountAsync());
    }

    [Fact]
    public async Task Semeia_apenas_para_a_empresa_informada()
    {
        var empresaA = Guid.NewGuid();
        var empresaB = Guid.NewGuid();
        await using var db = InMemoryDbContextFactory.Create();

        await SemearTiposDespesaPadrao.ExecutarAsync(db, empresaA, CancellationToken.None);

        Assert.Empty(await db.TiposDespesa.Where(t => t.EmpresaId == empresaB).ToListAsync());
        Assert.Equal(
            TiposDespesaPadrao.Todos.Count,
            await db.TiposDespesa.CountAsync(t => t.EmpresaId == empresaA));
    }
}