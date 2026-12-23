using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure.Identity;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Vendas.NovaVenda;

namespace RevendaApp.UnitTests.Features.Vendas;

public class RegistrarVendaCommandHandlerTests
{
    private static async Task<(RevendaApp.Infrastructure.AppDbContext Db, Produto Produto)> CriarProdutoAsync(int estoque = 20)
    {
        var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);
        produto.RegistrarEntrada(estoque);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();
        return (db, produto);
    }

    private static RegistrarVendaCommand ComandoNovoCliente(
        Guid produtoId, FormaPagamento forma = FormaPagamento.Dinheiro,
        decimal desconto = 0m, int quantidade = 2, decimal valorEntrega = 0m) =>
        new(null, "Maria Souza", "11988887777", "Rua A, 1", forma, desconto,
            [new ItemVendaInput(produtoId, quantidade)], valorEntrega);

    private static async Task<Guid> CriarClienteAsync(
        RevendaApp.Infrastructure.AppDbContext db, string telefone = "11988887777", string nome = "Maria Souza")
    {
        var cliente = new Cliente(nome, telefone, "Rua A, 1");
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return cliente.Id;
    }

    private static RegistrarVendaCommand ComandoClienteExistente(Guid clienteId, Guid produtoId,
        FormaPagamento forma = FormaPagamento.Dinheiro, decimal desconto = 0m, int quantidade = 1,
        decimal valorEntrega = 0m) =>
        new(clienteId, null, null, null, forma, desconto,
            [new ItemVendaInput(produtoId, quantidade)], valorEntrega);

    private static async Task<(RevendaApp.Infrastructure.AppDbContext Db, Produto Produto)> CriarProdutoComVasilhameAsync(int estoque = 20, int vasilhames = 10)
    {
        var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m, controlaVasilhame: true);
        produto.RegistrarEntrada(estoque);
        if (vasilhames > 0)
        {
            produto.RegistrarEntradaVasilhame(vasilhames);
        }
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();
        return (db, produto);
    }

    private static async Task CriarEmprestimoAbertoAsync(
        RevendaApp.Infrastructure.AppDbContext db, Guid clienteId, Guid produtoId, int quantidade, DateTime? data = null)
    {
        db.EmprestimosVasilhames.Add(new EmprestimoVasilhame(clienteId, produtoId, quantidade, data, "Teste"));
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Handle_DeveCriarClienteNovo_QuandoClienteIdNaoInformado()
    {
        var (db, produto) = await CriarProdutoAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            ComandoNovoCliente(produto.Id), CancellationToken.None);

        var cliente = await db.Clientes.FindAsync(result.ClienteId);
        Assert.NotNull(cliente);
        Assert.Equal("Maria Souza", cliente!.Nome);
        Assert.Equal("11988887777", cliente.Telefone);
        Assert.Equal(0m, cliente.SaldoDevedor); // não é fiado
    }

    [Fact]
    public async Task Handle_DeveReutilizarClienteExistente_QuandoClienteIdInformado()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        var result = await handler.Handle(
            ComandoClienteExistente(clienteId, produto.Id), CancellationToken.None);

        Assert.Equal(clienteId, result.ClienteId);
        Assert.Equal(1, db.Clientes.Count());
    }

    [Fact]
    public async Task Handle_DeveBaixarEstoqueECriarMovimentacaoDeSaida()
    {
        var (db, produto) = await CriarProdutoAsync(estoque: 20);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 5), CancellationToken.None);

        var produtoAtualizado = await db.Produtos.FindAsync(produto.Id);
        Assert.Equal(15, produtoAtualizado!.QuantidadeEstoque);

        var movimentacao = Assert.Single(db.MovimentacoesEstoque);
        Assert.Equal(TipoMovimentacaoEstoque.Saida, movimentacao.Tipo);
        Assert.Equal(5, movimentacao.Quantidade);
    }

    [Fact]
    public async Task Handle_DeveCalcularValorTotalELucroTotalCorretamente()
    {
        // Botijão: venda 100, custo 60 -> lucro bruto 40/unidade.
        var (db, produto) = await CriarProdutoAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 3), CancellationToken.None);

        Assert.Equal(300m, result.ValorTotal);
        Assert.Equal(120m, result.LucroTotal);
    }

    [Fact]
    public async Task Handle_DeveAplicarDescontoReduzindoValorTotalELucro()
    {
        var (db, produto) = await CriarProdutoAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            ComandoNovoCliente(produto.Id, desconto: 20m, quantidade: 2), CancellationToken.None);

        Assert.Equal(180m, result.ValorTotal); // 200 - 20
        Assert.Equal(60m, result.LucroTotal);  // 80 lucro bruto - 20 desconto
    }

    [Fact]
    public async Task Handle_DeveUsarPrecoGasDoPovo_QuandoFormaPagamentoForGasDoPovo()
    {
        var (db, produto) = await CriarProdutoAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            ComandoNovoCliente(produto.Id, forma: FormaPagamento.GasDoPovo, quantidade: 1), CancellationToken.None);

        Assert.Equal(80m, result.ValorTotal); // PrecoGasDoPovo em vez de PrecoVenda
    }

    [Fact]
    public async Task Handle_DeveSomarAoSaldoDevedor_QuandoFiado()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        await handler.Handle(
            ComandoClienteExistente(clienteId, produto.Id, forma: FormaPagamento.Fiado), CancellationToken.None);

        var clienteAtualizado = await db.Clientes.FindAsync(clienteId);
        Assert.Equal(100m, clienteAtualizado!.SaldoDevedor);
    }

    [Theory]
    [InlineData(FormaPagamento.Pix)]
    [InlineData(FormaPagamento.Debito)]
    [InlineData(FormaPagamento.Credito)]
    [InlineData(FormaPagamento.Dinheiro)]
    [InlineData(FormaPagamento.GasDoPovo)]
    public async Task Handle_NaoDeveAlterarSaldoDevedor_QuandoFormaNaoForFiado(FormaPagamento forma)
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        await handler.Handle(
            ComandoClienteExistente(clienteId, produto.Id, forma: forma), CancellationToken.None);

        var clienteAtualizado = await db.Clientes.FindAsync(clienteId);
        Assert.Equal(0m, clienteAtualizado!.SaldoDevedor);
    }

    [Theory]
    [InlineData(FormaPagamento.Pix)]
    [InlineData(FormaPagamento.Debito)]
    [InlineData(FormaPagamento.Credito)]
    [InlineData(FormaPagamento.Dinheiro)]
    [InlineData(FormaPagamento.GasDoPovo)]
    public async Task Handle_DeveRegistrarPagamento_QuandoFormaNaoForFiado(FormaPagamento forma)
    {
        // Botijão: venda 100, custo 60 -> ValorTotal 100.
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        var result = await handler.Handle(
            ComandoClienteExistente(clienteId, produto.Id, forma: forma), CancellationToken.None);

        var pagamento = Assert.Single(db.Pagamentos);
        Assert.Equal(clienteId, pagamento.ClienteId);
        Assert.Equal(result.ValorTotal, pagamento.Valor);
        Assert.Equal(forma, pagamento.FormaPagamento);
    }

    [Fact]
    public async Task Handle_DeveRegistrarPagamentoComValorLiquidoDoDesconto_QuandoNaoForFiado()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        var result = await handler.Handle(
            ComandoClienteExistente(clienteId, produto.Id, desconto: 20m, quantidade: 2), CancellationToken.None);

        var pagamento = Assert.Single(db.Pagamentos);
        Assert.Equal(180m, result.ValorTotal); // 200 - 20
        Assert.Equal(180m, pagamento.Valor);
    }

    [Fact]
    public async Task Handle_NaoDeveRegistrarPagamento_QuandoFiado()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        await handler.Handle(
            ComandoClienteExistente(clienteId, produto.Id, forma: FormaPagamento.Fiado), CancellationToken.None);

        Assert.Empty(db.Pagamentos);
    }

    [Fact]
    public async Task Handle_ComValorEntrega_DeveIncluirNoValorTotalEResultado()
    {
        var (db, produto) = await CriarProdutoAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 3, valorEntrega: 15m), CancellationToken.None);

        Assert.Equal(315m, result.ValorTotal); // 300 + 15 de entrega
        Assert.Equal(120m, result.LucroTotal); // entrega não altera o lucro
    }

    [Fact]
    public async Task Handle_ComValorEntrega_Fiado_DeveSomarEntregaAoSaldoDevedor()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        await handler.Handle(
            ComandoClienteExistente(clienteId, produto.Id, forma: FormaPagamento.Fiado, quantidade: 2, valorEntrega: 10m),
            CancellationToken.None);

        var clienteAtualizado = await db.Clientes.FindAsync(clienteId);
        Assert.Equal(210m, clienteAtualizado!.SaldoDevedor); // 200 + 10 de entrega
    }

    [Fact]
    public async Task Handle_ComValorEntrega_NaoFiado_DeveRegistrarPagamentoComValorTotalIncluindoEntrega()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        var result = await handler.Handle(
            ComandoClienteExistente(clienteId, produto.Id, forma: FormaPagamento.Pix, valorEntrega: 5m),
            CancellationToken.None);

        var pagamento = Assert.Single(db.Pagamentos);
        Assert.Equal(105m, result.ValorTotal); // 100 + 5
        Assert.Equal(105m, pagamento.Valor);
    }

    [Fact]
    public async Task Handle_ComValorEntrega_NaoAlteraLucroTotal()
    {
        var (db, produto) = await CriarProdutoAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 1, valorEntrega: 20m), CancellationToken.None);

        // Lucro segue apenas itens (100 - 60 = 40); a entrega não compõe o lucro.
        Assert.Equal(40m, result.LucroTotal);
    }

    [Fact]
    public async Task Handle_DeveLancarExcecao_QuandoProdutoDesabilitado()
    {
        var (db, produto) = await CriarProdutoAsync();
        produto.Desativar();
        await db.SaveChangesAsync();

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await handler.Handle(
                ComandoNovoCliente(produto.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_DeveLancarExcecao_QuandoClienteNaoExiste()
    {
        var (db, produto) = await CriarProdutoAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await handler.Handle(
                ComandoClienteExistente(Guid.NewGuid(), produto.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_DeveAgregarItensDoMesmoProdutoEmUmaLinhaNoHistorico()
    {
        var (db, produto) = await CriarProdutoAsync(estoque: 20);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Dois itens do mesmo produto (2 + 1) -> uma única linha no histórico (soma 3),
        // mas a MovimentacaoEstoque mantém uma linha por item (2 movimentações).
        var clienteId = await CriarClienteAsync(db);
        await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 2), new ItemVendaInput(produto.Id, 1)]),
            CancellationToken.None);

        var historico = Assert.Single(db.HistoricosEstoque);
        Assert.Equal(TipoHistoricoEstoque.Venda, historico.Tipo);
        Assert.Equal(3, historico.Quantidade);
        Assert.Equal("Venda de 3 produtos", historico.Descricao);
        Assert.Equal(2, db.MovimentacoesEstoque.Count());
    }

    [Fact]
    public async Task Handle_DeveCriarUmaLinhaPorProduto_QuandoProdutosDiferentes()
    {
        var (db, produto1) = await CriarProdutoAsync(estoque: 20);
        var produto2 = new Produto("Água 20L", TipoProduto.Agua, 20m, 10m, 15m);
        produto2.RegistrarEntrada(20);
        db.Produtos.Add(produto2);
        await db.SaveChangesAsync();

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Nova venda com 2 produtos diferentes.
        var clienteId = await CriarClienteAsync(db);
        await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto1.Id, 2), new ItemVendaInput(produto2.Id, 5)]),
            CancellationToken.None);

        var historicos = db.HistoricosEstoque.ToList();
        Assert.Equal(2, historicos.Count);
        Assert.Equal(2, historicos.Single(h => h.ProdutoId == produto1.Id).Quantidade);
        Assert.Equal(5, historicos.Single(h => h.ProdutoId == produto2.Id).Quantidade);
    }

    [Fact]
    public async Task Handle_DeveUsarSingular_QuandoVendeUmProduto()
    {
        var (db, produto) = await CriarProdutoAsync(estoque: 20);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 1), CancellationToken.None);

        var historico = Assert.Single(db.HistoricosEstoque);
        Assert.Equal("Venda de 1 produto", historico.Descricao);
    }

    [Fact]
    public async Task Handle_DeveRegistrarVendedor_QuandoAutenticado()
    {
        var (db, produto) = await CriarProdutoAsync(estoque: 20);
        var user = new ApplicationUser { Email = "maria@teste.com", UserName = "maria@teste.com" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano(), new FakeAuthenticationStateProvider("maria@teste.com"));

        var result = await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 1), CancellationToken.None);

        var venda = await db.Vendas.FindAsync(result.VendaId);
        Assert.Equal(user.Id, venda!.VendedorId);
        Assert.Equal("maria@teste.com", db.HistoricosEstoque.Single().Usuario);
    }

    [Fact]
    public async Task Handle_DeveDeixarVendedorNulo_QuandoDeslogado()
    {
        var (db, produto) = await CriarProdutoAsync(estoque: 20);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 1), CancellationToken.None);

        var venda = await db.Vendas.FindAsync(result.VendaId);
        Assert.Null(venda!.VendedorId);
        Assert.Equal("sistema", db.HistoricosEstoque.Single().Usuario);
    }

    // --- Preço personalizado por cliente (acordo produto+cliente) ---

    [Fact]
    public async Task Handle_ComPrecoPersonalizado_DeveCriarAcordoENoItemUsarEsseValor()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Restaurante A: gás a 90 (padrão 100) -> preço personalizado.
        var result = await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 2, PrecoUnitario: 90m)]),
            CancellationToken.None);

        Assert.Equal(180m, result.ValorTotal); // 90 * 2

        var acordo = Assert.Single(db.PrecosPersonalizadosClientes);
        Assert.Equal(clienteId, acordo.ClienteId);
        Assert.Equal(produto.Id, acordo.ProdutoId);
        Assert.Equal(90m, acordo.Preco);

        var item = db.ItensVenda.Single();
        Assert.Equal(90m, item.PrecoUnitario);
    }

    [Fact]
    public async Task Handle_ComPrecoPersonalizado_DeveAtualizarAcordoExistente()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);
        db.PrecosPersonalizadosClientes.Add(new PrecoPersonalizadoCliente(clienteId, produto.Id, 90m));
        await db.SaveChangesAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Nova negociação: 85.
        await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 1, PrecoUnitario: 85m)]),
            CancellationToken.None);

        var acordo = Assert.Single(db.PrecosPersonalizadosClientes);
        Assert.Equal(85m, acordo.Preco);
        Assert.Equal(85m, db.ItensVenda.Single().PrecoUnitario);
    }

    [Fact]
    public async Task Handle_ComPrecoNoPadrao_DeveRemoverAcordoExistente()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);
        db.PrecosPersonalizadosClientes.Add(new PrecoPersonalizadoCliente(clienteId, produto.Id, 90m));
        await db.SaveChangesAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Operador devolveu ao preço padrão (100) -> remove o acordo.
        await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 1, PrecoUnitario: 100m)]),
            CancellationToken.None);

        Assert.Empty(db.PrecosPersonalizadosClientes);
    }

    [Fact]
    public async Task Handle_ComPrecoOmitido_DeveUsarPrecoPadrao_eNaoCriarAcordo()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Sem PrecoUnitario: comportamento atual, usa o preço padrão e não cria acordo.
        var result = await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 1)]),
            CancellationToken.None);

        Assert.Equal(100m, result.ValorTotal);
        Assert.Empty(db.PrecosPersonalizadosClientes);
    }

    [Fact]
    public async Task Handle_GasDoPovo_ComPrecoPersonalizado_DeveUsarPrecoPadraoENaoCriarAcordo()
    {
        var (db, produto) = await CriarProdutoAsync();
        var clienteId = await CriarClienteAsync(db);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Forma Gás do Povo: o preço personalizado NÃO se aplica (usa PrecoGasDoPovo 80).
        var result = await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.GasDoPovo, 0m,
                [new ItemVendaInput(produto.Id, 1, PrecoUnitario: 90m)]),
            CancellationToken.None);

        Assert.Equal(80m, result.ValorTotal);
        Assert.Empty(db.PrecosPersonalizadosClientes);
    }

    // ===== Troca vs Empréstimo de vasilhame =====

    [Fact]
    public async Task Handle_ItemTroca_DeveBaixarEstoque_E_DevolverVazioAoDisponivel_QuandoProdutoControlaVasilhame()
    {
        var (db, produto) = await CriarProdutoComVasilhameAsync(estoque: 20, vasilhames: 10);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Troca (EhEmprestimo default false): entrega o cheio e o vazio volta ao depósito.
        await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 5),
            CancellationToken.None);

        var produtoAtualizado = await db.Produtos.FindAsync(produto.Id);
        Assert.Equal(15, produtoAtualizado!.QuantidadeEstoque);   // 20 − 5
        Assert.Equal(15, produtoAtualizado.QuantidadeVasilhames); // 10 + 5
        Assert.Equal(0, produtoAtualizado.QuantidadeVasilhamesEmprestados);
        Assert.Contains(db.HistoricosEstoque, h => h.Tipo == TipoHistoricoEstoque.Vasilhame && h.Quantidade == 5);
    }

    [Fact]
    public async Task Handle_ItemTroca_SemVaziosNoDeposito_DeveVender_NaoExigirVasilhamePrevio()
    {
        // Produto novo com controle de vasilhame, estoque cheio 40 mas ZERO vazios no depósito
        // (a compra ainda não foi feita). Na troca o cliente devolve o vazio NO ATO — não precisa
        // existir disponível antes. A venda deve prosseguir e o vazio entrar no depósito.
        var (db, produto) = await CriarProdutoComVasilhameAsync(estoque: 40, vasilhames: 0);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 5),
            CancellationToken.None);

        var produtoAtualizado = await db.Produtos.FindAsync(produto.Id);
        Assert.Equal(35, produtoAtualizado!.QuantidadeEstoque);      // 40 − 5
        Assert.Equal(5, produtoAtualizado.QuantidadeVasilhames);     // 0 + 5 (vazio devolvido na troca)
        Assert.Equal(0, produtoAtualizado.QuantidadeVasilhamesEmprestados);
    }

    [Fact]
    public async Task Handle_ItemEmprestimo_DeveBaixarEstoqueAdicionarEmprestadosECriarEmprestimoVasilhame_ComDataAtual()
    {
        var (db, produto) = await CriarProdutoComVasilhameAsync(estoque: 20, vasilhames: 10);
        var clienteId = await CriarClienteAsync(db);
        var antes = DateTime.UtcNow.AddSeconds(-10);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 5, EhEmprestimo: true)]),
            CancellationToken.None);
        var depois = DateTime.UtcNow.AddSeconds(10);

        var produtoAtualizado = await db.Produtos.FindAsync(produto.Id);
        Assert.Equal(15, produtoAtualizado!.QuantidadeEstoque);           // 20 − 5
        Assert.Equal(10, produtoAtualizado.QuantidadeVasilhames);         // inalterado (não é troca)
        Assert.Equal(5, produtoAtualizado.QuantidadeVasilhamesEmprestados); // 0 + 5

        var emprestimo = Assert.Single(db.EmprestimosVasilhames);
        Assert.Equal(clienteId, emprestimo.ClienteId);
        Assert.Equal(produto.Id, emprestimo.ProdutoId);
        Assert.Equal(5, emprestimo.Quantidade);
        Assert.InRange(emprestimo.Data, antes, depois); // Data = agora (dataHora omitida)
        Assert.Null(emprestimo.DevolvidoEm);            // aberto

        // O item da venda fica marcado como empréstimo.
        var item = Assert.Single(db.ItensVenda);
        Assert.True(item.EhEmprestimo);

        Assert.Contains(db.HistoricosEstoque, h => h.Tipo == TipoHistoricoEstoque.EmprestimoVasilhame && h.Quantidade == 5);
    }

    [Fact]
    public async Task Handle_ItemEmprestimo_DevePassar_QuandoEstoqueMenorQueQuantidadeMasEmprestadosDoClienteCobrem()
    {
        // Estoque cheio 2, mas o cliente já tem 5 vasilhames emprestados em aberto.
        var (db, produto) = await CriarProdutoComVasilhameAsync(estoque: 2, vasilhames: 30);
        var clienteId = await CriarClienteAsync(db);
        produto.RegistrarEmprestimoVasilhame(5); // contador operacional reflete os 5 com o cliente
        await CriarEmprestimoAbertoAsync(db, clienteId, produto.Id, 5);
        await db.SaveChangesAsync();

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Empréstimo de 4 com Estoque 2: o déficit (2) é coberto pelos 5 já emprestados ao cliente.
        var result = await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 4, EhEmprestimo: true)]),
            CancellationToken.None);

        var produtoAtualizado = await db.Produtos.FindAsync(produto.Id);
        Assert.Equal(-2, produtoAtualizado!.QuantidadeEstoque);              // 2 − 4 (déficit coberto)
        Assert.Equal(9, produtoAtualizado.QuantidadeVasilhamesEmprestados);  // 5 + 4
        Assert.Equal(2, db.EmprestimosVasilhames.Count());                   // 1 aberto anterior + 1 novo
        Assert.Equal(4, db.EmprestimosVasilhames.OrderBy(e => e.Data).Last().Quantidade);
    }

    [Fact]
    public async Task Handle_ItemTroca_VaziosInsuficientes_DeveVenderEDevolverVazioNoAto()
    {
        // Na troca o cliente devolve o vazio NO ATO — não precisa existir no depósito antes.
        // Mesmo com menos vazios que a quantidade, a venda prossegue e o vazio recebido entra.
        var (db, produto) = await CriarProdutoComVasilhameAsync(estoque: 20, vasilhames: 2);
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        await handler.Handle(
            ComandoNovoCliente(produto.Id, quantidade: 3),
            CancellationToken.None);

        var produtoAtualizado = await db.Produtos.FindAsync(produto.Id);
        Assert.Equal(17, produtoAtualizado!.QuantidadeEstoque);  // 20 − 3
        Assert.Equal(5, produtoAtualizado.QuantidadeVasilhames); // 2 + 3 (vazios devolvidos na troca)
        Assert.Equal(0, produtoAtualizado.QuantidadeVasilhamesEmprestados);
    }

    [Fact]
    public async Task Handle_ItemEmprestimo_QuandoProdutoNaoControlaVasilhame_TrataComoTrocaSemCriarEmprestimo()
    {
        var (db, produto) = await CriarProdutoAsync(estoque: 20); // sem controle de vasilhame
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        // Empréstimo indevido (o Validator impede em fluxo real): defensivamente age como troca.
        await handler.Handle(
            new RegistrarVendaCommand(null, "Maria Souza", "11988887777", "Rua A, 1", FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 5, EhEmprestimo: true)]),
            CancellationToken.None);

        var produtoAtualizado = await db.Produtos.FindAsync(produto.Id);
        Assert.Equal(15, produtoAtualizado!.QuantidadeEstoque); // 20 − 5
        Assert.Empty(db.EmprestimosVasilhames);
    }

    [Fact]
    public async Task Handle_ProdutoComAvisarRecompra_DeveCriarRecorrencia()
    {
        var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11999999999", "Rua A, 10");
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m, 5,
            avisarRecompra: true, diasPadraoRecompra: 45);
        produto.RegistrarEntrada(10);
        db.Clientes.Add(cliente);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        await handler.Handle(new RegistrarVendaCommand(
            cliente.Id, null, null, null, FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produto.Id, 2)]), CancellationToken.None);

        var rec = Assert.Single(db.RecorrenciasCompra);
        Assert.Equal(cliente.Id, rec.ClienteId);
        Assert.Equal(produto.Id, rec.ProdutoId);
        Assert.Equal(45m, rec.IntervaloMedioDias);
        Assert.Equal(1, rec.QuantidadeCompras);
    }

    [Fact]
    public async Task Handle_ProdutoSemAvisarRecompra_DeveIgnorarRecorrencia()
    {
        var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11999999999", "Rua A, 10");
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m, 5);
        produto.RegistrarEntrada(10);
        db.Clientes.Add(cliente);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();

        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());
        await handler.Handle(new RegistrarVendaCommand(
            cliente.Id, null, null, null, FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produto.Id, 2)]), CancellationToken.None);

        Assert.Empty(db.RecorrenciasCompra);
    }

    [Fact]
    public async Task Venda_grava_o_funcionario_informado()
    {
        var (db, produto) = await CriarProdutoAsync();
        using var _ = db;
        var clienteId = await CriarClienteAsync(db);
        var funcionario = new Funcionario("Ana", "Atendente");
        db.Funcionarios.Add(funcionario);
        await db.SaveChangesAsync();
        var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto(), new AssinaturaContextFakePlano());

        var result = await handler.Handle(
            new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
                [new ItemVendaInput(produto.Id, 1)], FuncionarioId: funcionario.Id),
            CancellationToken.None);

        var venda = await db.Vendas.SingleAsync(v => v.Id == result.VendaId);
        Assert.Equal(funcionario.Id, venda.FuncionarioId);
    }
}