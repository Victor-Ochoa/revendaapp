using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Despesas.Excluir;
using RevendaApp.Web.Features.Despesas.Lancar;
using RevendaApp.Web.Features.Despesas.Listar;
using RevendaApp.Web.Features.Despesas.Pagar;
using RevendaApp.Web.Features.Despesas.TiposDespesa;

namespace RevendaApp.UnitTests.Features.Despesas;

/// <summary>
/// Handlers de lançamento/gestão de despesas: vínculo com cadastro de outra empresa recusado,
/// vínculo incompatível com o tipo recusado, pagamento/reabertura e exclusão lógica.
/// </summary>
public class DespesasHandlerTests
{
    private static async Task<(Guid TipoId, AppDbContext Db, FakeTenantContext Tenant)> PrepararAsync(
        string banco, VinculoDespesa vinculo = VinculoDespesa.Nenhum)
    {
        var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId, banco);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
            .Handle(new CriarTipoDespesaCommand("Combustível", vinculo), default);
        return (tipoId, db, tenant);
    }

    [Fact]
    public async Task Resumo_conta_em_aberto_e_atrasadas_fora_do_periodo_do_filtro()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-resumo-periodo");
        var hoje = DespesaFiltroHelper.Hoje();
        var mesPassado = new DateOnly(hoje.Year, hoje.Month, 1).AddDays(-40);

        // Atrasada vencida há mais de um mês: não pode sumir do "Atrasadas" só porque o filtro da
        // tela está no mês corrente (a Home mostra esse valor como total, e as duas telas precisam
        // concordar).
        db.Despesas.Add(new Despesa("Atrasada antiga", tipoId, 300m, mesPassado));
        // Paga no período do filtro: conta no "Pagas".
        db.Despesas.Add(new Despesa("Paga do mês", tipoId, 100m, hoje, dataPagamento: hoje));
        await db.SaveChangesAsync();

        var filtroDoMes = new FiltroDespesas(
            De: new DateOnly(hoje.Year, hoje.Month, 1),
            Ate: new DateOnly(hoje.Year, hoje.Month, 1).AddMonths(1).AddDays(-1));

        var resumo = await new ObterResumoDespesasQueryHandler(db, tenant)
            .Handle(new ObterResumoDespesasQuery(filtroDoMes), default);

        Assert.Equal(300m, resumo.Atrasadas);
        Assert.Equal(0m, resumo.EmAberto);
        Assert.Equal(100m, resumo.Pagas);
    }

    [Fact]
    public async Task Nao_grava_despesa_vinculada_a_veiculo_de_outra_empresa()
    {
        const string banco = "despesa-vinculo-cruzado";
        var outraEmpresa = Guid.NewGuid();
        using var dbOutra = InMemoryDbContextFactory.Create(outraEmpresa, banco);
        var veiculoOutra = new Veiculo("XYZ9999", "Saveiro", 5);
        dbOutra.Veiculos.Add(veiculoOutra);
        await dbOutra.SaveChangesAsync();

        var (tipoId, db, tenant) = await PrepararAsync(banco);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Gasolina", tipoId, 150m,
                    new DateOnly(2026, 12, 10), VeiculoId: veiculoOutra.Id), default));

        Assert.Empty(db.Despesas);
    }

    [Fact]
    public async Task Vinculo_incompativel_com_o_tipo_e_recusado()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-vinculo-incompativel");
        var funcionario = new Funcionario("Maria", "Motorista");
        db.Funcionarios.Add(funcionario);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Gasolina", tipoId, 150m,
                    new DateOnly(2026, 12, 10), FuncionarioId: funcionario.Id), default));
    }

    [Fact]
    public async Task Tipo_sem_vinculo_nao_aceita_veiculo()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-tipo-sem-vinculo", VinculoDespesa.Nenhum);
        var veiculo = new Veiculo("ABC1234", "Fiorino", 3);
        db.Veiculos.Add(veiculo);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Conta", tipoId, 50m,
                    new DateOnly(2026, 12, 10), VeiculoId: veiculo.Id), default));
    }

    [Fact]
    public async Task Pagar_e_reabrir_mudam_a_data_de_pagamento()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-pagar");
        var id = await new RegistrarDespesaCommandHandler(db, tenant)
            .Handle(new RegistrarDespesaCommand("Gasolina", tipoId, 150m, new DateOnly(2026, 12, 10)), default);

        await new PagarDespesaCommandHandler(db, tenant)
            .Handle(new PagarDespesaCommand(id, new DateOnly(2026, 12, 9)), default);

        Assert.NotNull((await db.Despesas.FindAsync(id))!.DataPagamento);

        await new ReabrirDespesaCommandHandler(db, tenant)
            .Handle(new ReabrirDespesaCommand(id), default);

        Assert.Null((await db.Despesas.FindAsync(id))!.DataPagamento);
    }

    [Fact]
    public async Task Excluir_e_logico_e_some_da_listagem()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-excluir");
        var id = await new RegistrarDespesaCommandHandler(db, tenant)
            .Handle(new RegistrarDespesaCommand("Gasolina", tipoId, 150m, new DateOnly(2026, 12, 10)), default);

        await new ExcluirDespesaCommandHandler(db, tenant)
            .Handle(new ExcluirDespesaCommand(id), default);

        var lista = await new ListarDespesasQueryHandler(db, tenant)
            .Handle(new ListarDespesasQuery(new FiltroDespesas()), default);

        Assert.Empty(lista);
        Assert.NotNull((await db.Despesas.FindAsync(id))!.ExcluidaEm);
    }

    [Fact]
    public async Task Resumo_separa_pagas_atrasadas_e_em_aberto()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-resumo");
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        var atrasada = await new RegistrarDespesaCommandHandler(db, tenant)
            .Handle(new RegistrarDespesaCommand("Atrasada", tipoId, 100m, hoje.AddDays(-5)), default);
        await new RegistrarDespesaCommandHandler(db, tenant)
            .Handle(new RegistrarDespesaCommand("Futura", tipoId, 50m, hoje.AddDays(10)), default);
        await new PagarDespesaCommandHandler(db, tenant)
            .Handle(new PagarDespesaCommand(atrasada, hoje), default);

        var resumo = await new ObterResumoDespesasQueryHandler(db, tenant)
            .Handle(new ObterResumoDespesasQuery(new FiltroDespesas()), default);

        Assert.Equal(100m, resumo.Pagas);
        Assert.Equal(50m, resumo.EmAberto);
        Assert.Equal(0m, resumo.Atrasadas);
    }
}