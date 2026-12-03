using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Despesas.Veiculos;

namespace RevendaApp.UnitTests.Features.Despesas;

/// <summary>
/// Handlers do cadastro de veículos: unicidade de placa dentro da empresa e isolamento entre
/// empresas (a listagem de uma empresa nunca enxerga o veículo de outra).
/// </summary>
public class VeiculosHandlerTests
{
    [Fact]
    public async Task Criar_veiculo_com_placa_duplicada_na_empresa_lanca()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var handler = new CriarVeiculoCommandHandler(db, tenant);

        await handler.Handle(new CriarVeiculoCommand("ABC1234", "Fiorino", 3), default);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await handler.Handle(new CriarVeiculoCommand("abc-1234", "Saveiro", 4), default));
    }

    [Fact]
    public async Task Listar_nao_ve_veiculo_de_outra_empresa()
    {
        const string banco = "veiculos-isolamento";
        var outraEmpresa = Guid.NewGuid();
        using var dbA = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId, banco);
        using var dbB = InMemoryDbContextFactory.Create(outraEmpresa, banco);

        await new CriarVeiculoCommandHandler(dbA, new FakeTenantContext(TenantTeste.EmpresaId))
            .Handle(new CriarVeiculoCommand("ABC1234", "Fiorino", 3), default);

        var listaB = await new ListarVeiculosQueryHandler(dbB, new FakeTenantContext(outraEmpresa))
            .Handle(new ListarVeiculosQuery(), default);

        Assert.Empty(listaB);
    }

    [Fact]
    public async Task Listar_inclui_inativos_so_quando_pedido()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var criar = new CriarVeiculoCommandHandler(db, tenant);
        var id = await criar.Handle(new CriarVeiculoCommand("ABC1234", "Fiorino", 3), default);
        await new AlternarVeiculoCommandHandler(db, tenant).Handle(new AlternarVeiculoCommand(id), default);

        var apenasAtivos = await new ListarVeiculosQueryHandler(db, tenant)
            .Handle(new ListarVeiculosQuery(), default);
        var todos = await new ListarVeiculosQueryHandler(db, tenant)
            .Handle(new ListarVeiculosQuery(IncluirInativos: true), default);

        Assert.Empty(apenasAtivos);
        Assert.Single(todos);
    }

    [Fact]
    public async Task Edicao_que_muda_so_ano_e_observacao_do_veiculo_grava_auditoria()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var id = await new CriarVeiculoCommandHandler(db, tenant)
            .Handle(new CriarVeiculoCommand("ABC1D23", "Fiorino", 3, "Fiat", 2020, "sem obs"), default);

        // Placa, modelo, marca e mês do IPVA iguais: só ano e observação mudam. Se o retrato da
        // auditoria não incluísse esses campos, a edição não deixaria rastro.
        await new EditarVeiculoCommandHandler(db, tenant)
            .Handle(new EditarVeiculoCommand(id, "ABC1D23", "Fiorino", 3, "Fiat", 2024, "revisado"), default);

        var registro = Assert.Single(
            await db.RegistrosAuditoria.Where(r => r.Acao == RegistroAuditoria.Acoes.VeiculoEditado).ToListAsync());

        Assert.Contains("2020", registro.Detalhes);
        Assert.Contains("2024", registro.Detalhes);
        Assert.Contains("revisado", registro.Detalhes);
    }

    [Fact]
    public async Task Edicao_que_nao_muda_nada_nao_grava_auditoria()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var id = await new CriarVeiculoCommandHandler(db, tenant)
            .Handle(new CriarVeiculoCommand("ABC1D23", "Fiorino", 3, "Fiat", 2020), default);

        await new EditarVeiculoCommandHandler(db, tenant)
            .Handle(new EditarVeiculoCommand(id, "ABC1D23", "Fiorino", 3, "Fiat", 2020), default);

        Assert.DoesNotContain(
            await db.RegistrosAuditoria.ToListAsync(),
            r => r.Acao == RegistroAuditoria.Acoes.VeiculoEditado);
    }

    [Fact]
    public async Task Cadastro_e_ativacao_de_veiculo_gravam_auditoria_da_empresa()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var id = await new CriarVeiculoCommandHandler(db, tenant)
            .Handle(new CriarVeiculoCommand("ABC1D23", "Fiorino", 3), default);
        await new AlternarVeiculoCommandHandler(db, tenant).Handle(new AlternarVeiculoCommand(id), default);

        var registros = await db.RegistrosAuditoria.ToListAsync();

        Assert.Contains(registros, r => r.Acao == RegistroAuditoria.Acoes.VeiculoCriado);
        Assert.Contains(registros, r => r.Acao == RegistroAuditoria.Acoes.VeiculoInativado);
        Assert.All(registros, r =>
        {
            Assert.Equal(TenantTeste.EmpresaId, r.EmpresaId);
            Assert.Equal(RegistroAuditoria.Origens.App, r.Origem);
        });
        Assert.Contains(registros, r => r.Acao == RegistroAuditoria.Acoes.VeiculoCriado && r.Detalhes.Contains("ABC1D23"));
    }
}