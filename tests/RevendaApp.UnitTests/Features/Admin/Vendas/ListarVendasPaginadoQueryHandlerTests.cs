using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common;
using RevendaApp.Web.Features.Admin.Vendas;

namespace RevendaApp.UnitTests.Features.Admin.Vendas;

/// <summary>
/// Listagem administrativa de vendas (Configurações → Vendas) é paginada no servidor: a tela não
/// pode materializar o histórico inteiro para descobrir o total nem para desenhar uma página.
/// </summary>
public class ListarVendasPaginadoQueryHandlerTests
{
    private static async Task<Guid> SemearAsync(
        RevendaApp.Infrastructure.AppDbContext db,
        string clienteNome,
        string telefone,
        FormaPagamento forma,
        DateTime dataHora,
        int quantidade = 1,
        bool excluida = false)
    {
        var cliente = db.Clientes.Local.FirstOrDefault(c => c.Telefone == telefone)
            ?? new Cliente(clienteNome, telefone, "Rua A, 1");

        if (!db.Clientes.Local.Contains(cliente))
        {
            db.Clientes.Add(cliente);
        }

        var produto = db.Produtos.Local.FirstOrDefault()
            ?? new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);

        if (!db.Produtos.Local.Contains(produto))
        {
            db.Produtos.Add(produto);
        }

        var venda = new Venda(cliente.Id, forma, dataHora);
        venda.AdicionarItem(produto.Id, quantidade, precoUnitario: 100m, precoCustoUnitario: 60m);

        if (excluida)
        {
            venda.Excluir();
        }

