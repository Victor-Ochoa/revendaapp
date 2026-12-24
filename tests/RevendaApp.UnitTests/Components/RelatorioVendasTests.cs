using Bunit;

using Mediator;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor.Services;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Relatorios;
using RevendaApp.Web.Features.Admin.Vendas;
using RevendaApp.Web.Features.Assinatura;
using RevendaApp.Web.Features.Despesas.Funcionarios;
using RevendaApp.Web.Features.Relatorios.Vendas;
using RevendaApp.Web.Features.Vendas.NovaVenda;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// O relatório de vendas tem a tabela "Por funcionário" (o bucket "Não informado" precisa aparecer:
/// omiti-lo faria a soma por funcionário divergir do faturamento total) e a tabela de vendas
/// individuais, que é paginada no servidor com os mesmos filtros dos agregados.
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

    [Fact]
    public async Task Relatorio_lista_vendas_individuais_paginadas_no_servidor()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        var sender = new SenderRelatorioComPorFuncionario();
        ctx.Services.AddSingleton<ISender>(sender);

        var cut = ctx.Render<RelatorioVendas>();

        cut.WaitForAssertion(() =>
        {
            // A tabela pede a página ao servidor (ServerData), não recebe a lista pronta.
            Assert.NotEmpty(sender.ConsultasVendas);
            Assert.Contains("Vendas do período", cut.Markup, StringComparison.Ordinal);
        });

        // A listagem recebe o intervalo do mês civil de Brasília e a primeira página (0-based → 1).
        var mesAtual = PeriodoMes.DoDia(DateTime.UtcNow);
        var consulta = sender.ConsultasVendas[0];
        Assert.Equal(1, consulta.Pagina);
        Assert.Equal(new DateTime(mesAtual.Ano, mesAtual.Mes, 1), consulta.PeriodoDe);
        Assert.Equal(new DateTime(mesAtual.Ano, mesAtual.Mes, mesAtual.DiasNoMes), consulta.PeriodoAte);
        // Sem canal escolhido, nenhum recorte de cliente vai para a listagem.
        Assert.Null(consulta.ClienteId);
        Assert.Null(consulta.ClienteIdExcluido);
    }

    [Fact]
    public async Task Relatorio_exibe_tabela_por_produto()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<ISender>(new SenderRelatorioComPorFuncionario());

        var cut = ctx.Render<RelatorioVendas>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Por produto", cut.Markup, StringComparison.Ordinal);
            Assert.Contains("Botijão 13kg", cut.Markup, StringComparison.Ordinal);
        });
    }

    private sealed class SenderRelatorioComPorFuncionario : ISender
    {
        public List<ListarVendasPaginadoQuery> ConsultasVendas { get; } = [];

        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("O relatório usa as sobrecargas IQuery e ICommand.");

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            // A página consulta o plano antes das queries gated (relatório por período = Prata).
            if (query is ObterMinhaAssinaturaQuery)
            {
                return ValueTask.FromResult((TResponse)(object)new MinhaAssinaturaResult(
                    false, PlanoAssinatura.Ouro, StatusAssinatura.Ativa, null, 99m, false));
            }

            if (query is ListarFuncionariosQuery)
            {
                return ValueTask.FromResult((TResponse)(object)new List<FuncionarioListItem>());
            }

            if (query is BuscarClientePorTermoQuery)
            {
                return ValueTask.FromResult((TResponse)(object)new List<ClienteSugestao>());
            }

            if (query is ObterClientePortariaQuery)
            {
                return ValueTask.FromResult((TResponse)(object)null!);
            }

            if (query is ListarVendasPaginadoQuery vendas)
            {
                ConsultasVendas.Add(vendas);
                return ValueTask.FromResult((TResponse)(object)new VendasPaginadas([], 0, 0));
            }

            if (query is ObterRelatorioVendasQuery)
            {
                return ValueTask.FromResult((TResponse)(object)new RelatorioVendasResult(
                    new PeriodoRelatorio(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)),
                    [],
                    [],
                    50m,
                    10m,
                    0m,
                    1,
                    50m,
                    [new VendaPorFuncionario(null, "Não informado", 1, 50m, 10m, 0m, 50m)],
                    [new VendaPorProduto(Guid.NewGuid(), "Botijão 13kg", 1, 50m, 10m, 0m, 50m)]));
            }

            throw new NotSupportedException($"Consulta não esperada: {query.GetType().Name}.");
        }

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