using System.Security.Claims;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure.Identity;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Despesas.Funcionarios;

namespace RevendaApp.UnitTests.Features.Despesas;

public class ListarFuncionariosParaVendaTests
{
    private static readonly string[] NomesEmOrdemAlfabetica = ["Ana", "Zuleica"];

    [Fact]
    public async Task ParaVenda_coloca_quem_esta_no_turno_primeiro()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var foraDoTurno = new Funcionario("Zuleica", "Atendente");
        foraDoTurno.DefinirTurno(new TimeOnly(20, 0), new TimeOnly(23, 0));
        var noTurno = new Funcionario("Ana", "Atendente");
        noTurno.DefinirTurno(new TimeOnly(0, 0), new TimeOnly(23, 59));
        db.Funcionarios.AddRange(foraDoTurno, noTurno);
        await db.SaveChangesAsync();

        // 2026-12-10 18:00 UTC = 15:00 BRT.
        var handler = new ListarFuncionariosQueryHandler(db, TenantTeste.Contexto(),
            timeProvider: new FakeTimeProvider(new DateTime(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc)));
        var lista = await handler.Handle(new ListarFuncionariosQuery(ParaVenda: true), CancellationToken.None);

        Assert.Equal("Ana", lista[0].Nome); // no turno, apesar do nome alfabeticamente posterior
    }

    [Fact]
    public async Task ParaVenda_marca_o_funcionario_do_usuario_logado()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var usuario = new ApplicationUser { Id = Guid.NewGuid(), UserName = "ana@x.com", Email = "ana@x.com", Nome = "Ana" };
        db.Users.Add(usuario);
        var f = new Funcionario("Ana", "Atendente", usuarioId: usuario.Id);
        db.Funcionarios.Add(f);
        await db.SaveChangesAsync();

        var auth = new FakeAuthenticationStateProvider(
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Name, usuario.Email!));
        var handler = new ListarFuncionariosQueryHandler(db, TenantTeste.Contexto(), authStateProvider: auth);
        var lista = await handler.Handle(new ListarFuncionariosQuery(ParaVenda: true), CancellationToken.None);

        Assert.True(lista.Single(x => x.Id == f.Id).EhUsuarioAtual);
    }

    [Fact]
    public async Task Sem_ParaVenda_mantem_ordem_alfabetica()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        db.Funcionarios.AddRange(new Funcionario("Zuleica", "Atendente"), new Funcionario("Ana", "Atendente"));
        await db.SaveChangesAsync();

        var handler = new ListarFuncionariosQueryHandler(db, TenantTeste.Contexto());
        var lista = await handler.Handle(new ListarFuncionariosQuery(), CancellationToken.None);

        Assert.Equal(NomesEmOrdemAlfabetica, lista.Select(x => x.Nome));
    }
}