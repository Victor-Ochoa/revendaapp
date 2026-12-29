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

    /// <summary>
    /// A despesa de compra de estoque (vínculo Produto) é o custo da mercadoria e já está embutida
    /// no lucro de cada venda (<c>ItemVenda.PrecoCustoUnitario</c>). Descontá-la de novo do lucro
    /// líquido conta o custo duas vezes. Ela continua entrando nas despesas pagas do período — só
    /// não é subtraída do líquido.
    /// </summary>
    [Fact]
    public async Task Compra_de_estoque_paga_nao_reduz_o_lucro_liquido_porque_o_custo_ja_esta_no_lucro_da_venda()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        db.TiposDespesa.Add(new TipoDespesa("Compra de estoque", VinculoDespesa.Produto));
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);
        var cliente = new Cliente("Maria", "11999999999", "Rua A, 10");
        db.Produtos.Add(produto);
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        var compraId = db.TiposDespesa.First().Id;

        // Venda de 2 botijões hoje: faturamento 200 e lucro 80 — o custo já está no lucro.
        var venda = new Venda(cliente.Id, FormaPagamento.Dinheiro,
            new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, DateTime.UtcNow.Day, 12, 0, 0, DateTimeKind.Utc));
        venda.AdicionarItem(produto.Id, 2, 100m, 60m);
        db.Vendas.Add(venda);

        // A compra que repõe o estoque é lançada como despesa paga vinculada ao produto.
        db.Despesas.Add(new Despesa("Compra de 10 Botijão", compraId, 600m, hoje,
            dataPagamento: hoje, produtoId: produto.Id));
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaContextFakePlano())
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        // A compra conta como despesa paga do período...
        Assert.Equal(600m, resultado.DespesasPagasNoPeriodo);
        Assert.Equal(80m, resultado.LucroTotal);
        // ...mas NÃO é subtraída do lucro líquido: o custo já foi descontado no lucro da venda.
        Assert.Equal(resultado.LucroTotal, resultado.LucroLiquido);
        Assert.Equal(0m, resultado.DespesasDeduzidasNoLucro);
    }

    /// <summary>
    /// Cenário misto: a compra de estoque não reduz o líquido, mas as demais despesas pagas
    /// continuam reduzindo. E a compra em aberto (não paga) não entra nem no KPI nem no líquido.
    /// </summary>
    [Fact]
    public async Task So_as_despesas_operacionais_pagas_reduzem_o_liquido_e_a_compra_em_aberto_nao_entra()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        var compra = new TipoDespesa("Compra de estoque", VinculoDespesa.Produto);
        var luz = new TipoDespesa("Luz", VinculoDespesa.Nenhum);
        db.TiposDespesa.AddRange(compra, luz);
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);
        var cliente = new Cliente("Maria", "11999999999", "Rua A, 10");
        db.Produtos.Add(produto);
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        var venda = new Venda(cliente.Id, FormaPagamento.Dinheiro,
            new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, DateTime.UtcNow.Day, 12, 0, 0, DateTimeKind.Utc));
        venda.AdicionarItem(produto.Id, 2, 100m, 60m); // lucro 80
        db.Vendas.Add(venda);

        // Compra PAGA (custo de mercadoria) — não reduz o líquido.
        db.Despesas.Add(new Despesa("Compra paga", compra.Id, 600m, hoje,
            dataPagamento: hoje, produtoId: produto.Id));
        // Compra EM ABERTO — nem no KPI de pagas, nem no líquido.
        db.Despesas.Add(new Despesa("Compra a prazo", compra.Id, 400m, hoje.AddDays(10), produtoId: produto.Id));
        // Conta operacional PAGA — reduz o líquido.
        db.Despesas.Add(new Despesa("Luz", luz.Id, 30m, hoje, dataPagamento: hoje));
        await db.SaveChangesAsync();

        var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaContextFakePlano())
            .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

        // KPI de despesas pagas: compra paga (600) + luz (30). A compra em aberto fica de fora.
        Assert.Equal(630m, resultado.DespesasPagasNoPeriodo);
        // Só a luz reduz o líquido; a compra paga não.
        Assert.Equal(30m, resultado.DespesasDeduzidasNoLucro);
        Assert.Equal(80m - 30m, resultado.LucroLiquido);
    }
}