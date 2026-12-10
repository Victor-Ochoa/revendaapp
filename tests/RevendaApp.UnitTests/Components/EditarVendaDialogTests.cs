using Bunit;

using Mediator;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

using MudBlazor;
using MudBlazor.Services;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Features.Admin.Vendas;
using RevendaApp.Web.Features.Despesas.Funcionarios;
using RevendaApp.Web.Features.Estoque.Listar;
using RevendaApp.Web.Features.Vendas.NovaVenda;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// O seletor de funcionário da edição precisa exibir o funcionário JÁ gravado na venda mesmo que
/// ele tenha sido desativado depois — senão o campo aparece em branco e o operador não consegue
/// re-salvar a venda sem trocar o vendedor.
/// </summary>
public class EditarVendaDialogTests
{
    [Fact]
    public async Task Edicao_pede_funcionarios_incluindo_inativos()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        var sender = new SenderEdicao();
        ctx.Services.AddSingleton<ISender>(sender);
        ctx.Services.AddSingleton(new RevendaApp.Web.Common.VendasAtualizadasNotifier());

        var provider = ctx.Render<DialogHost>();
        var dialogService = ctx.Services.GetRequiredService<IDialogService>();
        var parametros = new DialogParameters<EditarVendaDialog> { { x => x.VendaId, SenderEdicao.VendaId } };
        _ = provider.InvokeAsync(() => dialogService.ShowAsync<EditarVendaDialog>("Editar venda", parametros));

        provider.WaitForState(() => sender.FuncionariosConsultados, TimeSpan.FromSeconds(5));

        // O funcionário gravado está inativo: só aparece se a consulta incluir inativos.
        Assert.True(sender.UltimoIncluirInativos);
        Assert.Contains("Ana Inativa", provider.Markup, StringComparison.Ordinal);
    }

    private sealed class DialogHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MudDialogProvider>(0);
            builder.CloseComponent();
        }
    }

    private sealed class SenderEdicao : ISender
    {
        public static readonly Guid VendaId = Guid.Parse("44444444-4444-4444-4444-444444444444");
        public static readonly Guid FuncionarioId = Guid.Parse("55555555-5555-5555-5555-555555555555");
        public static readonly Guid ProdutoId = Guid.Parse("66666666-6666-6666-6666-666666666666");

        public bool FuncionariosConsultados { get; private set; }
        public bool UltimoIncluirInativos { get; private set; }

        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("O diálogo usa as sobrecargas IQuery e ICommand.");

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            switch (query)
            {
                case ListarProdutosQuery:
                    return ValueTask.FromResult((TResponse)(object)new List<ProdutoListItem>
                    {
                        new(ProdutoId, "Gás 13kg", TipoProduto.Gas, 100m, 80m, 90m, 5, 1, false, true, false, 0, 0, 0),
                    });

                case ObterVendaParaEdicaoQuery:
                    return ValueTask.FromResult((TResponse)(object)new ObterVendaParaEdicaoResult(
                        VendaId, Guid.NewGuid(), "Cliente", "11999998888", FormaPagamento.Dinheiro,
                        VendaStatus.Pago, 0m, 0m, 0m,
                        [new VendaItemEdicao(ProdutoId, "Gás 13kg", 1, 100m, false)],
                        DateTime.UtcNow, FuncionarioId));

                case ListarFuncionariosQuery consulta:
                    FuncionariosConsultados = true;
                    UltimoIncluirInativos = consulta.IncluirInativos;
                    return ValueTask.FromResult((TResponse)(object)new List<FuncionarioListItem>
                    {
                        new(FuncionarioId, "Ana Inativa", "Atendente", null, null, null, Ativo: false),
                    });

                case ObterPrecosPersonalizadosQuery:
                    return ValueTask.FromResult((TResponse)(object)new Dictionary<Guid, decimal>());

                default:
                    throw new NotSupportedException($"Consulta não esperada: {query.GetType().Name}.");
            }
        }

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException($"Comando não esperado: {command.GetType().Name}.");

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