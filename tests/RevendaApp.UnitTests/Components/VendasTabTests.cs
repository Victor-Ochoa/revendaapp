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
using RevendaApp.Web.Features.Admin.Vendas;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// Aba Vendas de /configuracoes: a listagem é paginada no servidor e os filtros viajam na
/// consulta. A tabela usa <c>ServerData</c> — se alguém voltar para <c>Items</c>, a página
/// materializa o histórico inteiro e o desempenho regride silenciosamente.
/// </summary>
public class VendasTabTests
{
    private sealed class SenderDeVendas : ISender
    {
        public List<ListarVendasPaginadoQuery> Consultas { get; } = [];

        public VendasPaginadas Resultado { get; set; } = new(
            [new VendaAdminListItem(
                Guid.NewGuid(), new DateTime(2026, 3, 10, 12, 0, 0),
                "Maria Souza", "11988887777", FormaPagamento.Pix, VendaStatus.Pago,
                100m, 40m, 0m, 0m, 1, "Ana")],
            Total: 1,
            TotalPaginas: 1);

        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A aba usa as sobrecargas IQuery.");

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A aba não envia comandos ao carregar.");

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            if (query is ListarVendasPaginadoQuery consulta)
            {
                Consultas.Add(consulta);
                return ValueTask.FromResult((TResponse)(object)Resultado);
            }

            throw new NotSupportedException($"Consulta não esperada no teste: {query.GetType().Name}.");
        }

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A aba não envia mensagens não tipadas.");

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamCommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private static (BunitContext Ctx, SenderDeVendas Sender) CriarContexto()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<AppDbContext>(InMemoryDbContextFactory.Create());
        ctx.Services.AddSingleton<ITenantContext>(new FakeTenantContext(TenantTeste.EmpresaId));
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());

        var sender = new SenderDeVendas();
        ctx.Services.AddSingleton<ISender>(sender);
        return (ctx, sender);
    }

    [Fact]
    public async Task Tabela_consulta_servidor_com_paginacao_e_mostra_o_pager()
    {
        var (ctx, sender) = CriarContexto();
        await using var _ = ctx;

        var cut = ctx.Render<VendasTab>();

        cut.WaitForAssertion(() =>
        {
            Assert.NotEmpty(sender.Consultas);
            Assert.Contains(cut.FindComponents<MudTablePager>(), _ => true);
        });

        // A primeira carga pede a página 1 (ServerData é 0-based) com o tamanho padrão.
        var primeira = sender.Consultas[0];
        Assert.Equal(1, primeira.Pagina);
        Assert.Equal(10, primeira.TamanhoPagina);
    }

    [Fact]
    public async Task Filtro_de_forma_de_pagamento_viaja_na_consulta_ao_servidor()
    {
        var (ctx, sender) = CriarContexto();
        await using var _ = ctx;

        var cut = ctx.Render<VendasTab>();
        cut.WaitForAssertion(() => Assert.NotEmpty(sender.Consultas));

        // Seleciona "Fiado" no seletor de forma de pagamento (primeiro MudSelect da barra).
        var formaSelect = cut.FindComponents<MudSelect<FormaPagamento?>>()[0];
        await cut.InvokeAsync(() => formaSelect.Instance.ValueChanged.InvokeAsync(FormaPagamento.Fiado));

        cut.WaitForAssertion(() =>
            Assert.Contains(sender.Consultas, q => q.FormaPagamento == FormaPagamento.Fiado));
    }

    [Fact]
    public async Task Limpar_filtros_volta_a_consultar_sem_filtros()
    {
        var (ctx, sender) = CriarContexto();
        await using var _ = ctx;

        var cut = ctx.Render<VendasTab>();
        cut.WaitForAssertion(() => Assert.NotEmpty(sender.Consultas));

        var formaSelect = cut.FindComponents<MudSelect<FormaPagamento?>>()[0];
        await cut.InvokeAsync(() => formaSelect.Instance.ValueChanged.InvokeAsync(FormaPagamento.Fiado));
        cut.WaitForAssertion(() =>
            Assert.Contains(sender.Consultas, q => q.FormaPagamento == FormaPagamento.Fiado));

        var limpar = cut.FindAll("button").First(b => b.TextContent.Contains("Limpar filtros"));
        await cut.InvokeAsync(() => limpar.Click());

        cut.WaitForAssertion(() =>
            Assert.Contains(sender.Consultas, q => q.FormaPagamento is null && q.TermoCliente == string.Empty));
    }
}