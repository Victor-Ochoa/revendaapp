using Bunit;

using Mediator;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor;
using MudBlazor.Services;

using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Features.Despesas;
using RevendaApp.Web.Features.Despesas.Listar;
using RevendaApp.Web.Features.Despesas.TiposDespesa;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// A tela /despesas mantém os botões de mutação visíveis porém desabilitados para quem não é
/// administrador (mesmo padrão do estoque): a UI não esconde, o handler é o limite real.
/// </summary>
public class DespesasPaginaTests
{
    [Fact]
    public async Task Vendedor_ve_o_botao_nova_despesa_desabilitado()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<AppDbContext>(InMemoryDbContextFactory.Create());
        ctx.Services.AddSingleton<ITenantContext>(new FakeTenantContext(TenantTeste.EmpresaId));
        ctx.Services.AddSingleton<IdentidadeEmpresaService>();
        ctx.Services.AddSingleton(new DespesasAtualizadasNotifier());
        ctx.Services.AddSingleton<IUsuarioAutenticado>(new VendedorFake());
        ctx.Services.AddSingleton<ISender>(new SenderDeDespesas());

        var cut = ctx.Render<Despesas>();

        cut.WaitForAssertion(() =>
        {
            var botao = cut.FindAll("button").First(b => b.TextContent.Contains("Nova despesa"));
            Assert.True(botao.HasAttribute("disabled"));
        });
    }

    [Fact]
    public async Task Administrador_ve_o_botao_nova_despesa_habilitado()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<AppDbContext>(InMemoryDbContextFactory.Create());
        ctx.Services.AddSingleton<ITenantContext>(new FakeTenantContext(TenantTeste.EmpresaId));
        ctx.Services.AddSingleton<IdentidadeEmpresaService>();
        ctx.Services.AddSingleton(new DespesasAtualizadasNotifier());
        ctx.Services.AddSingleton<IUsuarioAutenticado>(new AdminFake());
        ctx.Services.AddSingleton<ISender>(new SenderDeDespesas());

        var cut = ctx.Render<Despesas>();

        cut.WaitForAssertion(() =>
        {
            var botao = cut.FindAll("button").First(b => b.TextContent.Contains("Nova despesa"));
            Assert.False(botao.HasAttribute("disabled"));
        });
    }

    private sealed class VendedorFake : IUsuarioAutenticado
    {
        public Task<bool> EhAdministradorAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task RequerAdminAsync(CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Somente administradores podem executar esta operação.");
    }

    private sealed class AdminFake : IUsuarioAutenticado
    {
        public Task<bool> EhAdministradorAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RequerAdminAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class SenderDeDespesas : ISender
    {
        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            object resposta = query switch
            {
                ListarDespesasQuery => Array.Empty<DespesaListItem>(),
                ObterResumoDespesasQuery => new ResumoDespesas(0m, 0m, 0m),
                ListarTiposDespesaQuery => Array.Empty<TipoDespesaListItem>(),
                _ => throw new NotSupportedException($"Consulta não esperada: {query.GetType().Name}."),
            };

            return ValueTask.FromResult((TResponse)resposta);
        }

        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamQuery<TResponse> query, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamCommand<TResponse> command, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}