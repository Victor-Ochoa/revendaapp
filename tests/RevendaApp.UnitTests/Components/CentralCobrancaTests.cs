using Bunit;

using Mediator;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor.Services;

using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common;
using RevendaApp.Web.Features.Central;
using RevendaApp.Web.Features.Central.ListarEmpresas;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// A central precisa avisar quem está a vencer ou vencido, senão a cobrança manual só acontece
/// depois que o cliente já reclamou do bloqueio.
/// </summary>
public class CentralCobrancaTests
{
    [Fact]
    public async Task Central_mostra_painel_de_cobranca_com_quem_esta_vencido()
    {
        await using var ctx = Contexto(
            Empresa("QA Ouro", AvisoCobranca.Vencida, dias: -12, StatusAssinatura.Vencida),
            Empresa("QA Prata", AvisoCobranca.AVencer, dias: 3, StatusAssinatura.Ativa));

        var cut = ctx.Render<Central>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Cobrança", cut.Markup, StringComparison.Ordinal);
            Assert.Contains("1 vencida", cut.Markup, StringComparison.Ordinal);
            Assert.Contains("1 a vencer", cut.Markup, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Central_nao_mostra_painel_quando_ninguem_precisa_de_cobranca()
    {
        // Sem isso o painel viraria ruído fixo e o super admin pararia de olhar.
        await using var ctx = Contexto(
            Empresa("QA Em Dia", AvisoCobranca.Nenhum, dias: 90, StatusAssinatura.Ativa));

        var cut = ctx.Render<Central>();

        cut.WaitForAssertion(() => Assert.DoesNotContain("1 vencida", cut.Markup, StringComparison.Ordinal));
        Assert.DoesNotContain("1 a vencer", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Central_destaca_a_linha_vencida_com_os_dias_restantes()
    {
        await using var ctx = Contexto(
            Empresa("QA Ouro", AvisoCobranca.Vencida, dias: -12, StatusAssinatura.Vencida));

        var cut = ctx.Render<Central>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("12 dia(s) vencida", cut.Markup, StringComparison.Ordinal);
            Assert.Contains("Cobrar", cut.Markup, StringComparison.Ordinal);
        });
    }

    private static EmpresaResumo Empresa(
        string nome, AvisoCobranca aviso, int dias, StatusAssinatura status) =>
        new(
            Guid.NewGuid(), nome, nome.ToLowerInvariant().Replace(' ', '-'), Ativo: true,
            Cidade: null, Estado: null, TotalUsuarios: 1, CorPrimaria: null, TemLogo: false,
            Plano: PlanoAssinatura.Ouro, StatusAssinatura: status,
            VencimentoEm: null, AvisoCobranca: aviso, DiasParaVencimento: dias);

    private static BunitContext Contexto(params EmpresaResumo[] empresas)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<AppDbContext>(InMemoryDbContextFactory.Create());
        ctx.Services.AddSingleton<ITenantContext>(
            new FakeTenantContext(empresaId: null, ehSuperAdmin: true));
        ctx.Services.AddSingleton<IdentidadeEmpresaService>();
        ctx.Services.AddSingleton<ISender>(new SenderDeEmpresas(empresas));
        return ctx;
    }

    private sealed class SenderDeEmpresas(EmpresaResumo[] empresas) : ISender
    {
        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A central usa o Send de IQuery.");

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException(command.GetType().Name);

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            if (query is ListarEmpresasQuery)
            {
                return ValueTask.FromResult((TResponse)(object)empresas.ToList().AsReadOnly());
            }

            throw new NotSupportedException(query.GetType().Name);
        }

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A central só usa o Send tipado nos testes.");

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamCommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}