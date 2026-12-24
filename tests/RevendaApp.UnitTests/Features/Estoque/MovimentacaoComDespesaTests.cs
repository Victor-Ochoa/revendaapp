using Microsoft.EntityFrameworkCore;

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

    /// <summary>
    /// A recusa por vencimento ausente não pode deixar o estoque já incrementado no change tracker:
    /// o <c>AppDbContext</c> é scoped ao circuito, o diálogo fica aberto depois do erro e o
    /// operador tenta de novo — o segundo save gravaria a entrada duas vezes, com uma única
    /// movimentação registrada.
    /// </summary>
    [Fact]
    public async Task Recusa_por_vencimento_ausente_nao_incrementa_o_estoque()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
                .Handle(new RegistrarMovimentacaoEstoqueCommand(
                    produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra",
                    ValorDespesa: 600m, DespesaPagaNoAto: false), default));

        // Nada de estoque no tracker e nada no banco.
        Assert.DoesNotContain(db.ChangeTracker.Entries<Produto>(), e => e.State != EntityState.Unchanged);
        db.ChangeTracker.Clear();
        Assert.Equal(0, (await db.Produtos.FindAsync(produto.Id))!.QuantidadeEstoque);

        // E a tentativa corrigida grava exatamente uma entrada de 10.
        await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
            .Handle(new RegistrarMovimentacaoEstoqueCommand(
                produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra",
                ValorDespesa: 600m, DataVencimentoDespesa: new DateOnly(2026, 12, 20),
                DespesaPagaNoAto: false), default);

        Assert.Equal(10, (await db.Produtos.FindAsync(produto.Id))!.QuantidadeEstoque);
        Assert.Single(db.MovimentacoesEstoque);
    }

    /// <summary>Mesma exigência para a recusa por falta de tipo de despesa de compra.</summary>
    [Fact]
    public async Task Recusa_por_falta_de_tipo_de_compra_nao_incrementa_o_estoque()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = new Produto("Botijão", TipoProduto.Gas, 100m, 60m, 80m);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync(); // sem TipoDespesa de vínculo Produto

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
                .Handle(new RegistrarMovimentacaoEstoqueCommand(
                    produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra", ValorDespesa: 600m), default));

        Assert.DoesNotContain(db.ChangeTracker.Entries<Produto>(), e => e.State != EntityState.Unchanged);
        db.ChangeTracker.Clear();
        Assert.Equal(0, (await db.Produtos.FindAsync(produto.Id))!.QuantidadeEstoque);
    }

    /// <summary>E a saída com valor de despesa não pode ter dado baixa no estoque antes de recusar.</summary>
    [Fact]
    public async Task Recusa_de_saida_com_despesa_nao_baixa_o_estoque()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);
        produto.RegistrarEntrada(20);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
                .Handle(new RegistrarMovimentacaoEstoqueCommand(
                    produto.Id, TipoMovimentacaoEstoque.Saida, 5, "Perda", ValorDespesa: 10m), default));

        Assert.DoesNotContain(db.ChangeTracker.Entries<Produto>(), e => e.State != EntityState.Unchanged);
        db.ChangeTracker.Clear();
        Assert.Equal(20, (await db.Produtos.FindAsync(produto.Id))!.QuantidadeEstoque);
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

    [Fact]
    public async Task Despesa_criada_pelo_atalho_de_estoque_grava_auditoria_da_empresa()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
            .Handle(new RegistrarMovimentacaoEstoqueCommand(
                produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra", ValorDespesa: 600m), default);

        // A despesa nasce dentro do handler de estoque: sem este registro ela seria o único
        // caminho de criação de despesa invisível na auditoria da empresa.
        var registro = Assert.Single(db.RegistrosAuditoria);
        Assert.Equal(RegistroAuditoria.Acoes.DespesaRegistrada, registro.Acao);
        Assert.Equal(TenantTeste.EmpresaId, registro.EmpresaId);
        Assert.Equal(RegistroAuditoria.Origens.App, registro.Origem);
        Assert.Contains("Botijão", registro.Detalhes);
        Assert.Contains("600", registro.Detalhes);
    }

    /// <summary>
    /// A despesa da compra é do módulo Despesas (Ouro). O comando não pode declarar
    /// <c>IExigeModuloPlano</c> porque a entrada comum de estoque (sem valor) é do plano Grátis —
    /// então a exigência é condicional e vive no handler. Sem ela, um cliente Grátis lançaria
    /// despesas de graça por este atalho, contornando o bloqueio da tela /despesas.
    /// </summary>
    [Fact]
    public async Task Plano_gratis_nao_consegue_lancar_despesa_pela_entrada_de_estoque()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        var handler = new RegistrarMovimentacaoEstoqueCommandHandler(
            db, tenant, new AssinaturaContextFakePlano(PlanoAssinatura.Gratis));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(
                new RegistrarMovimentacaoEstoqueCommand(
                    produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra", ValorDespesa: 600m),
                default).AsTask());

        // Nada foi gravado: nem a despesa nem o estoque (a checagem roda antes da mutação).
        Assert.Empty(db.Despesas);
        Assert.Equal(0, produto.QuantidadeEstoque);
    }

    /// <summary>
    /// Controle positivo do outro lado: a entrada SEM valor de despesa continua liberada no Grátis
    /// — é o caso que impede marcar o comando inteiro como gated.
    /// </summary>
    [Fact]
    public async Task Plano_gratis_consegue_movimentar_estoque_sem_lancar_despesa()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = await PrepararProdutoAsync(db);

        var handler = new RegistrarMovimentacaoEstoqueCommandHandler(
            db, tenant, new AssinaturaContextFakePlano(PlanoAssinatura.Gratis));

        var ok = await handler.Handle(
            new RegistrarMovimentacaoEstoqueCommand(
                produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra"), default);

        Assert.True(ok);
        Assert.Equal(10, produto.QuantidadeEstoque);
        Assert.Empty(db.Despesas);
    }
}