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
using RevendaApp.Web.Features.Clientes.Detalhe;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// Histórico de compras e histórico de pagamentos na tela do cliente são paginados no servidor. As
/// tabelas precisam continuar com <c>ServerData</c>: voltar para <c>Items</c> faria a tela carregar
/// todo o histórico do cliente de uma vez, que é exatamente o custo que a paginação eliminou.
/// </summary>
public class ClienteDetalheComprasTests
{
    private sealed class UsuarioFake : IUsuarioAutenticado
    {
        public Task<bool> EhAdministradorAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task RequerAdminAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class SenderDeDetalhe : ISender
    {
        public List<ListarComprasClientePaginadoQuery> ConsultasCompras { get; } = [];
        public List<ListarPagamentosClientePaginadoQuery> ConsultasPagamentos { get; } = [];

        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A tela usa as sobrecargas IQuery.");

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A tela não envia comandos ao carregar.");

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            switch (query)
            {
                case ObterClienteDetalheQuery:
                    return ValueTask.FromResult((TResponse)(object)new ClienteDetalheResult(
                        TenantTeste.EmpresaId, "Maria Souza", "11988887777", "Rua A, 1", 0m, true,
                        [], [], []));

                case ListarComprasClientePaginadoQuery compras:
                    ConsultasCompras.Add(compras);
                    return ValueTask.FromResult((TResponse)(object)new ComprasClientePaginadas(
                        [new VendaHistoricoItem(
                            Guid.NewGuid(), new DateTime(2026, 3, 10, 12, 0, 0),
                            FormaPagamento.Pix, VendaStatus.Pago, 100m, 40m, 0m)],
                        Total: 1, TotalPaginas: 1));

                case ListarPagamentosClientePaginadoQuery pagamentos:
                    ConsultasPagamentos.Add(pagamentos);
                    return ValueTask.FromResult((TResponse)(object)new PagamentosClientePaginados(
                        [new PagamentoHistoricoItem(
                            Guid.NewGuid(), new DateTime(2026, 3, 11, 9, 0, 0),
                            50m, FormaPagamento.Dinheiro, null)],
                        Total: 1, TotalPaginas: 1));

                default:
                    throw new NotSupportedException($"Consulta não esperada no teste: {query.GetType().Name}.");
            }
        }

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A tela não envia mensagens não tipadas.");

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamCommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    [Fact]
    public async Task Historico_de_compras_e_pagamentos_consultam_servidor_paginado_e_mostram_o_pager()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<AppDbContext>(InMemoryDbContextFactory.Create());
        ctx.Services.AddSingleton<ITenantContext>(new FakeTenantContext(TenantTeste.EmpresaId));
        ctx.Services.AddSingleton<IdentidadeEmpresaService>();
        ctx.Services.AddSingleton<RevendaApp.Web.Common.Planos.IAssinaturaContext>(
            new RevendaApp.UnitTests.TestHelpers.AssinaturaContextFakePlano());
        ctx.Services.AddSingleton<IUsuarioAutenticado>(new UsuarioFake());

        var sender = new SenderDeDetalhe();
        ctx.Services.AddSingleton<ISender>(sender);

        var cut = ctx.Render<ClienteDetalhe>(p => p.Add(x => x.ClienteId, TenantTeste.EmpresaId));

        cut.WaitForAssertion(() =>
        {
            Assert.NotEmpty(sender.ConsultasCompras);
            Assert.NotEmpty(sender.ConsultasPagamentos);
            // Uma tabela paginada por histórico: compras e pagamentos.
            Assert.Equal(2, cut.FindComponents<MudTablePager>().Count);
        });

        // A primeira página pedida é a 1 (ServerData é 0-based).
        Assert.Equal(1, sender.ConsultasCompras[0].Pagina);
        Assert.Equal(TenantTeste.EmpresaId, sender.ConsultasCompras[0].ClienteId);
        Assert.Equal(1, sender.ConsultasPagamentos[0].Pagina);
        Assert.Equal(TenantTeste.EmpresaId, sender.ConsultasPagamentos[0].ClienteId);
    }
}