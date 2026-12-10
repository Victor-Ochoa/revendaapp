using Bunit;

using Mediator;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor.Services;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Relatorios;
using RevendaApp.Web.Features.Despesas.Funcionarios;
using RevendaApp.Web.Features.Relatorios.Vendas;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// O relatório de vendas passa a ter a tabela "Por funcionário". O bucket "Não informado" (vendas
/// sem funcionário) precisa aparecer: omiti-lo faria a soma por funcionário divergir do faturamento
/// total, escondendo vendas do relatório.
/// </summary>
public class RelatorioVendasTests
{
    [Fact]
    public async Task Relatorio_exibe_tabela_por_funcionario_com_bucket_nao_informado()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderRelatorioComPorFuncionario());

        var cut = ctx.Render<RelatorioVendas>();

        cut.WaitForAssertion(() => Assert.Contains("Não informado", cut.Markup, StringComparison.Ordinal));
        Assert.Contains("Por funcionário", cut.Markup, StringComparison.Ordinal);
    }

    private sealed class SenderRelatorioComPorFuncionario : ISender
    {
        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("O relatório usa as sobrecargas IQuery e ICommand.");

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            query switch
            {
                ListarFuncionariosQuery => ValueTask.FromResult((TResponse)(object)new List<FuncionarioListItem>()),
                ObterRelatorioVendasQuery => ValueTask.FromResult((TResponse)(object)new RelatorioVendasResult(
                    new PeriodoMes(2026, 11),
                    [],
                    [],
                    50m,
                    10m,
                    0m,
                    1,
                    50m,
                    [new VendaPorFuncionario(null, "Não informado", 1, 50m, 10m, 0m, 50m)])),
                _ => throw new NotSupportedException($"Consulta não esperada: {query.GetType().Name}."),
            };

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException($"Comando não esperado: {command.GetType().Name}.");

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("O relatório só usa o Send tipado.");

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