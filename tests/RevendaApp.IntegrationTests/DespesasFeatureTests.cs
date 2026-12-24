using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.IntegrationTests.TestHelpers;
using RevendaApp.Web.Features.Despesas.Excluir;
using RevendaApp.Web.Features.Despesas.Funcionarios;
using RevendaApp.Web.Features.Despesas.Lancar;
using RevendaApp.Web.Features.Despesas.Listar;
using RevendaApp.Web.Features.Despesas.Pagar;
using RevendaApp.Web.Features.Despesas.TiposDespesa;
using RevendaApp.Web.Features.Despesas.Veiculos;
using RevendaApp.Web.Features.Home;

namespace RevendaApp.IntegrationTests.Tests;

/// <summary>
/// Fluxo de despesas contra o Postgres real: vínculos válidos, pagamento/reabertura, efeito no
/// lucro líquido do dashboard e comportamento da despesa lançada pelo atalho da movimentação de
/// estoque.
/// </summary>
/// <remarks>
/// O isolamento entre empresas tem classe própria (<c>TenancyIsolationTests</c>) — aqui tudo roda
/// na empresa padrão e o foco é o fluxo.
/// </remarks>
public class DespesasFeatureTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await fixture.ResetDatabaseAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Despesa_paga_reduz_o_lucro_liquido_do_dashboard_do_dia()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(RevendaApp.Web.Common.BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));
        Guid despesaId;

        await using (var db = fixture.CreateDbContext())
        {
            var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Conta de luz", VinculoDespesa.Nenhum), CancellationToken.None);

            // Paga HOJE: entra no líquido do período "Hoje".
            despesaId = await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand(
                    "Luz do mês", tipoId, 130m, hoje, DataPagamento: hoje), CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            var dashboard = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaLiberadaFake())
                .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), CancellationToken.None);

            Assert.Equal(130m, dashboard.DespesasPagasNoPeriodo);
            // Sem vendas no cenário, o líquido é o negativo da despesa paga.
            Assert.Equal(-130m, dashboard.LucroLiquido);
        }

        // Reabrir devolve a despesa para "em aberto" e o líquido volta a zero.
        await using (var db = fixture.CreateDbContext())
        {
            Assert.True(await new ReabrirDespesaCommandHandler(db, tenant)
                .Handle(new ReabrirDespesaCommand(despesaId), CancellationToken.None));
        }

        await using (var db = fixture.CreateDbContext())
        {
            var dashboard = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaLiberadaFake())
                .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), CancellationToken.None);

            Assert.Equal(0m, dashboard.DespesasPagasNoPeriodo);
            Assert.Equal(0m, dashboard.LucroLiquido);
            // A despesa reaberta continua em aberto (vencimento hoje, não atrasada).
            Assert.Equal(130m, dashboard.DespesasEmAbertoTotal);
        }
    }

    [Fact]
    public async Task Despesa_paga_no_mes_passado_nao_entra_no_liquido_do_mes()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(RevendaApp.Web.Common.BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));
        var mesPassado = hoje.AddMonths(-1);

        await using (var db = fixture.CreateDbContext())
        {
            var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Internet", VinculoDespesa.Nenhum), CancellationToken.None);

            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand(
                    "Internet do mês passado", tipoId, 99m, mesPassado, DataPagamento: mesPassado),
                    CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            var dashboard = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System, new AssinaturaLiberadaFake())
                .Handle(new ObterDashboardQuery(PeriodoDashboard.EsteMes), CancellationToken.None);

            Assert.Equal(0m, dashboard.DespesasPagasNoPeriodo);
            Assert.Equal(0m, dashboard.LucroLiquido);
        }
    }

    [Fact]
    public async Task Pagar_despesa_ja_paga_e_recusado_e_exclusao_e_logica()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(RevendaApp.Web.Common.BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));
        Guid despesaId;

        await using (var db = fixture.CreateDbContext())
        {
            var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Água", VinculoDespesa.Nenhum), CancellationToken.None);

            despesaId = await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand(
                    "Água", tipoId, 80m, hoje, DataPagamento: hoje), CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await new PagarDespesaCommandHandler(db, tenant)
                    .Handle(new PagarDespesaCommand(despesaId, hoje), CancellationToken.None));
        }

        await using (var db = fixture.CreateDbContext())
        {
            Assert.True(await new ExcluirDespesaCommandHandler(db, tenant)
                .Handle(new ExcluirDespesaCommand(despesaId), CancellationToken.None));
        }

        // A exclusão é lógica: a linha continua no banco com ExcluidaEm, mas sai da listagem.
        await using (var db = fixture.CreateDbContext())
        {
            var linhas = await new ListarDespesasQueryHandler(db, tenant)
                .Handle(new ListarDespesasQuery(new FiltroDespesas()), CancellationToken.None);

            Assert.DoesNotContain(linhas, d => d.Id == despesaId);

            var persistida = await db.Despesas.IgnoreQueryFilters().SingleAsync(d => d.Id == despesaId);
            Assert.NotNull(persistida.ExcluidaEm);
        }
    }

    [Fact]
    public async Task Despesa_com_vinculo_valido_aparece_na_listagem_com_o_nome_do_vinculo()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(RevendaApp.Web.Common.BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));
        Guid veiculoId;

        await using (var db = fixture.CreateDbContext())
        {
            veiculoId = await new CriarVeiculoCommandHandler(db, tenant)
                .Handle(new CriarVeiculoCommand("ABC1D23", "Fiorino", 3, "Fiat", 2021), CancellationToken.None);

            var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Combustível", VinculoDespesa.Veiculo), CancellationToken.None);

            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand(
                    "Gasolina", tipoId, 200m, hoje, VeiculoId: veiculoId), CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            var linhas = await new ListarDespesasQueryHandler(db, tenant)
                .Handle(new ListarDespesasQuery(new FiltroDespesas()), CancellationToken.None);

            var despesa = Assert.Single(linhas);
            Assert.Equal(VinculoDespesa.Veiculo, despesa.Vinculo);
            Assert.Equal("ABC1D23 — Fiorino", despesa.VinculoDescricao);
            Assert.Equal(veiculoId, despesa.VeiculoId);
            Assert.Equal(StatusDespesa.EmAberto, despesa.Status);
        }
    }

    [Fact]
    public async Task Fluxo_de_despesa_grava_auditoria_com_empresa_explicita_no_postgres()
    {
        var tenant = TenantIntegracao.Contexto();
        var hoje = DateOnly.FromDateTime(RevendaApp.Web.Common.BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));
        Guid despesaId;

        await using (var db = fixture.CreateDbContext())
        {
            var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("Conta de luz", VinculoDespesa.Nenhum), CancellationToken.None);

            despesaId = await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Luz do mês", tipoId, 130m, hoje), CancellationToken.None);
        }

        await using (var db = fixture.CreateDbContext())
        {
            await new PagarDespesaCommandHandler(db, tenant)
                .Handle(new PagarDespesaCommand(despesaId, hoje), CancellationToken.None);
        }

        // A tabela é global: quem lê para a empresa PRECISA filtrar por EmpresaId explicitamente.
        // O registro gravado pelo handler tem de ter a empresa carimbada, senão some da leitura
        // filtrada (e só apareceria na visão da central, como se fosse ação da central).
        await using (var db = fixture.CreateDbContext())
        {
            var registros = await db.RegistrosAuditoria
                .Where(r => r.EmpresaId == TenantIntegracao.EmpresaId)
                .OrderBy(r => r.DataHora)
                .ToListAsync();

            Assert.Equal(
                [
                    RegistroAuditoria.Acoes.TipoDespesaCriado,
                    RegistroAuditoria.Acoes.DespesaRegistrada,
                    RegistroAuditoria.Acoes.DespesaPaga,
                ],
                registros.Select(r => r.Acao).ToList());

            Assert.All(registros, r => Assert.Equal(RegistroAuditoria.Origens.App, r.Origem));
            Assert.Contains("Luz do mês", registros[1].Detalhes);
            Assert.Contains("130", registros[1].Detalhes);
        }
    }
}