using Bunit;

using Mediator;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

using MudBlazor;
using MudBlazor.Services;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Features.Home;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// O detalhe da venda precisa mostrar <b>quem fez a venda</b>. Sem isso o operador vê cliente,
/// itens e totais, mas não consegue responder "quem vendeu isto?" — que é o motivo da feature.
/// </summary>
public class DetalheVendaDialogTests
{
    [Fact]
    public async Task Detalhe_mostra_o_funcionario_que_fez_a_venda()
    {
        var markup = await RenderAsync(new VendaParaDetalheResult(
            Guid.NewGuid(), Guid.NewGuid(), "Maria Souza", "11988887777",
            FormaPagamento.Dinheiro, VendaStatus.Pago, 100m, 40m, 0m, 0m,
            new DateTime(2026, 12, 10, 14, 30, 0),
            [new VendaItemParaDetalhe(Guid.NewGuid(), "Botijão 13kg", 1, 100m, 60m, false)],
            FuncionarioId: Guid.NewGuid(),
            FuncionarioNome: "Ana Paula"));

        Assert.Contains("Ana Paula", markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// Venda anterior à identificação do vendedor não pode mostrar "Funcionário:" vazio nem
    /// quebrar o modal — mostra o rótulo explícito.
    /// </summary>
    [Fact]
    public async Task Detalhe_mostra_nao_informado_quando_a_venda_nao_tem_funcionario()
    {
        var markup = await RenderAsync(new VendaParaDetalheResult(
            Guid.NewGuid(), Guid.NewGuid(), "Maria Souza", "11988887777",
            FormaPagamento.Dinheiro, VendaStatus.Pago, 100m, 40m, 0m, 0m,
            new DateTime(2026, 12, 10, 14, 30, 0),
            [new VendaItemParaDetalhe(Guid.NewGuid(), "Botijão 13kg", 1, 100m, 60m, false)]));

        Assert.Contains(VendaParaDetalheResult.NaoInformado, markup, StringComparison.Ordinal);
    }

    private static async Task<string> RenderAsync(VendaParaDetalheResult venda)
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderDetalhe(venda));

        var provider = ctx.Render<DialogHost>();
        var dialogService = ctx.Services.GetRequiredService<IDialogService>();
        var parametros = new DialogParameters<DetalheVendaDialog> { { x => x.VendaId, venda.VendaId } };

        _ = provider.InvokeAsync(() => dialogService.ShowAsync<DetalheVendaDialog>("Detalhe da venda", parametros));

        provider.WaitForState(
            () => provider.Markup.Contains(venda.ClienteNome, StringComparison.Ordinal),
            TimeSpan.FromSeconds(5));

        return provider.Markup;
    }

    private sealed class DialogHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MudDialogProvider>(0);
            builder.CloseComponent();
        }
    }

    private sealed class SenderDetalhe(VendaParaDetalheResult venda) : ISender
    {
        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("O diálogo usa a sobrecarga IQuery.");

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            query is ObterVendaParaDetalheQuery
                ? ValueTask.FromResult((TResponse)(object)venda)
                : throw new NotSupportedException($"Consulta não esperada: {query.GetType().Name}.");

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("O diálogo não envia comandos.");

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("O diálogo só usa o Send tipado.");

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