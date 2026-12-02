using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Relatorios.Despesas;

namespace RevendaApp.UnitTests.Features.Relatorios;

/// <summary>
/// Relatório de despesas: filtro por funcionário, período por data de pagamento (pagas) e
/// agregação por vínculo.
/// </summary>
public class RelatorioDespesasQueryHandlerTests
{
    [Fact]
    public async Task Relatorio_filtra_por_funcionario_e_periodo_de_pagamento()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        db.TiposDespesa.Add(new TipoDespesa("Vale", VinculoDespesa.Funcionario));
        var funcionaria = new Funcionario("Ana", "Atendente");
        db.Funcionarios.Add(funcionaria);
        await db.SaveChangesAsync();
        var tipoId = db.TiposDespesa.First().Id;

        db.Despesas.Add(new Despesa("Vale dezembro", tipoId, 200m, new DateOnly(2026, 12, 5),
            dataPagamento: new DateOnly(2026, 12, 6), funcionarioId: funcionaria.Id));
        db.Despesas.Add(new Despesa("Vale novembro", tipoId, 100m, new DateOnly(2026, 11, 5),
            dataPagamento: new DateOnly(2026, 11, 6), funcionarioId: funcionaria.Id));
        await db.SaveChangesAsync();

        var resultado = await new ObterRelatorioDespesasQueryHandler(db, tenant).Handle(
            new ObterRelatorioDespesasQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31),
                FuncionarioId: funcionaria.Id), default);

        Assert.Equal(200m, resultado.TotalGeral);
        Assert.Equal(1, resultado.Quantidade);
        Assert.Contains(resultado.PorVinculo, v => v.Total == 200m);
    }

    [Fact]
    public async Task Relatorio_filtra_por_tipo_e_status()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var luz = new TipoDespesa("Luz", VinculoDespesa.Nenhum);
        var agua = new TipoDespesa("Água", VinculoDespesa.Nenhum);
        db.TiposDespesa.AddRange(luz, agua);
        await db.SaveChangesAsync();

        db.Despesas.Add(new Despesa("Luz paga", luz.Id, 100m, new DateOnly(2026, 12, 5),
            dataPagamento: new DateOnly(2026, 12, 6)));
        db.Despesas.Add(new Despesa("Água paga", agua.Id, 60m, new DateOnly(2026, 12, 5),
            dataPagamento: new DateOnly(2026, 12, 6)));
        db.Despesas.Add(new Despesa("Luz em aberto", luz.Id, 999m, new DateOnly(2026, 12, 20)));
        await db.SaveChangesAsync();

        var resultado = await new ObterRelatorioDespesasQueryHandler(db, tenant).Handle(
            new ObterRelatorioDespesasQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31),
                TipoDespesaId: luz.Id, Status: StatusDespesa.Paga), default);

        Assert.Equal(100m, resultado.TotalGeral);
        Assert.Equal(1, resultado.Quantidade);
    }

    [Fact]
    public async Task Relatorio_calcula_lucro_liquido_com_despesas_do_periodo()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var tipo = new TipoDespesa("Luz", VinculoDespesa.Nenhum);
        db.TiposDespesa.Add(tipo);
        await db.SaveChangesAsync();

        db.Despesas.Add(new Despesa("Luz", tipo.Id, 100m, new DateOnly(2026, 12, 5),
            dataPagamento: new DateOnly(2026, 12, 6)));
        await db.SaveChangesAsync();

        var resultado = await new ObterRelatorioDespesasQueryHandler(db, tenant).Handle(
            new ObterRelatorioDespesasQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            default);

        Assert.Equal(100m, resultado.TotalGeral);
        Assert.Equal(resultado.LucroVendasReconhecido - 100m, resultado.LucroLiquido);
    }

    [Fact]
    public async Task Lucro_liquido_nao_desconta_despesa_em_aberto()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var tipo = new TipoDespesa("Luz", VinculoDespesa.Nenhum);
        db.TiposDespesa.Add(tipo);
        await db.SaveChangesAsync();

        db.Despesas.Add(new Despesa("Luz paga", tipo.Id, 100m, new DateOnly(2026, 12, 5),
            dataPagamento: new DateOnly(2026, 12, 6)));
        db.Despesas.Add(new Despesa("Luz em aberto", tipo.Id, 500m, new DateOnly(2026, 12, 20)));
        await db.SaveChangesAsync();

        var resultado = await new ObterRelatorioDespesasQueryHandler(db, tenant).Handle(
            new ObterRelatorioDespesasQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            default);

        // Total do período inclui as duas (uma paga, uma em aberto por vencimento)...
        Assert.Equal(600m, resultado.TotalGeral);
        // ...mas só a paga reduz o lucro: conta em aberto ainda não saiu do caixa.
        Assert.Equal(resultado.LucroVendasReconhecido - 100m, resultado.LucroLiquido);
    }

    [Fact]
    public async Task Lucro_liquido_ignora_despesa_paga_fora_do_periodo()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var tipo = new TipoDespesa("Luz", VinculoDespesa.Nenhum);
        db.TiposDespesa.Add(tipo);
        await db.SaveChangesAsync();

        // Venceu no período, mas foi paga no mês seguinte: pela regra de período (paga entra pela
        // data de pagamento) ela pertence a janeiro, não a dezembro — nem na lista, nem no líquido.
        db.Despesas.Add(new Despesa("Luz", tipo.Id, 100m, new DateOnly(2026, 12, 20),
            dataPagamento: new DateOnly(2027, 1, 5)));
        await db.SaveChangesAsync();

        var resultado = await new ObterRelatorioDespesasQueryHandler(db, tenant).Handle(
            new ObterRelatorioDespesasQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            default);

        Assert.Equal(0m, resultado.TotalGeral);
        Assert.Equal(resultado.LucroVendasReconhecido, resultado.LucroLiquido);
    }
}