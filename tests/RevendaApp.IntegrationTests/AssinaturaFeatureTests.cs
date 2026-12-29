using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.IntegrationTests.TestHelpers;
using RevendaApp.Web.Common.Planos;
using RevendaApp.Web.Features.Central.Assinatura;
using RevendaApp.Web.Features.Clientes.Cadastrar;
using RevendaApp.Web.Features.Clientes.Pagar;
using RevendaApp.Web.Features.Despesas.Lancar;
using RevendaApp.Web.Features.Estoque.Cadastrar;
using RevendaApp.Web.Features.Vendas.NovaVenda;

namespace RevendaApp.IntegrationTests.Tests;

/// <summary>
/// Prova, contra o Postgres real, que a assinatura limita o que a empresa faz: módulo bloqueado no
/// plano e escrita bloqueada quando vencida. Usa o pipeline real do Mediator (com o
/// <see cref="RevendaApp.Web.Common.Behaviors.AssinaturaBehavior"/>) e os handlers de domínio.
/// </summary>
public class AssinaturaFeatureTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Empresa_gratis_nao_consegue_registrar_pagamento_de_fiado()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var db = fixture.CreateDbContext(empresaId);
        var tenant = new FakeTenantContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, tenant);

        // A empresa Grátis ainda consegue operar o núcleo (venda permitida)...
        Assert.True(assinatura.PermiteModulo(ModuloPlano.Vendas));

        // ...mas o módulo de fiado está bloqueado e o behavior recusa antes do handler.
        Assert.False(assinatura.PermiteModulo(ModuloPlano.Fiado));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new AssinaturaBehaviorTestDouble(assinatura)
                .ExecutarAsync(new RegistrarPagamentoCommand(Guid.NewGuid(), 10m, FormaPagamento.Dinheiro)));
    }

    [Fact]
    public async Task Empresa_ouro_pode_usar_despesas_e_fiado()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Ouro);
        using var db = fixture.CreateDbContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, new FakeTenantContext(empresaId));

        Assert.True(assinatura.PermiteModulo(ModuloPlano.Despesas));
        Assert.True(assinatura.PermiteModulo(ModuloPlano.Fiado));
        Assert.True(assinatura.PodeEscrever);
    }

    [Fact]
    public async Task Empresa_vencida_nao_pode_escrever_mas_continua_lendo()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(
            PlanoAssinatura.Prata, vencimento: DateTime.UtcNow.AddDays(-60));
        using var db = fixture.CreateDbContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, new FakeTenantContext(empresaId));

        Assert.Equal(StatusAssinatura.Vencida, assinatura.Status);
        Assert.False(assinatura.PodeEscrever);
        // Os módulos do plano continuam legíveis (relatórios/dashboards abrem).
        Assert.True(assinatura.PermiteModulo(ModuloPlano.Fiado));
    }

    [Fact]
    public async Task Empresa_isenta_nunca_vence()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(
            PlanoAssinatura.Ouro, vencimento: DateTime.UtcNow.AddYears(-1), isento: true);
        using var db = fixture.CreateDbContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, new FakeTenantContext(empresaId));

        Assert.Equal(StatusAssinatura.Isenta, assinatura.Status);
        Assert.True(assinatura.PodeEscrever);
    }

    [Fact]
    public async Task Central_alterar_plano_atualiza_vencimento_e_valor()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var dbCentral = fixture.CreateDbContextCentral();

        var handler = new AlterarPlanoCommandHandler(
            dbCentral, new FakeTenantContext(ehSuperAdmin: true), TimeProvider.System);

        var ok = await handler.Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Prata, Meses: 1), CancellationToken.None);

        Assert.True(ok);

        var empresa = await dbCentral.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId);
        Assert.Equal(PlanoAssinatura.Prata, empresa.Plano);
        Assert.Equal(49m, empresa.ValorMensal);
        Assert.NotNull(empresa.VencimentoEm);
        Assert.True(empresa.VencimentoEm > DateTime.UtcNow);
    }

    [Fact]
    public async Task Central_aplicar_plano_gera_as_faturas_do_periodo()
    {
        // Contra o Postgres real: a cobrança manual precisa da fatura para poder ser quitada, e um
        // trimestre concedido são três cobranças mensais, não uma.
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var dbCentral = fixture.CreateDbContextCentral();

        var handler = new AlterarPlanoCommandHandler(
            dbCentral, new FakeTenantContext(ehSuperAdmin: true), TimeProvider.System);

        Assert.True(await handler.Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Ouro, Meses: 3), CancellationToken.None));

        var faturas = await dbCentral.FaturasAssinatura.AsNoTracking()
            .Where(f => f.EmpresaId == empresaId)
            .OrderBy(f => f.VencimentoEm)
            .ToListAsync();

        Assert.Equal(3, faturas.Count);
        Assert.All(faturas, f => Assert.Equal(99m, f.Valor));
        Assert.All(faturas, f => Assert.False(f.Paga));

        var empresa = await dbCentral.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId);
        Assert.Equal(empresa.VencimentoEm, faturas[^1].VencimentoEm);
    }

    [Fact]
    public async Task Central_pagar_a_fatura_que_fecha_o_periodo_renova_e_emite_a_proxima()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var dbCentral = fixture.CreateDbContextCentral();

        var aplicar = new AlterarPlanoCommandHandler(
            dbCentral, new FakeTenantContext(ehSuperAdmin: true), TimeProvider.System);
        await aplicar.Handle(
            new AlterarPlanoCommand(empresaId, PlanoAssinatura.Prata, Meses: 1), CancellationToken.None);

        var fatura = await dbCentral.FaturasAssinatura.AsNoTracking()
            .SingleAsync(f => f.EmpresaId == empresaId);
        var vencimentoAntes = (await dbCentral.Set<Empresa>().AsNoTracking()
            .SingleAsync(e => e.Id == empresaId)).VencimentoEm!.Value;

        var pagar = new RegistrarPagamentoAssinaturaCommandHandler(
            dbCentral, new FakeTenantContext(ehSuperAdmin: true), TimeProvider.System);

        Assert.True(await pagar.Handle(
            new RegistrarPagamentoAssinaturaCommand(fatura.Id), CancellationToken.None));

        // A renovação soma um mês na DATA CIVIL de Brasília (não no instante UTC): o vencimento é
        // guardado como fim do dia de Brasília, e somar o mês sobre o instante UTC desliza um dia
        // quando o vencimento cai num dia > 28 (ex.: 29/01 Brasília = 30/01 em UTC, e 30/fev não
        // existe). A expectativa abaixo reproduz a regra real do handler.
        var vencimentoEsperado = RevendaApp.Web.Common.BrasilTimeZone.ParaUtc(
            DateOnly.FromDateTime(RevendaApp.Web.Common.BrasilTimeZone.ParaBrasilia(vencimentoAntes))
                .AddMonths(1)
                .ToDateTime(TimeOnly.MaxValue));
        // O timestamptz do Postgres tem resolução de microssegundos; TimeOnly.MaxValue tem 100ns.
        // Truncar para microssegundos espelha o valor como volta do banco.
        vencimentoEsperado = new DateTime(
            vencimentoEsperado.Ticks - (vencimentoEsperado.Ticks % 10), vencimentoEsperado.Kind);
        var empresa = await dbCentral.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId);
        Assert.Equal(vencimentoEsperado, empresa.VencimentoEm!.Value);

        var faturas = await dbCentral.FaturasAssinatura.AsNoTracking()
            .Where(f => f.EmpresaId == empresaId)
            .OrderBy(f => f.VencimentoEm)
            .ToListAsync();

        Assert.Equal(2, faturas.Count);
        Assert.True(faturas[0].Paga);
        Assert.False(faturas[1].Paga);
    }

    [Fact]
    public async Task Central_registrar_pagamento_renova_vencimento()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(
            PlanoAssinatura.Prata, vencimento: DateTime.UtcNow.AddDays(-5));
        using var dbCentral = fixture.CreateDbContextCentral();

        var fatura = new FaturaAssinatura(empresaId, "2026-12", 49m, DateTime.UtcNow.AddDays(-5));
        dbCentral.FaturasAssinatura.Add(fatura);
        await dbCentral.SaveChangesAsync();

        var handler = new RegistrarPagamentoAssinaturaCommandHandler(
            dbCentral, new FakeTenantContext(ehSuperAdmin: true), TimeProvider.System);

        var ok = await handler.Handle(new RegistrarPagamentoAssinaturaCommand(fatura.Id), CancellationToken.None);

        Assert.True(ok);

        var faturaPaga = await dbCentral.FaturasAssinatura.AsNoTracking().SingleAsync(f => f.Id == fatura.Id);
        Assert.True(faturaPaga.Paga);

        var empresa = await dbCentral.Set<Empresa>().AsNoTracking().SingleAsync(e => e.Id == empresaId);
        Assert.True(empresa.VencimentoEm > DateTime.UtcNow);
    }

    [Fact]
    public async Task Handler_da_central_recusa_usuario_que_nao_e_super_admin()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var db = fixture.CreateDbContextCentral();

        var handler = new AlterarPlanoCommandHandler(
            db, new FakeTenantContext(empresaId), TimeProvider.System);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(new AlterarPlanoCommand(empresaId, PlanoAssinatura.Ouro), CancellationToken.None).AsTask());
    }

    [Fact]
    public async Task Empresa_gratis_nao_consegue_vender_fiado()
    {
        // Regressão: a venda fiado cria o saldo devedor sem passar pelo RegistrarPagamento (que já
        // era bloqueado). O módulo Fiado precisa ser exigido na própria venda.
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var db = fixture.CreateDbContext(empresaId);
        var tenant = new FakeTenantContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, tenant);

        var handler = new RegistrarVendaCommandHandler(db, tenant, assinatura);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(
                new RegistrarVendaCommand(
                    ClienteId: Guid.NewGuid(), NomeClienteNovo: null, TelefoneClienteNovo: null,
                    EnderecoClienteNovo: null, FormaPagamento: FormaPagamento.Fiado, Desconto: 0m, Itens: []),
                CancellationToken.None).AsTask());
    }

    [Fact]
    public async Task Empresa_gratis_consegue_vender_a_vista()
    {
        // Controle positivo: a venda à vista continua liberada no Grátis.
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var db = fixture.CreateDbContext(empresaId);
        var tenant = new FakeTenantContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, tenant);

        var handler = new RegistrarVendaCommandHandler(db, tenant, assinatura);

        // Pix sem empréstimo não dispara nenhuma exigência de módulo (falharia adiante por cliente
        // inexistente, mas nunca pelo plano) — provamos chamando a checagem isolada.
        await handler.ExigirModulosDosEfeitosDaVendaAsync(
            new RegistrarVendaCommand(
                ClienteId: Guid.NewGuid(), NomeClienteNovo: null, TelefoneClienteNovo: null,
                EnderecoClienteNovo: null, FormaPagamento: FormaPagamento.Pix, Desconto: 0m, Itens: []),
            CancellationToken.None);
    }

    [Fact]
    public async Task Empresa_gratis_nao_consegue_vender_com_vasilhame_emprestado()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var db = fixture.CreateDbContext(empresaId);
        var tenant = new FakeTenantContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, tenant);

        var handler = new RegistrarVendaCommandHandler(db, tenant, assinatura);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(
                new RegistrarVendaCommand(
                    ClienteId: Guid.NewGuid(), NomeClienteNovo: null, TelefoneClienteNovo: null,
                    EnderecoClienteNovo: null, FormaPagamento: FormaPagamento.Dinheiro, Desconto: 0m,
                    Itens: [new ItemVendaInput(Guid.NewGuid(), 1, EhEmprestimo: true)]),
                CancellationToken.None).AsTask());
    }

    [Fact]
    public async Task Empresa_gratis_nao_consegue_listar_despesas()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var db = fixture.CreateDbContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, new FakeTenantContext(empresaId));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ExigenciaDeModuloTestDouble(assinatura)
                .ExecutarAsync(new RevendaApp.Web.Features.Despesas.Listar.ListarDespesasQuery(
                    new RevendaApp.Web.Features.Despesas.Listar.FiltroDespesas())));
    }

    [Fact]
    public async Task Empresa_gratis_nao_consegue_consultar_controle_de_vasilhames()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var db = fixture.CreateDbContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, new FakeTenantContext(empresaId));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ExigenciaDeModuloTestDouble(assinatura)
                .ExecutarAsync(new RevendaApp.Web.Features.Estoque.Vasilhames.ObterControleVasilhamesQuery()));
    }

    [Fact]
    public async Task Empresa_gratis_nao_consegue_consultar_relatorio_de_despesas()
    {
        var empresaId = await CriarEmpresaComPlanoAsync(PlanoAssinatura.Gratis);
        using var db = fixture.CreateDbContext(empresaId);
        var assinatura = await CarregarAssinaturaAsync(db, new FakeTenantContext(empresaId));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ExigenciaDeModuloTestDouble(assinatura)
                .ExecutarAsync(new RevendaApp.Web.Features.Relatorios.Despesas.ObterRelatorioDespesasQuery(
                    new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31))));
    }

    /// <summary>
    /// Cria uma empresa com plano/vencimento. Usa o contexto central (sem tenant) porque a empresa
    /// não pertence a nenhuma empresa — a fixture já cria a empresa padrão dos testes.
    /// </summary>
    private async Task<Guid> CriarEmpresaComPlanoAsync(
        PlanoAssinatura plano, DateTime? vencimento = null, bool isento = false)
    {
        using var db = fixture.CreateDbContextCentral();
        var empresa = new Empresa($"plano-{Guid.NewGuid():N}", "Empresa de assinatura");
        empresa.DefinirAssinatura(plano, vencimento, PlanoDefinicao.Obter(plano).PrecoMensal, isento);
        db.Set<Empresa>().Add(empresa);
        await db.SaveChangesAsync();
        return empresa.Id;
    }

    private static async Task<AssinaturaContext> CarregarAssinaturaAsync(
        RevendaApp.Infrastructure.AppDbContext db, FakeTenantContext tenant)
    {
        var contexto = new AssinaturaContext(db, tenant, TimeProvider.System);
        await contexto.ObterAsync();
        return contexto;
    }

    /// <summary>
    /// Exercita o <c>AssinaturaBehavior</c> real com a mensagem, sem depender do pipeline completo
    /// do Mediator (o handler nunca é chamado quando o módulo está bloqueado).
    /// </summary>
    private sealed class ExigenciaDeModuloTestDouble(AssinaturaContext assinatura)
    {
        public async Task ExecutarAsync<TMessage>(TMessage mensagem)
            where TMessage : notnull, Mediator.IMessage
        {
            var behavior = new RevendaApp.Web.Common.Behaviors.AssinaturaBehavior<TMessage, bool>(assinatura);
            await behavior.Handle(
                mensagem,
                (_, _) => new ValueTask<bool>(true),
                CancellationToken.None);
        }
    }

    /// <summary>Alias mantido para o teste de fiado original.</summary>
    private sealed class AssinaturaBehaviorTestDouble(AssinaturaContext assinatura)
    {
        public async Task ExecutarAsync<TMessage>(TMessage mensagem)
            where TMessage : notnull, Mediator.IMessage
        {
            var behavior = new RevendaApp.Web.Common.Behaviors.AssinaturaBehavior<TMessage, bool>(assinatura);
            await behavior.Handle(
                mensagem,
                (_, _) => new ValueTask<bool>(true),
                CancellationToken.None);
        }
    }
}