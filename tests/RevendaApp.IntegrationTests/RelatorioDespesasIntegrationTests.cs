using RevendaApp.Domain.Enums;
using RevendaApp.IntegrationTests.TestHelpers;
using RevendaApp.Web.Common;
using RevendaApp.Web.Features.Despesas.Funcionarios;
using RevendaApp.Web.Features.Despesas.Lancar;
using RevendaApp.Web.Features.Despesas.TiposDespesa;
using RevendaApp.Web.Features.Despesas.Veiculos;
using RevendaApp.Web.Features.Estoque.Cadastrar;
using RevendaApp.Web.Features.Estoque.Movimentar;
using RevendaApp.Web.Features.Relatorios.Despesas;

namespace RevendaApp.IntegrationTests.Tests;

/// <summary>
/// Relatório de despesas contra o Postgres real: os filtros que o produto pediu explicitamente
/// ("vales de dezembro para a funcionária X", "custo do veículo Y", "gasolina no veículo Z",
/// "quanto do produto A foi comprado no mês") e a regra de período
/// (paga por <c>DataPagamento</c>, aberta por <c>DataVencimento</c>).
/// </summary>
public class RelatorioDespesasIntegrationTests(DatabaseFixture fixture)
    : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await fixture.ResetDatabaseAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Filtra_vales_da_funcionaria_no_mes_e_ignora_o_resto()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));
        var inicioMes = new DateOnly(hoje.Year, hoje.Month, 1);
        var fimMes = inicioMes.AddMonths(1).AddDays(-1);

        Guid funcionariaId;
        Guid tipoValeId;

        await using (var db = fixture.CreateDbContext())
        {
            funcionariaId = await new CriarFuncionarioCommandHandler(db, tenant)
                .Handle(new CriarFuncionarioCommand("Fernanda", "Atendente"), CancellationToken.None);

            tipoValeId = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Vale para funcionário", VinculoDespesa.Funcionario),
                    CancellationToken.None);

            var tipoLuz = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Conta de luz", VinculoDespesa.Nenhum), CancellationToken.None);

            // Dois vales para a funcionária, no mês corrente.
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Vale 1", tipoValeId, 100m, inicioMes,
                    DataPagamento: inicioMes, FuncionarioId: funcionariaId), CancellationToken.None);
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Vale 2", tipoValeId, 50m, hoje,
                    DataPagamento: hoje, FuncionarioId: funcionariaId), CancellationToken.None);

            // Ruído: despesa da loja no mesmo mês (não pode entrar no filtro por funcionária).
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Luz", tipoLuz, 300m, hoje,
                    DataPagamento: hoje), CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            var relatorio = await new ObterRelatorioDespesasQueryHandler(db, tenant)
                .Handle(new ObterRelatorioDespesasQuery(
                    inicioMes, fimMes, FuncionarioId: funcionariaId, Status: StatusDespesa.Paga),
                    CancellationToken.None);

            Assert.Equal(150m, relatorio.TotalGeral);
            Assert.Equal(2, relatorio.Quantidade);
            Assert.All(relatorio.Detalhes, d => Assert.Equal(StatusDespesa.Paga, d.Status));
            Assert.Contains(relatorio.PorVinculo, v => v.Descricao == "Fernanda" && v.Total == 150m);
        }
    }

    [Fact]
    public async Task Filtra_por_veiculo_e_traz_so_combustivel_daquele_veiculo()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));
        var de = hoje.AddDays(-7);
        var ate = hoje;

        Guid fiorinoId;
        Guid saveiroId;

        await using (var db = fixture.CreateDbContext())
        {
            fiorinoId = await new CriarVeiculoCommandHandler(db, tenant)
                .Handle(new CriarVeiculoCommand("ABC1D23", "Fiorino", 3), CancellationToken.None);
            saveiroId = await new CriarVeiculoCommandHandler(db, tenant)
                .Handle(new CriarVeiculoCommand("XYZ9K88", "Saveiro", 5), CancellationToken.None);

            var tipoCombustivel = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Combustível", VinculoDespesa.Veiculo), CancellationToken.None);

            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Gasolina Fiorino", tipoCombustivel, 180m, hoje,
                    DataPagamento: hoje, VeiculoId: fiorinoId), CancellationToken.None);

            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Gasolina Saveiro", tipoCombustivel, 240m, hoje,
                    DataPagamento: hoje, VeiculoId: saveiroId), CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            var relatorio = await new ObterRelatorioDespesasQueryHandler(db, tenant)
                .Handle(new ObterRelatorioDespesasQuery(de, ate, VeiculoId: fiorinoId), CancellationToken.None);

            Assert.Equal(180m, relatorio.TotalGeral);
            var linha = Assert.Single(relatorio.Detalhes);
            Assert.Equal("Gasolina Fiorino", linha.Descricao);
        }
    }

    [Fact]
    public async Task Compra_de_estoque_com_despesa_em_aberto_entra_no_relatorio_como_nao_paga()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));
        var vencimento = hoje.AddDays(10);

        Guid produtoId;

        await using (var db = fixture.CreateDbContext())
        {
            produtoId = await new CadastrarProdutoCommandHandler(db, tenant)
                .Handle(new CadastrarProdutoCommand("Botijão 13kg", TipoProduto.Gas, 120m, 80m, 100m, 5),
                    CancellationToken.None);

            // O atalho da movimentação de estoque exige um tipo com vínculo Produto.
            await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Compra de estoque", VinculoDespesa.Produto),
                    CancellationToken.None);

            await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
                .Handle(new RegistrarMovimentacaoEstoqueCommand(
                    produtoId, TipoMovimentacaoEstoque.Entrada, 10, "Compra a prazo",
                    ValorDespesa: 800m, DataVencimentoDespesa: vencimento, DespesaPagaNoAto: false),
                    CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            var relatorio = await new ObterRelatorioDespesasQueryHandler(db, tenant)
                .Handle(new ObterRelatorioDespesasQuery(hoje, vencimento, ProdutoId: produtoId),
                    CancellationToken.None);

            Assert.Equal(800m, relatorio.TotalGeral);
            var linha = Assert.Single(relatorio.Detalhes);
            Assert.Equal(StatusDespesa.EmAberto, linha.Status);
            Assert.Equal("Botijão 13kg", linha.Vinculo);
            // Não paga: o líquido do relatório não a desconta.
            Assert.Equal(relatorio.LucroVendasReconhecido, relatorio.LucroLiquido);
        }
    }

    [Fact]
    public async Task Periodo_paga_usa_data_de_pagamento_e_aberta_usa_vencimento()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));

        await using (var db = fixture.CreateDbContext())
        {
            var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Conta de água", VinculoDespesa.Nenhum), CancellationToken.None);

            // Venceu há 30 dias, mas foi paga hoje: no período de HOJE entra (pelo pagamento).
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Água atrasada quitada hoje", tipoId, 70m,
                    hoje.AddDays(-30), DataPagamento: hoje), CancellationToken.None);

            // Vence hoje, sem pagamento: entra no período de hoje (pelo vencimento).
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Água em aberto", tipoId, 40m, hoje),
                    CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            var handler = new ObterRelatorioDespesasQueryHandler(db, tenant);

            var todas = await handler.Handle(
                new ObterRelatorioDespesasQuery(hoje, hoje), CancellationToken.None);
            Assert.Equal(110m, todas.TotalGeral);

            var soPagas = await handler.Handle(
                new ObterRelatorioDespesasQuery(hoje, hoje, Status: StatusDespesa.Paga), CancellationToken.None);
            Assert.Equal(70m, soPagas.TotalGeral);

            var soAbertas = await handler.Handle(
                new ObterRelatorioDespesasQuery(hoje, hoje, Status: StatusDespesa.EmAberto), CancellationToken.None);
            Assert.Equal(40m, soAbertas.TotalGeral);
        }
    }
}