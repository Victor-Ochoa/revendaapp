using Bunit;

using Mediator;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor.Services;

using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common;
using RevendaApp.Web.Features.Central;
using RevendaApp.Web.Features.Central.ListarEmpresas;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// A coluna "Status" da central é o status da <b>assinatura</b>. Antes ela mostrava apenas
/// ativo/inativo do cadastro, então uma empresa vencida há 60 dias aparecia como "Ativa" e o
/// super admin não enxergava quem estava em somente leitura.
/// </summary>
public class CentralStatusAssinaturaTests
{
    [Fact]
    public async Task Empresa_vencida_aparece_como_vencida_e_nao_como_ativa()
    {
        await using var ctx = Contexto(new EmpresaResumo(
            Guid.NewGuid(), "QA Ouro", "qa-ouro", Ativo: true, Cidade: null, Estado: null,
            TotalUsuarios: 1, CorPrimaria: null, TemLogo: false,
            Plano: PlanoAssinatura.Ouro, StatusAssinatura: StatusAssinatura.Vencida));

        var cut = ctx.Render<Central>();

        var markup = cut.Markup;
        Assert.Contains("Vencida", markup, StringComparison.Ordinal);
        Assert.DoesNotContain(">Ativa<", markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Empresa_isenta_aparece_como_isenta()
    {
        await using var ctx = Contexto(new EmpresaResumo(
            Guid.NewGuid(), "QA Isento", "qa-isento", Ativo: true, Cidade: null, Estado: null,
            TotalUsuarios: 1, CorPrimaria: null, TemLogo: false,
            Plano: PlanoAssinatura.Ouro, StatusAssinatura: StatusAssinatura.Isenta));

        var cut = ctx.Render<Central>();

        Assert.Contains("Isenta", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Empresa_inativa_continua_identificada_como_inativa()
    {
        // O ativo/inativo do cadastro não some: vira selo ao lado do nome, porque é outra decisão
        // (bloqueio de acesso) e precisa continuar visível.
        await using var ctx = Contexto(new EmpresaResumo(
            Guid.NewGuid(), "Empresa Parada", "parada", Ativo: false, Cidade: null, Estado: null,
            TotalUsuarios: 0, CorPrimaria: null, TemLogo: false,
            Plano: PlanoAssinatura.Prata, StatusAssinatura: StatusAssinatura.Ativa));

        var cut = ctx.Render<Central>();

        Assert.Contains("Inativa", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("Ativa", cut.Markup, StringComparison.Ordinal);
    }

    private static BunitContext Contexto(EmpresaResumo empresa)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<AppDbContext>(InMemoryDbContextFactory.Create());
        ctx.Services.AddSingleton<ITenantContext>(
            new FakeTenantContext(empresaId: null, ehSuperAdmin: true));
        ctx.Services.AddSingleton<IdentidadeEmpresaService>();
        ctx.Services.AddSingleton<ISender>(new SenderDeEmpresas(empresa));
        return ctx;
    }

    private sealed class SenderDeEmpresas(EmpresaResumo empresa) : ISender
    {
        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A central usa o Send de IQuery.");

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException(command.GetType().Name);

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            if (query is ListarEmpresasQuery)
            {
                return ValueTask.FromResult(
                    (TResponse)(object)new List<EmpresaResumo> { empresa }.AsReadOnly());
            }

            throw new NotSupportedException(query.GetType().Name);
        }

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A central só usa o Send tipado nos testes.");

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamCommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}