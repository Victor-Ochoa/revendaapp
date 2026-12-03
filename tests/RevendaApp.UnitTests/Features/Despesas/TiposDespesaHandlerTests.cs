using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common.Despesas;
using RevendaApp.Web.Features.Despesas.TiposDespesa;

namespace RevendaApp.UnitTests.Features.Despesas;

/// <summary>
/// Handlers do cadastro de tipos de despesa: unicidade de nome case-insensitive, bloqueio de
/// exclusão de tipo em uso e cobertura dos vínculos pelos tipos padrão.
/// </summary>
public class TiposDespesaHandlerTests
{
    [Fact]
    public async Task Nome_duplicado_case_insensitive_lanca()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        await new CriarTipoDespesaCommandHandler(db, tenant)
            .Handle(new CriarTipoDespesaCommand("Combustível", VinculoDespesa.Veiculo), default);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("COMBUSTÍVEL", VinculoDespesa.Veiculo), default));
    }

    [Fact]
    public async Task Nao_exclui_tipo_em_uso()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
            .Handle(new CriarTipoDespesaCommand("Vale", VinculoDespesa.Funcionario), default);
        db.Despesas.Add(new Despesa("Vale de dezembro", tipoId, 200m, new DateOnly(2026, 12, 20)));
        await db.SaveChangesAsync();

        var excluiu = await new ExcluirTipoDespesaCommandHandler(db, tenant)
            .Handle(new ExcluirTipoDespesaCommand(tipoId), default);

        Assert.False(excluiu);
        Assert.NotNull(await db.TiposDespesa.FindAsync(tipoId));
    }

    [Fact]
    public async Task Nao_exclui_tipo_padrao_mesmo_sem_uso()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var tipo = new TipoDespesa("Conta de luz", VinculoDespesa.Nenhum, padrao: true);
        db.TiposDespesa.Add(tipo);
        await db.SaveChangesAsync();

        var excluiu = await new ExcluirTipoDespesaCommandHandler(db, tenant)
            .Handle(new ExcluirTipoDespesaCommand(tipo.Id), default);

        Assert.False(excluiu);
    }

    [Fact]
    public async Task Exclui_tipo_sem_uso_e_nao_padrao()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
            .Handle(new CriarTipoDespesaCommand("Frete", VinculoDespesa.Nenhum), default);

        var excluiu = await new ExcluirTipoDespesaCommandHandler(db, tenant)
            .Handle(new ExcluirTipoDespesaCommand(tipoId), default);

        Assert.True(excluiu);
        Assert.Null(await db.TiposDespesa.FindAsync(tipoId));
    }

    [Fact]
    public void Tipos_padrao_cobrem_os_vinculos_do_spec()
    {
        Assert.Contains(TiposDespesaPadrao.Todos, t => t.Vinculo == VinculoDespesa.Veiculo);
        Assert.Contains(TiposDespesaPadrao.Todos, t => t.Vinculo == VinculoDespesa.Funcionario);
        Assert.Contains(TiposDespesaPadrao.Todos, t => t.Vinculo == VinculoDespesa.Produto);
        Assert.Contains(TiposDespesaPadrao.Todos, t => t.Vinculo == VinculoDespesa.Nenhum);
    }

    [Fact]
    public async Task Cadastro_de_tipo_de_despesa_grava_auditoria_da_empresa()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        await new CriarTipoDespesaCommandHandler(db, tenant)
            .Handle(new CriarTipoDespesaCommand("Frete", VinculoDespesa.Nenhum), default);

        var registro = Assert.Single(await db.RegistrosAuditoria.ToListAsync());
        Assert.Equal(RegistroAuditoria.Acoes.TipoDespesaCriado, registro.Acao);
        Assert.Equal(TenantTeste.EmpresaId, registro.EmpresaId);
        Assert.Contains("Frete", registro.Detalhes);
    }
}