using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.IntegrationTests.TestHelpers;
using RevendaApp.Web.Features.Clientes.Cadastrar;
using RevendaApp.Web.Features.Clientes.Detalhe;
using RevendaApp.Web.Features.Clientes.Listar;
using RevendaApp.Web.Features.Estoque.Cadastrar;
using RevendaApp.Web.Features.Estoque.Movimentar;
using RevendaApp.Web.Features.Vendas.NovaVenda;

namespace RevendaApp.IntegrationTests.Tests;

/// <summary>
/// Testes de integração dos handlers de Clientes contra um Postgres real (via
/// <see cref="DatabaseFixture"/>), cobrindo cadastro, listagem, detalhe e atualização.
/// </summary>
public class ClientesFeatureTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        // Reset completo (não só Clientes): o Postgres do AppHost usa volume persistente, então
        // outras classes de teste podem ter deixado dados (ex.: Vendas referenciando Clientes).
        await fixture.ResetDatabaseAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CadastrarEListar_DeveExibirClienteRecemCadastrado()
    {
        using var db = fixture.CreateDbContext();
        var cadastrarHandler = new CadastrarClienteCommandHandler(db, TenantIntegracao.Contexto());
        var listarHandler = new ListarClientesQueryHandler(db, TenantIntegracao.Contexto());

        await cadastrarHandler.Handle(new CadastrarClienteCommand("Maria Souza", "11988887777", "Rua A, 1"), CancellationToken.None);

        var clientes = await listarHandler.Handle(new ListarClientesQuery(), CancellationToken.None);

        var cliente = Assert.Single(clientes);
        Assert.Equal("Maria Souza", cliente.Nome);
        Assert.Equal("11988887777", cliente.Telefone);
        Assert.Equal(0m, cliente.SaldoDevedor);
    }

    [Fact]
    public async Task CadastrarClienteComTelefoneDuplicado_DeveSerRejeitadoPeloValidador()
    {
        using var db = fixture.CreateDbContext();
        var cadastrarHandler = new CadastrarClienteCommandHandler(db, TenantIntegracao.Contexto());
        await cadastrarHandler.Handle(new CadastrarClienteCommand("Maria Souza", "11988887777", "Rua A, 1"), CancellationToken.None);

        var validator = new CadastrarClienteCommandValidator(db);
        var resultado = await validator.ValidateAsync(new CadastrarClienteCommand("Outra Pessoa", "11988887777", "Rua B, 2"));

        Assert.False(resultado.IsValid);
    }

    [Fact]
    public async Task ObterDetalhe_DeveRefletirAtualizacaoDeDados()
    {
        using var db = fixture.CreateDbContext();
        var cadastrarHandler = new CadastrarClienteCommandHandler(db, TenantIntegracao.Contexto());
        var id = await cadastrarHandler.Handle(new CadastrarClienteCommand("Maria Souza", "11988887777", "Rua A, 1"), CancellationToken.None);

        var atualizarHandler = new AtualizarClienteCommandHandler(db, TenantIntegracao.Contexto());
        await atualizarHandler.Handle(new AtualizarClienteCommand(id, "Maria S. Oliveira", "11999998888", "Rua B, 2"), CancellationToken.None);

        var detalheHandler = new ObterClienteDetalheQueryHandler(db, TenantIntegracao.Contexto(), new AssinaturaLiberadaFake());
        var detalhe = await detalheHandler.Handle(new ObterClienteDetalheQuery(id), CancellationToken.None);

        Assert.NotNull(detalhe);
        Assert.Equal("Maria S. Oliveira", detalhe!.Nome);
        Assert.Equal("11999998888", detalhe.Telefone);
        Assert.Equal("Rua B, 2", detalhe.Endereco);
    }

    [Fact]
    public async Task ListarCompras_DevePaginarEProjetarValoresEmSql()
    {
        Guid clienteId;
        using (var db = fixture.CreateDbContext())
        {
            var produtoId = await new CadastrarProdutoCommandHandler(db, TenantIntegracao.Contexto())
                .Handle(new CadastrarProdutoCommand("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m, 5), CancellationToken.None);
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, TenantIntegracao.Contexto())
                .Handle(new RegistrarMovimentacaoEstoqueCommand(produtoId, TipoMovimentacaoEstoque.Entrada, 50, "Estoque inicial"), CancellationToken.None);

            // 3 compras; a última com desconto e entrega para provar a projeção em SQL.
            var vendaHandler = new RegistrarVendaCommandHandler(db, TenantIntegracao.Contexto(), new AssinaturaLiberadaFake());
            var primeira = await vendaHandler.Handle(
                new RegistrarVendaCommand(null, "Maria Souza", "11988887777", "Rua A, 1", FormaPagamento.Pix, 0m,
                    [new ItemVendaInput(produtoId, 1)]),
                CancellationToken.None);
            clienteId = primeira.ClienteId;

            await vendaHandler.Handle(
                new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Pix, 0m,
                    [new ItemVendaInput(produtoId, 2)]),
                CancellationToken.None);

            await vendaHandler.Handle(
                new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Pix, 10m,
                    [new ItemVendaInput(produtoId, 3)], ValorEntrega: 15m),
                CancellationToken.None);
        }

        using var dbLeitura = fixture.CreateDbContext();
        var handler = new ListarComprasClientePaginadoQueryHandler(dbLeitura, TenantIntegracao.Contexto());

        var pagina1 = await handler.Handle(
            new ListarComprasClientePaginadoQuery(clienteId, Pagina: 1, TamanhoPagina: 2),
            CancellationToken.None);

        Assert.Equal(3, pagina1.Total);
        Assert.Equal(2, pagina1.TotalPaginas);
        Assert.Equal(2, pagina1.Itens.Count);

        // Mais recente primeiro: a venda com desconto/entrega é a última registrada.
        var maisRecente = pagina1.Itens[0];
        Assert.Equal(305m, maisRecente.ValorTotal);   // 300 − 10 + 15
        Assert.Equal(110m, maisRecente.LucroTotal);   // (100 − 60) × 3 − 10
        Assert.Equal(15m, maisRecente.ValorEntrega);

        var pagina2 = await handler.Handle(
            new ListarComprasClientePaginadoQuery(clienteId, Pagina: 2, TamanhoPagina: 2),
            CancellationToken.None);

        Assert.Single(pagina2.Itens);
        Assert.Equal(3, pagina2.Total);
    }

    [Fact]
    public async Task ListarPagamentos_DevePaginarNoServidorMaisRecentePrimeiro()
    {
        Guid clienteId;
        using (var db = fixture.CreateDbContext())
        {
            var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
            db.Clientes.Add(cliente);
            db.Pagamentos.AddRange(
                new Pagamento(cliente.Id, 30m, FormaPagamento.Dinheiro,
                    data: new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc)),
                new Pagamento(cliente.Id, 50m, FormaPagamento.Pix,
                    data: new DateTime(2026, 3, 5, 12, 0, 0, DateTimeKind.Utc)),
                new Pagamento(cliente.Id, 70m, FormaPagamento.Credito,
                    data: new DateTime(2026, 3, 9, 12, 0, 0, DateTimeKind.Utc)));
            await db.SaveChangesAsync();
            clienteId = cliente.Id;
        }

        using var dbLeitura = fixture.CreateDbContext();
        var handler = new ListarPagamentosClientePaginadoQueryHandler(dbLeitura, TenantIntegracao.Contexto());

        var pagina1 = await handler.Handle(
            new ListarPagamentosClientePaginadoQuery(clienteId, Pagina: 1, TamanhoPagina: 2),
            CancellationToken.None);

        Assert.Equal(3, pagina1.Total);
        Assert.Equal(2, pagina1.TotalPaginas);
        // Mais recente primeiro: 70 (09/03) e 50 (05/03).
        Assert.Equal([70m, 50m], pagina1.Itens.Select(i => i.Valor).ToArray());

        var pagina2 = await handler.Handle(
            new ListarPagamentosClientePaginadoQuery(clienteId, Pagina: 2, TamanhoPagina: 2),
            CancellationToken.None);

        Assert.Equal(30m, Assert.Single(pagina2.Itens).Valor);
    }

    [Fact]
    public async Task ObterDetalhe_DeveExibirNomeRealDoProdutoComprado()
    {
        // Regressão: o handler agrupava ProdutosComprados por i.Produto?.Nome ?? "Produto removido".
        // No app real, o handler do detalhe roda num AppDbContext novo (por request), sem o produto
        // trackeado — sem .ThenInclude(i => i.Produto) a navegação fica null e todo produto aparece
        // como "Produto removido". Usa dois contexts separados para simular request de escrita e
        // request de leitura, como no app.
        Guid clienteId;
        using (var db = fixture.CreateDbContext())
        {
            var produtoId = await new CadastrarProdutoCommandHandler(db, TenantIntegracao.Contexto())
                .Handle(new CadastrarProdutoCommand("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m, 5), CancellationToken.None);
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, TenantIntegracao.Contexto())
                .Handle(new RegistrarMovimentacaoEstoqueCommand(produtoId, TipoMovimentacaoEstoque.Entrada, 20, "Estoque inicial"), CancellationToken.None);

            var vendaHandler = new RegistrarVendaCommandHandler(db, TenantIntegracao.Contexto(), new AssinaturaLiberadaFake());
            var venda = await vendaHandler.Handle(
                new RegistrarVendaCommand(null, "Maria Souza", "11988887777", "Rua A, 1", FormaPagamento.Dinheiro, 0m,
                    [new ItemVendaInput(produtoId, 2)]),
                CancellationToken.None);
            clienteId = venda.ClienteId;
        }

        // Context fresco (como a request do detalhe) — sem produto trackeado.
        using var dbLeitura = fixture.CreateDbContext();
        var detalheHandler = new ObterClienteDetalheQueryHandler(dbLeitura, TenantIntegracao.Contexto(), new AssinaturaLiberadaFake());
        var detalhe = await detalheHandler.Handle(new ObterClienteDetalheQuery(clienteId), CancellationToken.None);

        var produtoComprado = Assert.Single(detalhe!.ProdutosComprados);
        Assert.Equal("Botijão 13kg", produtoComprado.ProdutoNome);
        Assert.Equal(2, produtoComprado.QuantidadeTotal);
    }
}