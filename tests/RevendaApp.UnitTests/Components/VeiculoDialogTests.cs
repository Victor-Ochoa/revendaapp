using Bunit;

using Mediator;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

using MudBlazor;
using MudBlazor.Services;

using RevendaApp.Web.Features.Despesas.Veiculos;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// O seletor "Mês de vencimento do IPVA" da modal de veículo precisa oferecer os doze meses com
/// rótulo e valor corretos. A regressão que estes testes travam é a captura da variável de laço:
/// os parâmetros e o <c>RenderFragment</c> dos itens são avaliados depois do <c>for</c>, então sem
/// uma cópia local do contador todos os itens recebem o valor final (13) e o rótulo cai no
/// fallback <c>"—"</c> — o operador vê doze opções iguais e nenhuma selecionável.
/// </summary>
public class VeiculoDialogTests
{
    private static readonly string[] RotulosEsperados =
    [
        "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho",
        "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro",
    ];

    private static BunitContext CriarContexto()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderSemUso());
        return ctx;
    }

    [Fact]
    public async Task Modal_oferece_os_doze_meses_com_valor_correto()
    {
        await using var ctx = CriarContexto();

        var (_, dialogo) = RenderDialogo(ctx);

        var valores = dialogo.FindComponents<MudSelectItem<int>>()
            .Select(item => item.Instance.Value)
            .ToList();

        Assert.Equal(12, valores.Count);
        Assert.Equal(Enumerable.Range(1, 12), valores);
    }

    [Fact]
    public async Task Modal_nao_mostra_o_rotulo_de_fallback_nos_itens_do_mes()
    {
        await using var ctx = CriarContexto();

        var (_, dialogo) = RenderDialogo(ctx);

        // O rótulo de cada item é o ChildContent (RenderFragment) do MudSelectItem, avaliado depois
        // do laço. Renderizá-lo prova o que o operador vê no popover sem depender do JS do MudBlazor.
        var rotulos = dialogo.FindComponents<MudSelectItem<int>>()
            .Select(item => ctx.Render(item.Instance.ChildContent!).Markup.Trim())
            .ToList();

        Assert.Equal(RotulosEsperados, rotulos);
    }

    private static (IRenderedComponent<DialogHost> Provider, IRenderedComponent<VeiculoDialog> Dialogo) RenderDialogo(BunitContext ctx)
    {
        var provider = ctx.Render<DialogHost>();
        var dialogService = ctx.Services.GetRequiredService<IDialogService>();

        _ = provider.InvokeAsync(() => dialogService.ShowAsync<VeiculoDialog>("Novo veículo"));

        provider.WaitForState(() => provider.Markup.Contains("Mês de vencimento do IPVA", StringComparison.Ordinal), TimeSpan.FromSeconds(5));

        return (provider, provider.FindComponent<VeiculoDialog>());
    }

    private sealed class DialogHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
        }
    }

    /// <summary>A modal não envia nada apenas ao ser renderizada; o stub existe só para o DI.</summary>
    private sealed class SenderSemUso : ISender
    {
        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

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