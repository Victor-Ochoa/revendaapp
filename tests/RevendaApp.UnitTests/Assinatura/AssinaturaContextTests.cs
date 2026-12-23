using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.UnitTests.Assinatura;

/// <summary>
/// <see cref="AssinaturaContext"/> é a fonte do plano/status da empresa corrente para o
/// <c>AssinaturaBehavior</c> e para a UI. Estes testes provam o <b>fail-closed</b> e as fronteiras
/// de plano/vencimento.
/// </summary>
public class AssinaturaContextTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 21);

    private static TimeProvider Relogio =>
        TestHelpers.TimeProviderFixo.Em(new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task Antes_de_carregar_o_contexto_e_fail_closed()
    {
        var empresaId = Guid.NewGuid();
        await using var db = TestHelpers.InMemoryDbContextFactory.Create(empresaId);
        var contexto = new AssinaturaContext(db, new TestHelpers.FakeTenantContext(empresaId), Relogio);

        Assert.False(contexto.PodeEscrever);
        Assert.False(contexto.PermiteModulo(ModuloPlano.Despesas));
        Assert.False(contexto.PermiteModulo(ModuloPlano.Fiado));
        Assert.Equal(StatusAssinatura.Vencida, contexto.Status);
    }

    [Fact]
    public async Task Modo_central_libera_tudo_e_nao_consulta_o_banco()
    {
        var tenant = new TestHelpers.FakeTenantContext(empresaId: null, ehSuperAdmin: true);
        await using var db = TestHelpers.InMemoryDbContextFactory.Create(tenant: tenant);
        var contexto = new AssinaturaContext(db, tenant, Relogio);

        var empresa = await contexto.ObterAsync();

        Assert.Null(empresa);
        Assert.True(contexto.ModoCentral);
        Assert.True(contexto.PermiteModulo(ModuloPlano.Despesas));
        Assert.True(contexto.PermiteModulo(ModuloPlano.Fiado));
        Assert.True(contexto.PodeEscrever);
    }

    [Fact]
    public async Task Empresa_gratis_nao_libera_fiado_nem_despesas()
    {
        var (db, empresa, contexto) = await CriarAsync(PlanoAssinatura.Gratis);

        await using var _ = db;
        await contexto.ObterAsync();

        Assert.True(contexto.PermiteModulo(ModuloPlano.Vendas));
        Assert.False(contexto.PermiteModulo(ModuloPlano.Fiado));
        Assert.False(contexto.PermiteModulo(ModuloPlano.Despesas));
        Assert.True(contexto.PodeEscrever);
        Assert.Equal(StatusAssinatura.Ativa, contexto.Status);
        Assert.Equal(empresa.Id, (await contexto.ObterAsync())!.Id);
    }

    [Fact]
    public async Task Empresa_prata_libera_fiado_mas_nao_despesas()
    {
        var (db, _, contexto) = await CriarAsync(PlanoAssinatura.Prata, vencimento: Hoje.AddDays(10));

        await using var _ = db;
        await contexto.ObterAsync();

        Assert.True(contexto.PermiteModulo(ModuloPlano.Fiado));
        Assert.False(contexto.PermiteModulo(ModuloPlano.Despesas));
        Assert.True(contexto.PodeEscrever);
    }

    [Fact]
    public async Task Empresa_vencida_nao_pode_escrever()
    {
        var (db, _, contexto) = await CriarAsync(PlanoAssinatura.Prata, vencimento: Hoje.AddDays(-60));

        await using var _ = db;
        await contexto.ObterAsync();

        Assert.Equal(StatusAssinatura.Vencida, contexto.Status);
        Assert.False(contexto.PodeEscrever);
    }

    [Fact]
    public async Task Empresa_vencida_continua_lendo_os_modulos_do_plano()
    {
        var (db, _, contexto) = await CriarAsync(PlanoAssinatura.Ouro, vencimento: Hoje.AddDays(-60));

        await using var _ = db;
        await contexto.ObterAsync();

        Assert.False(contexto.PodeEscrever);
        Assert.True(contexto.PermiteModulo(ModuloPlano.Despesas));
    }

    [Fact]
    public async Task Empresa_isenta_nunca_entra_em_carencia()
    {
        var (db, _, contexto) = await CriarAsync(PlanoAssinatura.Ouro, vencimento: Hoje.AddYears(-1), isento: true);

        await using var _ = db;
        await contexto.ObterAsync();

        Assert.Equal(StatusAssinatura.Isenta, contexto.Status);
        Assert.True(contexto.PodeEscrever);
    }

    /// <summary>
    /// Cria a empresa em modo central (id gerado pela entidade) e devolve um
    /// <see cref="AssinaturaContext"/> com tenant apontando para o id real dela.
    /// </summary>
    private static async Task<(AppDbContext Db, Empresa Empresa, AssinaturaContext Contexto)> CriarAsync(
        PlanoAssinatura plano, DateOnly? vencimento = null, bool isento = false)
    {
        var db = TestHelpers.InMemoryDbContextFactory.Create();

        var empresa = new Empresa($"teste-{Guid.NewGuid():N}", "Empresa de teste");
        empresa.DefinirAssinatura(
            plano,
            vencimento?.ToDateTime(TimeOnly.MinValue),
            PlanoDefinicao.Obter(plano).PrecoMensal,
            isento);

        db.Set<Empresa>().Add(empresa);
        await db.SaveChangesAsync();

        var tenant = new TestHelpers.FakeTenantContext(empresa.Id);
        return (db, empresa, new AssinaturaContext(db, tenant, Relogio));
    }
}