using Bunit;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor.Services;

using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common;
using RevendaApp.Web.Components.Layout;
using RevendaApp.Web.Features.Assinatura;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// A revenda precisa saber, sem abrir Configurações, em qual plano está: o selo fica no app bar ao
/// lado do nome da empresa.
/// </summary>
/// <remarks>
/// O <see cref="MainLayout"/> não pode declarar rendermode (é compartilhado com o login SSR), então
/// o selo é um componente interativo próprio, como o <c>BannerAssinatura</c>. No modo central não há
/// plano de empresa para exibir — o selo some, e é isso que o controle negativo trava.
/// </remarks>
public class SeloPlanoTests
{
    [Theory]
    [InlineData(PlanoAssinatura.Gratis, "Grátis")]
    [InlineData(PlanoAssinatura.Prata, "Prata")]
    [InlineData(PlanoAssinatura.Ouro, "Ouro")]
    public async Task Selo_mostra_o_nome_do_plano_da_empresa(PlanoAssinatura plano, string esperado)
    {
        await using var ctx = Contexto(
            new MinhaAssinaturaResult(false, plano, StatusAssinatura.Ativa, null, 0m, false));

        var cut = ctx.Render<SeloPlano>();

        cut.WaitForAssertion(() => Assert.Contains(esperado, cut.Markup, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Selo_nao_aparece_no_modo_central()
    {
        await using var ctx = Contexto(
            new MinhaAssinaturaResult(true, PlanoAssinatura.Ouro, StatusAssinatura.Isenta, null, 0m, true));

        var cut = ctx.Render<SeloPlano>();

        cut.WaitForAssertion(() => Assert.DoesNotContain("Ouro", cut.Markup, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Selo_mostra_vencido_quando_a_assinatura_esta_vencida()
    {
        // O selo não é só decorativo: em somente leitura ele precisa dizer por quê, senão a revenda
        // vê as ações desabilitadas sem entender o motivo.
        await using var ctx = Contexto(
            new MinhaAssinaturaResult(false, PlanoAssinatura.Prata, StatusAssinatura.Vencida, null, 49m, false));

        var cut = ctx.Render<SeloPlano>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Prata", cut.Markup, StringComparison.Ordinal);
            Assert.Contains("vencid", cut.Markup, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static BunitContext Contexto(MinhaAssinaturaResult resultado)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<AppDbContext>(InMemoryDbContextFactory.Create());
        ctx.Services.AddSingleton<Mediator.ISender>(new SenderDeAssinatura(resultado));
        return ctx;
    }

    private sealed class SenderDeAssinatura(MinhaAssinaturaResult resultado) : Mediator.ISender
    {
        public ValueTask<TResponse> Send<TResponse>(Mediator.IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("O selo só consulta a assinatura.");

        public ValueTask<TResponse> Send<TResponse>(Mediator.ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask<TResponse> Send<TResponse>(Mediator.IQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            query is ObterMinhaAssinaturaQuery
                ? ValueTask.FromResult((TResponse)(object)resultado)
                : throw new NotSupportedException("Consulta inesperada no selo.");

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(Mediator.IStreamQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(Mediator.IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(Mediator.IStreamCommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}