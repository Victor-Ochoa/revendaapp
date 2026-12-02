using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Estoque.Movimentar;

namespace RevendaApp.UnitTests.Features.Estoque;

/// <summary>
/// Atalho "lançar despesa" na entrada de estoque: a despesa nasce no mesmo save da movimentação,
/// pode ser paga no ato ou em aberto (exigindo vencimento) e só é aceita em entrada.
/// </summary>
public class MovimentacaoComDespesaTests
{
    private static async Task<Produto> PrepararProdutoAsync(AppDbContext db)
    {
        var produto = new Produto("Botijão", TipoProduto.Gas, 100m, 60m, 80m);
        db.Produtos.Add(produto);
        db.TiposDespesa.Add(new TipoDespesa("Compra de estoque", VinculoDespesa.Produto, padrao: true));
        await db.SaveChangesAsync();
        return produto;
    }

    [Fact]
    public async Task Entrada_com_despesa_cria_despesa_paga_no_mesmo_save()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
            .Handle(new RegistrarMovimentacaoEstoqueCommand(
                produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra", ValorDespesa: 600m), default);

        var despesa = Assert.Single(db.Despesas);
        Assert.Equal(produto.Id, despesa.ProdutoId);
        Assert.Equal(600m, despesa.Valor);
        Assert.True(despesa.EstaPaga);
        Assert.Equal(10, (await db.Produtos.FindAsync(produto.Id))!.QuantidadeEstoque);
    }

    [Fact]
    public async Task Entrada_com_despesa_em_aberto_exige_vencimento()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
                .Handle(new RegistrarMovimentacaoEstoqueCommand(
                    produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra",
                    ValorDespesa: 600m, DespesaPagaNoAto: false), default));

        Assert.Empty(db.Despesas);
    }

    [Fact]
    public async Task Entrada_com_despesa_em_aberto_e_vencimento_fica_em_aberto()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
            .Handle(new RegistrarMovimentacaoEstoqueCommand(
                produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra",
                ValorDespesa: 600m, DataVencimentoDespesa: new DateOnly(2026, 12, 20),
                DespesaPagaNoAto: false), default);

        var despesa = Assert.Single(db.Despesas);
        Assert.False(despesa.EstaPaga);
        Assert.Equal(new DateOnly(2026, 12, 20), despesa.DataVencimento);
    }

    [Fact]
    public async Task Saida_com_valor_de_despesa_e_recusada()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
                .Handle(new RegistrarMovimentacaoEstoqueCommand(
                    produto.Id, TipoMovimentacaoEstoque.Saida, 1, "Perda", ValorDespesa: 10m), default));
    }

    [Fact]
    public async Task Entrada_sem_despesa_nao_cria_despesa()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
            .Handle(new RegistrarMovimentacaoEstoqueCommand(
                produto.Id, TipoMovimentacaoEstoque.Entrada, 5, "Compra"), default);

        Assert.Empty(db.Despesas);
    }
}