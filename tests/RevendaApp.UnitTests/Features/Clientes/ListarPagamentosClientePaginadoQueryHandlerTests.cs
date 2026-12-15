using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Clientes.Detalhe;

namespace RevendaApp.UnitTests.Features.Clientes;

/// <summary>
/// Histórico de pagamentos da tela do cliente é paginado no servidor: o cliente pode ter centenas
/// de pagamentos e a tela não precisa materializar todos para desenhar a primeira página.
/// </summary>
public class ListarPagamentosClientePaginadoQueryHandlerTests
{
    private static async Task<Guid> CriarClienteComPagamentosAsync(AppDbContext db, int quantidadePagamentos)
    {
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);

        for (var i = 0; i < quantidadePagamentos; i++)
        {
            db.Pagamentos.Add(new Pagamento(
                cliente.Id,
                10m + i,
                FormaPagamento.Dinheiro,
                data: new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(-i)));
        }

        await db.SaveChangesAsync();
        return cliente.Id;
    }

    [Fact]
    public async Task Handle_DeveDevolverSomenteAPaginaComOTotalDoCliente()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var clienteId = await CriarClienteComPagamentosAsync(db, quantidadePagamentos: 5);

        var handler = new ListarPagamentosClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var pagina2 = await handler.Handle(
            new ListarPagamentosClientePaginadoQuery(clienteId, Pagina: 2, TamanhoPagina: 2),
            CancellationToken.None);

        Assert.Equal(5, pagina2.Total);
        Assert.Equal(3, pagina2.TotalPaginas);
        Assert.Equal(2, pagina2.Itens.Count);
    }

    [Fact]
    public async Task Handle_DeveOrdenarPeloPagamentoMaisRecentePrimeiro()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);

        var antigo = new Pagamento(cliente.Id, 30m, FormaPagamento.Pix,
            data: new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc));
        var recente = new Pagamento(cliente.Id, 70m, FormaPagamento.Dinheiro,
            data: new DateTime(2026, 9, 10, 10, 0, 0, DateTimeKind.Utc));
        db.Pagamentos.AddRange(antigo, recente);
        await db.SaveChangesAsync();

        var handler = new ListarPagamentosClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarPagamentosClientePaginadoQuery(cliente.Id), CancellationToken.None);

        Assert.Equal([recente.Id, antigo.Id], resultado.Itens.Select(i => i.PagamentoId).ToArray());
    }

    [Fact]
    public async Task Handle_DeveIgnorarPagamentosDeOutrosClientes()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        var outro = new Cliente("João Silva", "11999998888", "Rua B, 2");
        db.Clientes.AddRange(cliente, outro);

        db.Pagamentos.Add(new Pagamento(cliente.Id, 50m, FormaPagamento.Dinheiro));
        db.Pagamentos.Add(new Pagamento(outro.Id, 90m, FormaPagamento.Pix));
        await db.SaveChangesAsync();

        var handler = new ListarPagamentosClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarPagamentosClientePaginadoQuery(cliente.Id), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Equal(50m, Assert.Single(resultado.Itens).Valor);
    }

    [Fact]
    public async Task Handle_DeveProjetarDataValorFormaEObservacao()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);

        db.Pagamentos.Add(new Pagamento(
            cliente.Id, 125m, FormaPagamento.Pix, observacao: "Abatimento parcial",
            data: new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();

        var handler = new ListarPagamentosClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var item = Assert.Single((await handler.Handle(
            new ListarPagamentosClientePaginadoQuery(cliente.Id), CancellationToken.None)).Itens);

        Assert.Equal(125m, item.Valor);
        Assert.Equal(FormaPagamento.Pix, item.FormaPagamento);
        Assert.Equal("Abatimento parcial", item.Observacao);
        // 15/09 10:00 UTC = 15/09 07:00 BRT.
        Assert.Equal(new DateTime(2026, 9, 15, 7, 0, 0), item.Data);
    }

    [Fact]
    public async Task Handle_DeveRetornarVazioComTotalPreservado_QuandoPaginaForaDoLimite()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var clienteId = await CriarClienteComPagamentosAsync(db, quantidadePagamentos: 1);

        var handler = new ListarPagamentosClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarPagamentosClientePaginadoQuery(clienteId, Pagina: 99), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Empty(resultado.Itens);
    }

    [Fact]
    public async Task Handle_DeveClamparPaginaETamanhoInvalidos()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var clienteId = await CriarClienteComPagamentosAsync(db, quantidadePagamentos: 2);

        var handler = new ListarPagamentosClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarPagamentosClientePaginadoQuery(clienteId, Pagina: 0, TamanhoPagina: 0),
            CancellationToken.None);

        Assert.Equal(2, resultado.Total);
        Assert.Single(resultado.Itens);
    }
}