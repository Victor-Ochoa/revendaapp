using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Central.ListarEmpresas;

namespace RevendaApp.UnitTests.Features.Central;

/// <summary>
/// A listagem da central é onde o super admin decide quem cobrar. Ela precisa trazer o aviso de
/// vencimento e os dias restantes já calculados — a tela não recalcula data (e não tem "hoje").
/// </summary>
public class ListarEmpresasAvisoTests
{
    private static readonly DateTime Agora = new(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Listagem_traz_a_empresa_vencida_com_aviso_e_dias_negativos()
    {
        var db = TestHelpers.InMemoryDbContextFactory.Create();
        await using var _ = db;

        var empresa = new Empresa("vencida", "Empresa Vencida");
        empresa.DefinirAssinatura(
            PlanoAssinatura.Prata,
            Agora.AddDays(-40),
            PlanoDefinicao.Obter(PlanoAssinatura.Prata).PrecoMensal);
        db.Set<Empresa>().Add(empresa);
        await db.SaveChangesAsync();

        var resumo = await ListarAsync(db);

        var linha = Assert.Single(resumo);
        Assert.Equal(AvisoCobranca.Vencida, linha.AvisoCobranca);
        Assert.Equal(-40, linha.DiasParaVencimento);
    }

    [Fact]
    public async Task Listagem_marca_empresa_a_vencer_na_janela_de_aviso()
    {
        var db = TestHelpers.InMemoryDbContextFactory.Create();
        await using var _ = db;

        var empresa = new Empresa("a-vencer", "Empresa a Vencer");
        empresa.DefinirAssinatura(
            PlanoAssinatura.Ouro,
            Agora.AddDays(3),
            PlanoDefinicao.Obter(PlanoAssinatura.Ouro).PrecoMensal);
        db.Set<Empresa>().Add(empresa);
        await db.SaveChangesAsync();

        var linha = Assert.Single(await ListarAsync(db));

        Assert.Equal(AvisoCobranca.AVencer, linha.AvisoCobranca);
        Assert.Equal(3, linha.DiasParaVencimento);
    }

    [Fact]
    public async Task Listagem_nao_avisa_empresa_em_dia_nem_isenta()
    {
        var db = TestHelpers.InMemoryDbContextFactory.Create();
        await using var _ = db;

        var emDia = new Empresa("em-dia", "Empresa em Dia");
        emDia.DefinirAssinatura(
            PlanoAssinatura.Prata,
            Agora.AddDays(60),
            PlanoDefinicao.Obter(PlanoAssinatura.Prata).PrecoMensal);

        var isenta = new Empresa("isenta", "Empresa Isenta");
        isenta.DefinirAssinatura(
            PlanoAssinatura.Ouro, Agora.AddDays(-90), PlanoDefinicao.Obter(PlanoAssinatura.Ouro).PrecoMensal,
            isento: true);

        db.Set<Empresa>().AddRange(emDia, isenta);
        await db.SaveChangesAsync();

        var resumos = await ListarAsync(db);

        Assert.All(resumos, r => Assert.Equal(AvisoCobranca.Nenhum, r.AvisoCobranca));
    }

    private static async Task<IReadOnlyList<EmpresaResumo>> ListarAsync(AppDbContext db)
    {
        var handler = new ListarEmpresasQueryHandler(
            db, new FakeTenantContext(empresaId: null, ehSuperAdmin: true), TestHelpers.TimeProviderFixo.Em(Agora));

        return await handler.Handle(new ListarEmpresasQuery(), CancellationToken.None);
    }
}