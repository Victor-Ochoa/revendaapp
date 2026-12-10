using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure.Identity;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Despesas.Funcionarios;

namespace RevendaApp.UnitTests.Features.Despesas;

/// <summary>
/// Handlers do cadastro de funcionários: o vínculo com um usuário do sistema só é aceito se o
/// usuário pertence à mesma empresa (a tabela do Identity não é filtrada pelo tenant) e a foto
/// respeita o limite de tamanho.
/// </summary>
public class FuncionariosHandlerTests
{
    [Fact]
    public async Task Nao_vincula_usuario_de_outra_empresa()
    {
        const string banco = "funcionarios-isolamento";
        var outraEmpresa = Guid.NewGuid();
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId, banco);
        using var dbOutra = InMemoryDbContextFactory.Create(outraEmpresa, banco);

        var usuarioOutraEmpresa = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "x@y.com",
            Email = "x@y.com",
            EmpresaId = outraEmpresa,
        };
        dbOutra.Users.Add(usuarioOutraEmpresa);
        await dbOutra.SaveChangesAsync();

        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new CriarFuncionarioCommandHandler(db, tenant)
                .Handle(new CriarFuncionarioCommand("Maria", "Motorista", UsuarioId: usuarioOutraEmpresa.Id), default));
    }

    [Fact]
    public async Task Vincula_usuario_da_mesma_empresa()
    {
        const string banco = "funcionarios-mesma-empresa";
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId, banco);

        var usuario = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "ana@empresa.com",
            Email = "ana@empresa.com",
            EmpresaId = TenantTeste.EmpresaId,
        };
        db.Users.Add(usuario);
        await db.SaveChangesAsync();

        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var id = await new CriarFuncionarioCommandHandler(db, tenant)
            .Handle(new CriarFuncionarioCommand("Ana", "Atendente", UsuarioId: usuario.Id), default);

        var funcionario = await db.Funcionarios.FindAsync(id);
        Assert.Equal(usuario.Id, funcionario!.UsuarioId);
    }

    [Fact]
    public async Task Foto_acima_de_500kb_e_recusada_pelo_validador()
    {
        var validator = new CriarFuncionarioCommandValidator();
        var foto = "data:image/png;base64," + new string('A', 700_000);

        var resultado = await validator.ValidateAsync(
            new CriarFuncionarioCommand("Maria", "Motorista", Foto: foto));

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, e => e.PropertyName == nameof(CriarFuncionarioCommand.Foto));
    }

    [Fact]
    public async Task Validador_de_turno_aceita_ambos_ou_nenhum()
    {
        var criar = new CriarFuncionarioCommandValidator();
        var editar = new EditarFuncionarioCommandValidator();

        // Nenhum turno é o caso default do cadastro novo e do funcionário legado: precisa passar.
        Assert.True((await criar.ValidateAsync(new CriarFuncionarioCommand("Ana", "Atendente"))).IsValid);
        Assert.True((await editar.ValidateAsync(
            new EditarFuncionarioCommand(Guid.NewGuid(), "Ana", "Atendente"))).IsValid);

        // Ambos os horários também passam.
        Assert.True((await criar.ValidateAsync(new CriarFuncionarioCommand("Ana", "Atendente",
            HoraInicioTurno: new TimeOnly(8, 0), HoraFimTurno: new TimeOnly(18, 0)))).IsValid);
        Assert.True((await editar.ValidateAsync(new EditarFuncionarioCommand(Guid.NewGuid(), "Ana", "Atendente",
            HoraInicioTurno: new TimeOnly(8, 0), HoraFimTurno: new TimeOnly(18, 0)))).IsValid);
    }

    [Fact]
    public async Task Validador_de_turno_recusa_um_horario_so_ou_iguais()
    {
        var criar = new CriarFuncionarioCommandValidator();
        var editar = new EditarFuncionarioCommandValidator();

        // Só um lado.
        Assert.False((await criar.ValidateAsync(new CriarFuncionarioCommand("Ana", "Atendente",
            HoraInicioTurno: new TimeOnly(8, 0)))).IsValid);
        Assert.False((await editar.ValidateAsync(new EditarFuncionarioCommand(Guid.NewGuid(), "Ana", "Atendente",
            HoraFimTurno: new TimeOnly(18, 0)))).IsValid);

        // Início == fim.
        Assert.False((await criar.ValidateAsync(new CriarFuncionarioCommand("Ana", "Atendente",
            HoraInicioTurno: new TimeOnly(8, 0), HoraFimTurno: new TimeOnly(8, 0)))).IsValid);
    }

    [Fact]
    public async Task Edicao_que_muda_so_descricao_e_foto_do_funcionario_grava_auditoria()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var foto = "data:image/png;base64," + new string('A', 32);

        var id = await new CriarFuncionarioCommandHandler(db, tenant)
            .Handle(new CriarFuncionarioCommand("Fernanda", "Atendente", "turno da manhã"), default);

        // Nome e cargo iguais: só descrição e foto mudam.
        await new EditarFuncionarioCommandHandler(db, tenant)
            .Handle(new EditarFuncionarioCommand(id, "Fernanda", "Atendente", "turno da tarde", foto), default);

        var registro = Assert.Single(
            await db.RegistrosAuditoria.Where(r => r.Acao == RegistroAuditoria.Acoes.FuncionarioEditado).ToListAsync());

        Assert.Contains("turno da manhã", registro.Detalhes);
        Assert.Contains("turno da tarde", registro.Detalhes);
        Assert.Contains("sem foto", registro.Detalhes);
        Assert.Contains("com foto", registro.Detalhes);
        // O base64 da foto nunca pode entrar no detalhe (coluna de 2000 chars).
        Assert.DoesNotContain(new string('A', 32), registro.Detalhes);
    }

    [Fact]
    public async Task Cadastro_e_desativacao_de_funcionario_gravam_auditoria_da_empresa()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

        var id = await new CriarFuncionarioCommandHandler(db, tenant)
            .Handle(new CriarFuncionarioCommand("Fernanda", "Atendente"), default);
        await new AlternarFuncionarioCommandHandler(db, tenant).Handle(new AlternarFuncionarioCommand(id), default);

        var registros = await db.RegistrosAuditoria.ToListAsync();

        Assert.Contains(registros, r => r.Acao == RegistroAuditoria.Acoes.FuncionarioCriado && r.Detalhes.Contains("Fernanda"));
        Assert.Contains(registros, r => r.Acao == RegistroAuditoria.Acoes.FuncionarioInativado);
        Assert.All(registros, r => Assert.Equal(TenantTeste.EmpresaId, r.EmpresaId));
    }

    [Fact]
    public async Task Cadastro_de_funcionario_grava_o_turno()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var handler = new CriarFuncionarioCommandHandler(db, TenantTeste.Contexto());

        var id = await handler.Handle(
            new CriarFuncionarioCommand("Ana", "Atendente",
                HoraInicioTurno: new TimeOnly(8, 0), HoraFimTurno: new TimeOnly(18, 0)),
            CancellationToken.None);

        var funcionario = await db.Funcionarios.SingleAsync(f => f.Id == id);
        Assert.Equal(new TimeOnly(8, 0), funcionario.HoraInicioTurno);
        Assert.Equal(new TimeOnly(18, 0), funcionario.HoraFimTurno);
    }

    [Fact]
    public async Task Edicao_que_muda_so_o_turno_grava_auditoria()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = TenantTeste.Contexto();
        var id = await new CriarFuncionarioCommandHandler(db, tenant)
            .Handle(new CriarFuncionarioCommand("Ana", "Atendente"), default);

        await new EditarFuncionarioCommandHandler(db, tenant).Handle(
            new EditarFuncionarioCommand(id, "Ana", "Atendente",
                HoraInicioTurno: new TimeOnly(8, 0), HoraFimTurno: new TimeOnly(18, 0)),
            default);

        var registro = Assert.Single(await db.RegistrosAuditoria
            .Where(r => r.Acao == RegistroAuditoria.Acoes.FuncionarioEditado).ToListAsync());
        Assert.Contains("turno", registro.Detalhes);
    }
}