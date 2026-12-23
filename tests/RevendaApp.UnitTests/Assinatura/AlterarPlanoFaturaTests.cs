using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;
using RevendaApp.Web.Features.Central.Assinatura;

namespace RevendaApp.UnitTests.Assinatura;

/// <summary>
/// A cobrança é manual: a central aplica o plano e depois marca a fatura como paga. Sem fatura
/// gerada, o botão "Registrar pagamento" nunca aparece e o ciclo
/// vencer → pagar → voltar a operar não fecha.
/// </summary>
/// <remarks>
/// A fatura emitida é sempre a do <b>período seguinte</b>, com vencimento na data em que a
/// assinatura vence: aplica-se o plano concedendo o período, e o pagamento compra o próximo —
/// renovando o vencimento e emitindo a fatura seguinte. Um único fluxo recorrente, idempotente.
/// </remarks>
public class AlterarPlanoFaturaTests
{
    private static readonly DateTime Agora = new(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc);

    private static readonly TimeProvider Relogio = TestHelpers.TimeProviderFixo.Em(Agora);

    [Fact]
    public async Task Aplicar_plano_pago_gera_fatura_em_aberto_do_periodo_seguinte()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Gratis);
        await using var _ = db;

        Assert.True(await Plano(db).Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Prata, Meses: 1), CancellationToken.None));

        var empresa = await db.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId);
        var fatura = await db.FaturasAssinatura.AsNoTracking().SingleAsync(f => f.EmpresaId == empresaId);

        Assert.Equal("2027-01", fatura.Competencia);
        Assert.Equal(49m, fatura.Valor);
        Assert.False(fatura.Paga);
        Assert.Equal(empresa.VencimentoEm, fatura.VencimentoEm);
    }

    [Fact]
    public async Task Aplicar_plano_pago_de_varios_meses_gera_uma_fatura_por_mes()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Gratis);
        await using var _ = db;

        await Plano(db).Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Ouro, Meses: 3), CancellationToken.None);

        var faturas = await db.FaturasAssinatura.AsNoTracking()
            .Where(f => f.EmpresaId == empresaId)
            .OrderBy(f => f.Competencia)
            .ToListAsync();

        // Três meses concedidos = três cobranças mensais, uma por competência, todas em aberto.
        Assert.Equal(["2027-01", "2027-02", "2027-03"], faturas.Select(f => f.Competencia));
        Assert.All(faturas, f => Assert.Equal(99m, f.Valor));
        Assert.All(faturas, f => Assert.False(f.Paga));

        var empresa = await db.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId);
        Assert.Equal(empresa.VencimentoEm, faturas[^1].VencimentoEm);
    }

    [Fact]
    public async Task Pagar_fatura_intermediaria_nao_estende_o_vencimento()
    {
        // Com 3 meses concedidos, quitar a 1ª parcela não compra mês novo: o período já está pago
        // até o vencimento. Só a fatura que fecha o período corrente renova.
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Gratis);
        await using var _ = db;

        await Plano(db).Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Ouro, Meses: 3), CancellationToken.None);

        var vencimentoInicial = (await db.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId))
            .VencimentoEm!.Value;
        var primeira = await db.FaturasAssinatura.AsNoTracking()
            .Where(f => f.EmpresaId == empresaId)
            .OrderBy(f => f.Competencia)
            .FirstAsync();

        Assert.True(await Pagamento(db).Handle(
            new RegistrarPagamentoAssinaturaCommand(primeira.Id), CancellationToken.None));

        var empresa = await db.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId);
        Assert.Equal(vencimentoInicial, empresa.VencimentoEm!.Value);
        Assert.Equal(3, await db.FaturasAssinatura.CountAsync(f => f.EmpresaId == empresaId));
    }

    [Fact]
    public async Task Aplicar_plano_pago_congela_o_valor_negociado_na_fatura()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Gratis);
        await using var _ = db;

        await Plano(db).Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Prata, Meses: 1, ValorMensal: 29m),
            CancellationToken.None);

        var fatura = await db.FaturasAssinatura.AsNoTracking().SingleAsync(f => f.EmpresaId == empresaId);
        Assert.Equal(29m, fatura.Valor);
    }

    [Fact]
    public async Task Aplicar_plano_gratis_nao_gera_fatura()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Ouro);
        await using var _ = db;

        await Plano(db).Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Gratis), CancellationToken.None);

        Assert.False(await db.FaturasAssinatura.AnyAsync(f => f.EmpresaId == empresaId));
    }

    [Fact]
    public async Task Aplicar_plano_isento_nao_gera_fatura()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Gratis);
        await using var _ = db;

        await Plano(db).Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Ouro, Meses: 12, Isento: true),
            CancellationToken.None);

        Assert.False(await db.FaturasAssinatura.AnyAsync(f => f.EmpresaId == empresaId));
    }

    [Fact]
    public async Task Reaplicar_o_mesmo_plano_nao_duplica_a_fatura()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Gratis);
        await using var _ = db;

        var handler = Plano(db);
        await handler.Handle(new AlterarPlanoCommand(empresaId, PlanoAssinatura.Prata, Meses: 1), CancellationToken.None);
        await handler.Handle(new AlterarPlanoCommand(empresaId, PlanoAssinatura.Prata, Meses: 1), CancellationToken.None);

        Assert.Equal(1, await db.FaturasAssinatura.CountAsync(f => f.EmpresaId == empresaId));
    }

    [Fact]
    public async Task Pagar_a_fatura_estende_um_mes_e_emite_a_proxima()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Gratis);
        await using var _ = db;

        await Plano(db).Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Prata, Meses: 1), CancellationToken.None);

        var vencimentoInicial = (await db.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId))
            .VencimentoEm!.Value;
        var fatura = await db.FaturasAssinatura.AsNoTracking().SingleAsync(f => f.EmpresaId == empresaId);

        Assert.True(await Pagamento(db).Handle(
            new RegistrarPagamentoAssinaturaCommand(fatura.Id), CancellationToken.None));

        var empresa = await db.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId);
        Assert.Equal(vencimentoInicial.AddMonths(1), empresa.VencimentoEm!.Value);

        // A fatura paga continua no histórico e a do mês seguinte fica em aberto.
        var faturas = await db.FaturasAssinatura.AsNoTracking()
            .Where(f => f.EmpresaId == empresaId)
            .OrderBy(f => f.Competencia)
            .ToListAsync();

        Assert.Equal(2, faturas.Count);
        Assert.True(faturas[0].Paga);
        Assert.False(faturas[1].Paga);
        Assert.Equal("2027-02", faturas[1].Competencia);
        Assert.Equal(empresa.VencimentoEm, faturas[1].VencimentoEm);
    }

    [Fact]
    public async Task Pagar_a_fatura_libera_a_escrita_e_os_modulos_do_plano()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Prata, vencimento: Agora.AddDays(-60));
        await using var _ = db;

        var empresa = await db.Set<Empresa>().SingleAsync(e => e.Id == empresaId);
        // Competência coerente com o vencimento (outubro/2026): é a fatura que fecha o período.
        var fatura = new FaturaAssinatura(empresaId, "2026-10", 49m, Agora.AddDays(-60));
        db.FaturasAssinatura.Add(fatura);
        await db.SaveChangesAsync();

        var antes = new AssinaturaContext(db, new TestHelpers.FakeTenantContext(empresaId), Relogio);
        await antes.ObterAsync();
        Assert.False(antes.PodeEscrever);

        Assert.True(await Pagamento(db).Handle(
            new RegistrarPagamentoAssinaturaCommand(fatura.Id), CancellationToken.None));

        var depois = new AssinaturaContext(db, new TestHelpers.FakeTenantContext(empresaId), Relogio);
        await depois.ObterAsync();
        Assert.True(depois.PodeEscrever);
        Assert.True(depois.PermiteModulo(ModuloPlano.Fiado));
    }

    [Fact]
    public async Task Pagar_duas_vezes_nao_renova_nem_emite_fatura_duplicada()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Gratis);
        await using var _ = db;

        await Plano(db).Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Prata, Meses: 1), CancellationToken.None);

        var fatura = await db.FaturasAssinatura.AsNoTracking().SingleAsync(f => f.EmpresaId == empresaId);
        var pagamento = Pagamento(db);

        await pagamento.Handle(new RegistrarPagamentoAssinaturaCommand(fatura.Id), CancellationToken.None);
        var primeiro = (await db.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId)).VencimentoEm;

        await pagamento.Handle(new RegistrarPagamentoAssinaturaCommand(fatura.Id), CancellationToken.None);
        var segundo = (await db.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId)).VencimentoEm;

        Assert.Equal(primeiro, segundo);
        Assert.Equal(2, await db.FaturasAssinatura.CountAsync(f => f.EmpresaId == empresaId));
    }

    [Fact]
    public async Task Pagar_fatura_de_empresa_isenta_nao_emite_a_proxima()
    {
        var (db, empresaId) = await CriarEmpresaAsync(PlanoAssinatura.Ouro, isento: true);
        await using var _ = db;

        var fatura = new FaturaAssinatura(empresaId, "2026-12", 99m, Agora.AddDays(10));
        db.FaturasAssinatura.Add(fatura);
        await db.SaveChangesAsync();

        Assert.True(await Pagamento(db).Handle(
            new RegistrarPagamentoAssinaturaCommand(fatura.Id), CancellationToken.None));

        Assert.Equal(1, await db.FaturasAssinatura.CountAsync(f => f.EmpresaId == empresaId));
    }

    private static AlterarPlanoCommandHandler Plano(RevendaApp.Infrastructure.AppDbContext db) =>
        new(db, new TestHelpers.FakeTenantContext(empresaId: null, ehSuperAdmin: true), Relogio);

    private static RegistrarPagamentoAssinaturaCommandHandler Pagamento(RevendaApp.Infrastructure.AppDbContext db) =>
        new(db, new TestHelpers.FakeTenantContext(empresaId: null, ehSuperAdmin: true), Relogio);

    /// <summary>
    /// Cria a empresa em modo central: a central administra empresas que não são o tenant do
    /// contexto, então o contexto não é filtrado.
    /// </summary>
    private static async Task<(RevendaApp.Infrastructure.AppDbContext Db, Guid EmpresaId)> CriarEmpresaAsync(
        PlanoAssinatura plano, DateTime? vencimento = null, bool isento = false)
    {
        var db = TestHelpers.InMemoryDbContextFactory.Create();

        var empresa = new Empresa($"fatura-{Guid.NewGuid():N}", "Empresa de fatura");
        empresa.DefinirAssinatura(
            plano, vencimento ?? Agora.AddDays(30), PlanoDefinicao.Obter(plano).PrecoMensal, isento);

        db.Set<Empresa>().Add(empresa);
        await db.SaveChangesAsync();

        return (db, empresa.Id);
    }
}