        db.Vendas.Add(venda);
        await db.SaveChangesAsync();
        return venda.Id;
    }

    private static Task<Guid> SemearAsync(
        RevendaApp.Infrastructure.AppDbContext db,
        FormaPagamento forma,
        int diasAtras,
        int quantidade = 1,
        bool excluida = false)
        => SemearAsync(db, "Maria Souza", "11988887777", forma, DateTime.UtcNow.AddDays(-diasAtras), quantidade, excluida);

    [Fact]
    public async Task Handle_DeveDevolverSomenteAPaginaComOTotalDeTodasAsNaoExcluidas()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        await SemearAsync(db, FormaPagamento.Dinheiro, diasAtras: 1);
        await SemearAsync(db, FormaPagamento.Pix, diasAtras: 2);
        await SemearAsync(db, FormaPagamento.Credito, diasAtras: 3);
        await SemearAsync(db, FormaPagamento.Debito, diasAtras: 4);
        await SemearAsync(db, FormaPagamento.Dinheiro, diasAtras: 5);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());

        var pagina2 = await handler.Handle(
            new ListarVendasPaginadoQuery(Pagina: 2, TamanhoPagina: 2), CancellationToken.None);

        Assert.Equal(5, pagina2.Total);
        Assert.Equal(3, pagina2.TotalPaginas);
        Assert.Equal(2, pagina2.Itens.Count);
    }

    [Fact]
    public async Task Handle_DeveOrdenarPelaDataMaisRecentePrimeiro()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var antiga = await SemearAsync(db, FormaPagamento.Dinheiro, diasAtras: 10);
        var recente = await SemearAsync(db, FormaPagamento.Pix, diasAtras: 1);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(new ListarVendasPaginadoQuery(), CancellationToken.None);

        Assert.Equal(2, resultado.Total);
        Assert.Equal(recente, resultado.Itens[0].Id);
        Assert.Equal(antiga, resultado.Itens[1].Id);
    }

    [Fact]
    public async Task Handle_DeveExcluirVendasExcluidasLogicamenteDoTotalEDosItens()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var ativa = await SemearAsync(db, FormaPagamento.Dinheiro, diasAtras: 1);
        await SemearAsync(db, FormaPagamento.Fiado, diasAtras: 2, excluida: true);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(new ListarVendasPaginadoQuery(), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Equal(ativa, Assert.Single(resultado.Itens).Id);
    }

    [Fact]
    public async Task Handle_DeveCalcularValorLucroEQuantidadeDeItensSemCarregarOsItens()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        await SemearAsync(db, FormaPagamento.Dinheiro, diasAtras: 1, quantidade: 3);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var item = Assert.Single((await handler.Handle(new ListarVendasPaginadoQuery(), CancellationToken.None)).Itens);

        // 3 × R$100,00 de venda e 3 × (100 − 60) de lucro.
        Assert.Equal(300m, item.ValorTotal);
        Assert.Equal(120m, item.LucroTotal);
        Assert.Equal(3, item.QuantidadeItens);
    }

    [Fact]
    public async Task Handle_DeveDescontarOValorDeEntregaERatearODescontoNoValorELucro()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);
        db.Clientes.Add(cliente);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();

        var venda = new Venda(cliente.Id, FormaPagamento.Dinheiro);
        venda.AdicionarItem(produto.Id, 2, precoUnitario: 100m, precoCustoUnitario: 60m);
        venda.AplicarDesconto(20m);
        venda.DefinirValorEntrega(15m);
        db.Vendas.Add(venda);
        await db.SaveChangesAsync();

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var item = Assert.Single((await handler.Handle(new ListarVendasPaginadoQuery(), CancellationToken.None)).Itens);

        // ValorTotal = 200 − 20 + 15; Lucro = (100 − 60) × 2 − 20 (desconto rateado nos itens).
        Assert.Equal(195m, item.ValorTotal);
        Assert.Equal(60m, item.LucroTotal);
        Assert.Equal(20m, item.Desconto);
        Assert.Equal(15m, item.ValorEntrega);
    }

    [Fact]
    public async Task Handle_DeveRetornarVazioComTotalPreservado_QuandoPaginaForaDoLimite()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        await SemearAsync(db, FormaPagamento.Dinheiro, diasAtras: 1);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(Pagina: 99, TamanhoPagina: 20), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Empty(resultado.Itens);
    }

    [Fact]
    public async Task Handle_DeveFiltrarPorFormaDePagamento()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var fiado = await SemearAsync(db, FormaPagamento.Fiado, diasAtras: 1);
        await SemearAsync(db, FormaPagamento.Pix, diasAtras: 2);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(FormaPagamento: FormaPagamento.Fiado), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Equal(fiado, Assert.Single(resultado.Itens).Id);
    }

    [Fact]
    public async Task Handle_DeveFiltrarPorStatus()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var pago = await SemearAsync(db, FormaPagamento.Pix, diasAtras: 1);
        await SemearAsync(db, FormaPagamento.Fiado, diasAtras: 2);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(Status: VendaStatus.Pago), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Equal(pago, Assert.Single(resultado.Itens).Id);
    }

    [Fact]
    public async Task Handle_DeveFiltrarPeriodoIncluindoODiaInteiroDeAte()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        // Datas em UTC correspondentes a dias civis distintos de Brasília (UTC−3).
        var primeiroDia = new DateTime(2026, 3, 10, 2, 0, 0, DateTimeKind.Utc);  // 09/03 23:00 BRT
        var ultimoDia = new DateTime(2026, 3, 10, 23, 0, 0, DateTimeKind.Utc);   // 10/03 20:00 BRT
        var foraDoPeriodo = new DateTime(2026, 3, 12, 12, 0, 0, DateTimeKind.Utc);

        var dentro1 = await SemearAsync(db, "Maria Souza", "11988887777", FormaPagamento.Pix, primeiroDia);
        var dentro2 = await SemearAsync(db, "João Silva", "11999998888", FormaPagamento.Pix, ultimoDia);
        await SemearAsync(db, "Carla Dias", "11944444444", FormaPagamento.Pix, foraDoPeriodo);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(
                PeriodoDe: new DateTime(2026, 3, 9),
                PeriodoAte: new DateTime(2026, 3, 10)),
            CancellationToken.None);

        Assert.Equal(2, resultado.Total);
        Assert.Equal([dentro2, dentro1], resultado.Itens.Select(i => i.Id).ToArray());
    }

    [Fact]
    public async Task Handle_DeveFiltrarPorPeriodoDeApenasUmDia()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var alvo = new DateTime(2026, 3, 10, 15, 0, 0, DateTimeKind.Utc);
        var diaAnterior = new DateTime(2026, 3, 9, 15, 0, 0, DateTimeKind.Utc);

        var dentro = await SemearAsync(db, "Maria Souza", "11988887777", FormaPagamento.Pix, alvo);
        await SemearAsync(db, "João Silva", "11999998888", FormaPagamento.Pix, diaAnterior);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(
                PeriodoDe: new DateTime(2026, 3, 10),
                PeriodoAte: new DateTime(2026, 3, 10)),
            CancellationToken.None);

        Assert.Equal(dentro, Assert.Single(resultado.Itens).Id);
    }

    [Fact]
    public async Task Handle_TermoDeClienteNulo_DeveRetornarTodasSemQuebrar()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        await SemearAsync(db, "Maria Souza", "11988887777", FormaPagamento.Pix, DateTime.UtcNow.AddDays(-1));
        await SemearAsync(db, "João Silva", "11999998888", FormaPagamento.Pix, DateTime.UtcNow.AddDays(-2));

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(TermoCliente: "   "), CancellationToken.None);

        Assert.Equal(2, resultado.Total);
    }

    [Fact]
    public async Task Handle_DeveFiltrarPorCliente()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        var outro = new Cliente("João Silva", "11999998888", "Rua B, 2");
        db.Clientes.AddRange(cliente, outro);
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();

        var daMaria = new Venda(cliente.Id, FormaPagamento.Pix, DateTime.UtcNow.AddDays(-1));
        daMaria.AdicionarItem(produto.Id, 1, 100m, 60m);
        var doJoao = new Venda(outro.Id, FormaPagamento.Pix, DateTime.UtcNow.AddDays(-2));
        doJoao.AdicionarItem(produto.Id, 1, 100m, 60m);
        db.Vendas.AddRange(daMaria, doJoao);
        await db.SaveChangesAsync();

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(ClienteId: cliente.Id), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Equal(daMaria.Id, Assert.Single(resultado.Itens).Id);
    }

    [Fact]
    public async Task Handle_DeveFiltrarPorFuncionario()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria Souza", "11988887777", "Rua A, 1");
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 80m);
        var ana = new Funcionario("Ana", "Atendente");
        db.Clientes.Add(cliente);
        db.Produtos.Add(produto);
        db.Funcionarios.Add(ana);
        await db.SaveChangesAsync();

        var daAna = new Venda(cliente.Id, FormaPagamento.Pix, DateTime.UtcNow.AddDays(-1));
        daAna.AdicionarItem(produto.Id, 1, 100m, 60m);
        daAna.DefinirFuncionario(ana.Id);
        var semFuncionario = new Venda(cliente.Id, FormaPagamento.Pix, DateTime.UtcNow.AddDays(-2));
        semFuncionario.AdicionarItem(produto.Id, 1, 100m, 60m);
        db.Vendas.AddRange(daAna, semFuncionario);
        await db.SaveChangesAsync();

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(FuncionarioId: ana.Id), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Equal(daAna.Id, Assert.Single(resultado.Itens).Id);
    }

    [Fact]
    public async Task Handle_DeveClamparPaginaETamanhoInvalidos()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        await SemearAsync(db, FormaPagamento.Dinheiro, diasAtras: 1);

        var handler = new ListarVendasPaginadoQueryHandler(db, TenantTeste.Contexto());

        // Página 0 vira 1; tamanho 0 vira 1 (clamp), então a página traz 1 item de 1.
        var resultado = await handler.Handle(
            new ListarVendasPaginadoQuery(Pagina: 0, TamanhoPagina: 0), CancellationToken.None);

        Assert.Equal(1, resultado.Total);
        Assert.Single(resultado.Itens);
    }
}