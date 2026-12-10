using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Vendas.NovaVenda;

namespace RevendaApp.UnitTests.Features.Vendas;

public class RegistrarVendaCommandValidatorTests
{
    private static async Task<RevendaApp.Infrastructure.AppDbContext> CriarDbComProdutoAsync(int estoque = 10)
    {
        var db = InMemoryDbContextFactory.Create();
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);
        produto.RegistrarEntrada(estoque);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();
        return db;
    }

    private static async Task<RevendaApp.Infrastructure.AppDbContext> CriarDbComProdutoVasilhameAsync(int estoque = 10, int vasilhames = 10)
    {
        var db = InMemoryDbContextFactory.Create();
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m, controlaVasilhame: true);
        produto.RegistrarEntrada(estoque);
        produto.RegistrarEntradaVasilhame(vasilhames);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task Validate_DeveSerValido_QuandoClienteExistenteEItensValidos()
    {
        using var db = await CriarDbComProdutoAsync();
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();

        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(cliente.Id, null, null, null, FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 2)]);

        var result = await validator.ValidateAsync(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveExigirCamposDoNovoCliente_QuandoClienteIdNaoInformado()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, null, null, null, FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerValido_QuandoClienteNovoComTodosCampos()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "Novo Cliente", "11999998888", "Rua Nova, 10",
            FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveExigirNome_QuandoClienteNovo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        // Sem nome (mas com telefone/endereço).
        var command = new RegistrarVendaCommand(null, null, "11999998888", "Rua Nova, 10",
            FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegistrarVendaCommand.NomeClienteNovo));
    }

    [Fact]
    public async Task Validate_DeveExigirTelefone_QuandoClienteNovo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        // Sem telefone (mas com nome/endereço).
        var command = new RegistrarVendaCommand(null, "Novo Cliente", null, "Rua Nova, 10",
            FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegistrarVendaCommand.TelefoneClienteNovo));
    }

    [Fact]
    public async Task Validate_DeveExigirEndereco_QuandoClienteNovo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        // Sem endereço (mas com nome/telefone).
        var command = new RegistrarVendaCommand(null, "Novo Cliente", "11999998888", null,
            FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegistrarVendaCommand.EnderecoClienteNovo));
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoClienteIdNaoExiste()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(Guid.NewGuid(), null, null, null, FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoSemItens()
    {
        using var db = await CriarDbComProdutoAsync();
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m, []);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoQuantidadeNaoPositiva()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 0)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    // ===== Empréstimo de vasilhame (estoque + emprestados do cliente) =====

    [Fact]
    public async Task Validate_DeveSerValido_QuandoEmprestimoCobertoPeloEstoqueMaisEmprestadosDoCliente()
    {
        // Estoque 10; cliente já tem 5 emprestados em aberto; empréstimo de 12 → 10 + 5 = 15 ≥ 12 → válido.
        using var db = await CriarDbComProdutoVasilhameAsync(estoque: 10, vasilhames: 10);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        var produtoId = db.Produtos.First().Id;
        db.EmprestimosVasilhames.Add(new EmprestimoVasilhame(cliente.Id, produtoId, 5));
        await db.SaveChangesAsync();
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(cliente.Id, null, null, null, FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 12, EhEmprestimo: true)]);

        var result = await validator.ValidateAsync(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoEmprestimoExcedeEstoqueMaisEmprestadosDoCliente()
    {
        // Estoque 10; cliente tem 5 emprestados; empréstimo de 16 → 10 + 5 = 15 < 16 → inválido.
        using var db = await CriarDbComProdutoVasilhameAsync(estoque: 10, vasilhames: 10);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        var produtoId = db.Produtos.First().Id;
        db.EmprestimosVasilhames.Add(new EmprestimoVasilhame(cliente.Id, produtoId, 5));
        await db.SaveChangesAsync();
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(cliente.Id, null, null, null, FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 16, EhEmprestimo: true)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerValido_QuandoTrocaCobertaPelaRegraAtualDeEstoque_EmProdutoComVasilhame()
    {
        // Troca (EhEmprestimo false) num produto com controle: vale a regra atual Estoque >= Qtd, sem considerar clientes.
        using var db = await CriarDbComProdutoVasilhameAsync(estoque: 10, vasilhames: 10);
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 10)]);

        var result = await validator.ValidateAsync(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoEmprestimoEmProdutoSemControleDeVasilhame()
    {
        // Produto sem controle de vasilhame não pode ter item de empréstimo (o checkbox nem aparece).
        using var db = await CriarDbComProdutoAsync(estoque: 10);
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1, EhEmprestimo: true)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerValido_QuandoEmprestimoDeClienteNovoDentroDoEstoque()
    {
        // Cliente novo (cadastro inline, ClienteId null) não tem Emprestados em aberto:
        // o teto é apenas o Estoque (2), e o empréstimo de 1 está dentro dele.
        using var db = await CriarDbComProdutoVasilhameAsync(estoque: 2, vasilhames: 10);
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1, EhEmprestimo: true)]);

        var result = await validator.ValidateAsync(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoEmprestimoDeClienteNovoExcedeEstoque()
    {
        // Cliente novo não tem Emprestados: empréstimo acima do Estoque (2) deve falhar,
        // mesmo que um cliente com histórico pudesse "pegar emprestado" o que já está com ele.
        using var db = await CriarDbComProdutoVasilhameAsync(estoque: 2, vasilhames: 10);
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 3, EhEmprestimo: true)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoDescontoNegativo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, -10m,
            [new ItemVendaInput(produtoId, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoEstoqueInsuficiente()
    {
        using var db = await CriarDbComProdutoAsync(estoque: 2);
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 5)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoProdutoNaoExiste()
    {
        using var db = await CriarDbComProdutoAsync();
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(Guid.NewGuid(), 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoItemUsaProdutoDesabilitado()
    {
        using var db = await CriarDbComProdutoAsync();
        // Produto com estoque suficiente, mas desabilitado (não pode ser vendido).
        var produto = db.Produtos.First();
        produto.Desativar();
        await db.SaveChangesAsync();

        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produto.Id, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoValorEntregaNegativo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1)], ValorEntrega: -5m);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegistrarVendaCommand.ValorEntrega));
    }

    [Fact]
    public async Task Validate_DeveSerValido_QuandoValorEntregaZeroOuPositivo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1)], ValorEntrega: 10m);

        var result = await validator.ValidateAsync(command);

        Assert.True(result.IsValid);
    }

    // --- Preço personalizado por cliente ---

    [Fact]
    public async Task Validate_DeveSerValido_QuandoPrecoUnitarioOmitido()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1)]);

        var result = await validator.ValidateAsync(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerValido_QuandoPrecoUnitarioPositivo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1, PrecoUnitario: 50m)]);

        var result = await validator.ValidateAsync(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_DeveSerInvalido_QuandoPrecoUnitarioZeroOuNegativo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);

        var command = new RegistrarVendaCommand(null, "X", "11988887777", "Y", FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produtoId, 1, PrecoUnitario: 0m)]);

        var result = await validator.ValidateAsync(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Itens[0].PrecoUnitario");
    }

    [Fact]
    public async Task Venda_exige_funcionario_quando_a_empresa_tem_funcionario_ativo()
    {
        using var db = await CriarDbComProdutoAsync();
        db.Funcionarios.Add(new Funcionario("Ana", "Atendente"));
        await db.SaveChangesAsync();

        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);
        var command = new RegistrarVendaCommand(null, "Novo", "11999998888", "Rua 1",
            FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)]);

        var resultado = await validator.ValidateAsync(command);

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, e => e.ErrorMessage.Contains("funcionário"));
    }

    [Fact]
    public async Task Venda_aceita_sem_funcionario_quando_nao_ha_funcionario_ativo()
    {
        using var db = await CriarDbComProdutoAsync();
        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);
        var command = new RegistrarVendaCommand(null, "Novo", "11999998888", "Rua 1",
            FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)]);

        var resultado = await validator.ValidateAsync(command);

        Assert.True(resultado.IsValid);
    }

    [Fact]
    public async Task Venda_recusa_funcionario_inativo()
    {
        using var db = await CriarDbComProdutoAsync();
        var f = new Funcionario("Ana", "Atendente");
        f.Desativar();
        db.Funcionarios.Add(f);
        await db.SaveChangesAsync();

        var produtoId = db.Produtos.First().Id;
        var validator = new RegistrarVendaCommandValidator(db);
        var command = new RegistrarVendaCommand(null, "Novo", "11999998888", "Rua 1",
            FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)], FuncionarioId: f.Id);

        var resultado = await validator.ValidateAsync(command);

        Assert.False(resultado.IsValid);
    }
}