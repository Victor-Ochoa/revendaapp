using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Clientes.Detalhe;

namespace RevendaApp.UnitTests.Features.Clientes;

/// <summary>
/// Histórico de compras da tela do cliente é paginado no servidor: o cliente pode ter centenas de
/// vendas e a tela não precisa materializar todas para desenhar a primeira página.
/// </summary>
public class ListarComprasClientePaginadoQueryHandlerTests
{
    private static async Task<Guid> CriarClienteComVendasAsync(AppDbContext db, int quantidadeVendas)
    {
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);

        for (var i = 0; i < quantidadeVendas; i++)
        {
            var venda = new Venda(cliente.Id, FormaPagamento.Dinheiro, DateTime.UtcNow.AddDays(-i));
            venda.AdicionarItem(Guid.NewGuid(), quantidade: 1, precoUnitario: 100m, precoCustoUnitario: 60m);
            db.Vendas.Add(venda);
        }

        await db.SaveChangesAsync();
        return cliente.Id;
    }

    [Fact]
    public async Task Handle_DeveDevolverSomenteAPaginaComOTotalDoCliente()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var clienteId = await CriarClienteComVendasAsync(db, quantidadeVendas: 5);

        var handler = new ListarComprasClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var pagina2 = await handler.Handle(
            new ListarComprasClientePaginadoQuery(clienteId, Pagina: 2, TamanhoPagina: 2),
            CancellationToken.None);

        Assert.Equal(5, pagina2.Total);
        Assert.Equal(3, pagina2.TotalPaginas);
        Assert.Equal(2, pagina2.Itens.Count);
    }

    [Fact]
    public async Task Handle_DeveOrdenarPelaCompraMaisRecentePrimeiro()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);

        var antiga = new Venda(cliente.Id, FormaPagamento.Dinheiro, DateTime.UtcNow.AddDays(-10));
        antiga.AdicionarItem(Guid.NewGuid(), 1, 100m, 60m);
        var recente = new Venda(cliente.Id, FormaPagamento.Pix, DateTime.UtcNow.AddDays(-1));
        recente.AdicionarItem(Guid.NewGuid(), 2, 100m, 60m);
        db.Vendas.AddRange(antiga, recente);
        await db.SaveChangesAsync();

        var handler = new ListarComprasClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarComprasClientePaginadoQuery(cliente.Id), CancellationToken.None);

        Assert.Equal([recente.Id, antiga.Id], resultado.Itens.Select(i => i.VendaId).ToArray());
    }

    [Fact]
    public async Task Handle_DeveIgnorarVendasExcluidasEComprasDeOutrosClientes()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        var outro = new Cliente("João Silva", "11999998888", "Rua B, 2");
        db.Clientes.AddRange(cliente, outro);

        var ativa = new Venda(cliente.Id, FormaPagamento.Dinheiro);
        ativa.AdicionarItem(Guid.NewGuid(), 1, 100m, 60m);
        var excluida = new Venda(cliente.Id, FormaPagamento.Fiado);
        excluida.AdicionarItem(Guid.NewGuid(), 1, 100m, 60m);
        excluida.Excluir();
        var deOutro = new Venda(outro.Id, FormaPagamento.Pix);
        deOutro.AdicionarItem(Guid.NewGuid(), 1, 100m, 60m);
        db.Vendas.AddRange(ativa, excluida, deOutro);
        await db.SaveChangesAsync();

        var handler = new ListarComprasClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarComprasClientePaginadoQuery(cliente.Id), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Equal(ativa.Id, Assert.Single(resultado.Itens).VendaId);
    }

    [Fact]
    public async Task Handle_DeveProjetarValorLucroEEntregaDaVenda()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);

        var venda = new Venda(cliente.Id, FormaPagamento.Dinheiro);
        venda.AdicionarItem(Guid.NewGuid(), quantidade: 3, precoUnitario: 100m, precoCustoUnitario: 60m);
        venda.AplicarDesconto(10m);
        venda.DefinirValorEntrega(15m);
        db.Vendas.Add(venda);
        await db.SaveChangesAsync();

        var handler = new ListarComprasClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var item = Assert.Single((await handler.Handle(
            new ListarComprasClientePaginadoQuery(cliente.Id), CancellationToken.None)).Itens);

        // ValorTotal = 300 − 10 + 15; Lucro = (100 − 60) × 3 − 10 (desconto rateado).
        Assert.Equal(305m, item.ValorTotal);
        Assert.Equal(110m, item.LucroTotal);
        Assert.Equal(15m, item.ValorEntrega);
        Assert.Equal(FormaPagamento.Dinheiro, item.FormaPagamento);
        Assert.Equal(VendaStatus.Pago, item.Status);
    }

    [Fact]
    public async Task Handle_DeveRetornarVazioComTotalPreservado_QuandoPaginaForaDoLimite()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var clienteId = await CriarClienteComVendasAsync(db, quantidadeVendas: 1);

        var handler = new ListarComprasClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarComprasClientePaginadoQuery(clienteId, Pagina: 99), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Empty(resultado.Itens);
    }

    [Fact]
    public async Task Handle_DeveClamparPaginaETamanhoInvalidos()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var clienteId = await CriarClienteComVendasAsync(db, quantidadeVendas: 2);

        var handler = new ListarComprasClientePaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarComprasClientePaginadoQuery(clienteId, Pagina: 0, TamanhoPagina: 0),
            CancellationToken.None);

        Assert.Equal(2, resultado.Total);
        Assert.Single(resultado.Itens);
    }
}