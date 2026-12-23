using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Home;

namespace RevendaApp.UnitTests.Features.Home;

/// <summary>
/// Despesas no dashboard: o lucro líquido só desconta despesas pagas dentro do período, e as
/// despesas em aberto aparecem em atrasadas / a vencer sem afetar o líquido.
/// </summary>
public class DashboardDespesasTests
{
    private static async Task<Guid> PrepararTipoAsync(AppDbContext db)
    {
        db.TiposDespesa.Add(new TipoDespesa("Luz", VinculoDespesa.Nenhum));
        await db.SaveChangesAsync();
        return (await db.TiposDespesa.FirstAsync()).Id;
    }

    [Fact]
    public async Task Despesa_paga_fora_do_periodo_nao_altera_o_lucro_liquido()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var tipoId = await PrepararTipoAsync(db);

        db.Despesas.Add(new Despesa("Luz do mês passado", tipoId, 300m,
            hoje.AddDays(-40), dataPagamento: hoje.AddDays(-40)));
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaContextFakePlano())
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        Assert.Equal(0m, resultado.DespesasPagasNoPeriodo);
        Assert.Equal(resultado.LucroTotal, resultado.LucroLiquido);
    }

    [Fact]
    public async Task Despesa_paga_hoje_reduz_o_lucro_liquido()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var tipoId = await PrepararTipoAsync(db);

        db.Despesas.Add(new Despesa("Luz", tipoId, 120m, hoje, dataPagamento: hoje));
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaContextFakePlano())
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        Assert.Equal(120m, resultado.DespesasPagasNoPeriodo);
        Assert.Equal(resultado.LucroTotal - 120m, resultado.LucroLiquido);
    }

    [Fact]
    public async Task Despesa_vencida_entra_em_atrasadas_e_nao_no_liquido()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var tipoId = await PrepararTipoAsync(db);

        db.Despesas.Add(new Despesa("Luz vencida", tipoId, 250m, hoje.AddDays(-5)));
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaContextFakePlano())
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        Assert.Equal(1, resultado.DespesasAtrasadasQuantidade);
        Assert.Equal(250m, resultado.DespesasAtrasadasTotal);
        Assert.Equal(resultado.LucroTotal, resultado.LucroLiquido);
    }

    [Fact]
    public async Task Despesa_a_vencer_em_sete_dias_entra_no_quadro()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var tipoId = await PrepararTipoAsync(db);

        db.Despesas.Add(new Despesa("Internet", tipoId, 80m, hoje.AddDays(3)));
        db.Despesas.Add(new Despesa("Distante", tipoId, 999m, hoje.AddDays(30)));
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaContextFakePlano())
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        Assert.Equal(1, resultado.DespesasAVencerQuantidade);
        Assert.Equal(80m, resultado.DespesasAVencerTotal);
    }

    [Fact]
    public async Task Despesa_excluida_nao_entra_em_nenhuma_soma()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var tipoId = await PrepararTipoAsync(db);

        var despesa = new Despesa("Luz", tipoId, 500m, hoje.AddDays(-1));
        despesa.Excluir();
        db.Despesas.Add(despesa);
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaContextFakePlano())
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        Assert.Equal(0m, resultado.DespesasEmAbertoTotal);
        Assert.Equal(0, resultado.DespesasAtrasadasQuantidade);
    }

    /// <summary>
    /// O dashboard é do plano Grátis, mas os blocos de despesas são do Ouro. Sem a checagem, um
    /// cliente Grátis veria o lucro líquido e as contas a pagar de graça — o módulo inteiro
    /// (telas e handlers) recusa esse plano, e o resumo não pode ser a porta dos fundos.
    /// </summary>
    [Fact]
    public async Task Plano_gratis_nao_recebe_numeros_de_despesas_no_dashboard()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var tipoId = await PrepararTipoAsync(db);

        db.Despesas.Add(new Despesa("Luz", tipoId, 120m, hoje, dataPagamento: hoje));
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(
                db, tenant, TimeProvider.System, new AssinaturaContextFakePlano(PlanoAssinatura.Gratis))
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        Assert.False(resultado.PermiteDespesas);
        Assert.Equal(0m, resultado.DespesasPagasNoPeriodo);
        Assert.Equal(0m, resultado.DespesasEmAbertoTotal);
        Assert.Equal(0, resultado.DespesasAtrasadasQuantidade);
        Assert.Equal(0, resultado.DespesasAVencerQuantidade);

        // O lucro líquido cai para o lucro de vendas: sem o módulo, a despesa paga não é descontada
        // porque nem é lida — nunca porque o valor foi "escondido" na conta.
        Assert.Equal(resultado.LucroTotal, resultado.LucroLiquido);
    }

    /// <summary>Controle positivo: no Ouro as despesas voltam a entrar no resumo.</summary>
    [Fact]
    public async Task Plano_ouro_recebe_numeros_de_despesas_no_dashboard()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var tipoId = await PrepararTipoAsync(db);

        db.Despesas.Add(new Despesa("Luz", tipoId, 120m, hoje, dataPagamento: hoje));
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(
                db, tenant, TimeProvider.System, new AssinaturaContextFakePlano(PlanoAssinatura.Ouro))
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        Assert.True(resultado.PermiteDespesas);
        Assert.Equal(120m, resultado.DespesasPagasNoPeriodo);
        Assert.Equal(resultado.LucroTotal - 120m, resultado.LucroLiquido);
    }
}