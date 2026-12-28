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

    /// <summary>
    /// O filtro por tipo/veículo/funcionário serve para inspecionar uma fatia das despesas — mas o
    /// lucro líquido é do negócio inteiro. Se ele fosse calculado só sobre a fatia filtrada, filtrar
    /// por "Combustível" mostraria um lucro líquido que ignora aluguel, salários e IPVA: um número
    /// falso, lido como verdade.
    /// </summary>
    [Fact]
    public async Task Lucro_liquido_nao_e_afetado_pelo_filtro_de_tipo()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var combustivel = new TipoDespesa("Combustível", VinculoDespesa.Nenhum);
        var aluguel = new TipoDespesa("Aluguel", VinculoDespesa.Nenhum);
        db.TiposDespesa.AddRange(combustivel, aluguel);
        await db.SaveChangesAsync();

        db.Despesas.Add(new Despesa("Gasolina", combustivel.Id, 200m, new DateOnly(2026, 12, 5),
            dataPagamento: new DateOnly(2026, 12, 6)));
        db.Despesas.Add(new Despesa("Aluguel", aluguel.Id, 1000m, new DateOnly(2026, 12, 5),
            dataPagamento: new DateOnly(2026, 12, 6)));
        await db.SaveChangesAsync();

        var handler = new ObterRelatorioDespesasQueryHandler(db, tenant);
        var periodo = new ObterRelatorioDespesasQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        var todas = await handler.Handle(periodo, default);
        var soCombustivel = await handler.Handle(periodo with { TipoDespesaId = combustivel.Id }, default);

        // O total listado muda com o filtro...
        Assert.Equal(1200m, todas.TotalGeral);
        Assert.Equal(200m, soCombustivel.TotalGeral);
        // ...mas o líquido é o mesmo: todas as despesas pagas do período continuam contando.
        Assert.Equal(todas.LucroLiquido, soCombustivel.LucroLiquido);
        Assert.Equal(todas.LucroVendasReconhecido - 1200m, soCombustivel.LucroLiquido);
    }

    /// <summary>
    /// A despesa de compra de estoque (vínculo Produto) é o custo da mercadoria e já está embutida
    /// no lucro de cada venda, via <c>ItemVenda.PrecoCustoUnitario</c>. Descontá-la de novo do lucro
    /// líquido conta o custo duas vezes e transforma o lucro em prejuízo. A despesa continua
    /// aparecendo no total do relatório — só não é subtraída do líquido.
    /// </summary>
    [Fact]
    public async Task Lucro_liquido_nao_desconta_compra_de_estoque_porque_o_custo_ja_esta_no_lucro_da_venda()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var compra = new TipoDespesa("Compra de estoque", VinculoDespesa.Produto);
        db.TiposDespesa.Add(compra);

        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);
        var cliente = new Cliente("Maria", "11999999999", "Rua A, 10");
        db.Produtos.Add(produto);
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        // Venda de 2 botijões: faturamento 200 e lucro 80 — o custo (60/un) já está no lucro.
        var venda = new Venda(cliente.Id, FormaPagamento.Dinheiro,
            new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc));
        venda.AdicionarItem(produto.Id, 2, 100m, 60m);
        db.Vendas.Add(venda);

        // A compra que repõe o estoque é lançada como despesa paga vinculada ao produto.
        db.Despesas.Add(new Despesa("Compra de 10 Botijão", compra.Id, 600m,
            new DateOnly(2026, 12, 5), dataPagamento: new DateOnly(2026, 12, 5), produtoId: produto.Id));
        await db.SaveChangesAsync();

        var resultado = await new ObterRelatorioDespesasQueryHandler(db, tenant).Handle(
            new ObterRelatorioDespesasQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            default);

        // A compra aparece no relatório (total de despesas do período)...
        Assert.Equal(600m, resultado.TotalGeral);
        Assert.Equal(80m, resultado.LucroVendasReconhecido);
        // ...mas NÃO é subtraída do lucro líquido: o custo já foi descontado no lucro da venda.
        Assert.Equal(resultado.LucroVendasReconhecido, resultado.LucroLiquido);
    }
}