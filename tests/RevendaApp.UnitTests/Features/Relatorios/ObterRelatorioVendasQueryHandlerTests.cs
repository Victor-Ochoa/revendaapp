using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common.Relatorios;
using RevendaApp.Web.Features.Relatorios.Vendas;

namespace RevendaApp.UnitTests.Features.Relatorios;

public class ObterRelatorioVendasQueryHandlerTests
{
    private static readonly PeriodoRelatorio Novembro2026 =
        new(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

    private static async Task<(RevendaApp.Infrastructure.AppDbContext Db, Cliente Cliente, Produto Produto)>
        CriarBaseAsync()
    {
        var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var cliente = new Cliente("Maria", "11988887777", "Rua A, 1");
        db.Clientes.Add(cliente);
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 5);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();
        return (db, cliente, produto);
    }

    private static Venda NovaVenda(Cliente cliente, Produto produto, FormaPagamento forma, decimal valor, DateTime dataHora)
    {
        var venda = new Venda(cliente.Id, forma, dataHora);
        venda.AdicionarItem(produto.Id, 1, valor, 60m);
        return venda;
    }

    [Fact]
    public async Task Vendas_agrupa_por_dia_de_brasilia()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        // 02/11 02:00 UTC = 01/11 23:00 BRT → conta no dia 1.
        db.Vendas.Add(NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
            new DateTime(2026, 11, 2, 2, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        Assert.Equal(1, resultado.PorDia.Single(d => d.Dia == new DateOnly(2026, 11, 1)).Quantidade);
    }

    [Fact]
    public async Task Vendas_agrupa_por_funcionario_e_soma_o_nao_informado()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var ana = new Funcionario("Ana", "Atendente");
        db.Funcionarios.Add(ana);
        var comFuncionario = NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        comFuncionario.DefinirFuncionario(ana.Id);
        db.Vendas.Add(comFuncionario);
        db.Vendas.Add(NovaVenda(cliente, produto, FormaPagamento.Pix, 50m,
            new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        Assert.Equal(100m, resultado.PorFuncionario.Single(x => x.FuncionarioId == ana.Id).Faturamento);
        Assert.Equal(50m, resultado.PorFuncionario.Single(x => x.FuncionarioId is null).Faturamento);
        Assert.Equal("Não informado", resultado.PorFuncionario.Single(x => x.FuncionarioId is null).Nome);
        Assert.Equal(resultado.FaturamentoTotal, resultado.PorFuncionario.Sum(x => x.Faturamento));
    }

    [Fact]
    public async Task Funcionario_inativo_com_venda_no_periodo_aparece_no_relatorio()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var ana = new Funcionario("Ana", "Atendente");
        ana.Desativar();
        db.Funcionarios.Add(ana);
        var venda = NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        venda.DefinirFuncionario(ana.Id);
        db.Vendas.Add(venda);
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        var linha = Assert.Single(resultado.PorFuncionario);
        Assert.Equal("Ana", linha.Nome);
        Assert.Equal(100m, linha.Faturamento);
    }

    [Fact]
    public async Task Filtro_por_funcionario_afeta_todos_os_agregados()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var ana = new Funcionario("Ana", "Atendente");
        db.Funcionarios.Add(ana);
        var v1 = NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        v1.DefinirFuncionario(ana.Id);
        db.Vendas.Add(v1);
        db.Vendas.Add(NovaVenda(cliente, produto, FormaPagamento.Pix, 50m,
            new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026, ana.Id), CancellationToken.None);

        Assert.Equal(100m, resultado.FaturamentoTotal);
        Assert.Equal(1, resultado.QuantidadeVendas);
        Assert.Single(resultado.PorFuncionario);
    }

    [Fact]
    public async Task Vendas_nao_reconhece_lucro_de_fiado_em_aberto()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        db.Vendas.Add(NovaVenda(cliente, produto, FormaPagamento.Fiado, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        Assert.Equal(0m, resultado.LucroTotal);
    }

    [Fact]
    public async Task Vendas_reconhece_lucro_proporcional_ao_pago_no_fiado()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var venda = NovaVenda(cliente, produto, FormaPagamento.Fiado, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        venda.AbaterFiado(50m);
        db.Vendas.Add(venda);
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        // Lucro total da venda = 100 − 60 = 40; metade paga → 20.
        Assert.Equal(20m, resultado.LucroTotal);
    }

    [Fact]
    public async Task Vendas_exclui_venda_excluida_logicamente()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var venda = NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        venda.Excluir();
        db.Vendas.Add(venda);
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        Assert.Equal(0, resultado.QuantidadeVendas);
        Assert.Equal(0m, resultado.FaturamentoTotal);
    }

    [Fact]
    public async Task Vendas_calcula_ticket_medio_e_zero_sem_vendas()
    {
        var (db, _, _) = await CriarBaseAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        Assert.Equal(0m, resultado.TicketMedio);
    }

    [Fact]
    public async Task Vendas_calcula_ticket_medio()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        db.Vendas.AddRange(
            NovaVenda(cliente, produto, FormaPagamento.Pix, 100m, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(cliente, produto, FormaPagamento.Dinheiro, 50m, new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        Assert.Equal(75m, resultado.TicketMedio);
    }

    [Fact]
    public async Task Vendas_agrupa_por_forma_de_pagamento()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        db.Vendas.AddRange(
            NovaVenda(cliente, produto, FormaPagamento.Pix, 100m, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(cliente, produto, FormaPagamento.Dinheiro, 50m, new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        Assert.Equal(2, resultado.PorForma.Count);
        Assert.Equal(100m, resultado.PorForma.Single(f => f.Forma == FormaPagamento.Pix).Valor);
        Assert.Equal(50m, resultado.PorForma.Single(f => f.Forma == FormaPagamento.Dinheiro).Valor);
    }

    [Fact]
    public async Task Filtro_por_cliente_afeta_todos_os_agregados()
    {
        var (db, maria, produto) = await CriarBaseAsync();
        var joao = new Cliente("João", "11977776666", "Rua B, 2");
        db.Clientes.Add(joao);
        db.Vendas.AddRange(
            NovaVenda(maria, produto, FormaPagamento.Pix, 100m, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(joao, produto, FormaPagamento.Dinheiro, 50m, new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026, ClienteId: maria.Id), CancellationToken.None);

        // Só a venda da Maria conta: os agregados refletem exatamente o que a tabela individual lista.
        Assert.Equal(100m, resultado.FaturamentoTotal);
        Assert.Equal(1, resultado.QuantidadeVendas);
        Assert.Equal(100m, resultado.PorDia.Sum(d => d.Faturamento));
        Assert.Equal(100m, resultado.PorForma.Sum(f => f.Valor));
        Assert.Equal(100m, resultado.PorFuncionario.Sum(f => f.Faturamento));
    }

    [Fact]
    public async Task Filtro_por_cliente_e_funcionario_sao_combinaveis()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var ana = new Funcionario("Ana", "Atendente");
        db.Funcionarios.Add(ana);
        var daAna = NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        daAna.DefinirFuncionario(ana.Id);
        db.Vendas.AddRange(
            daAna,
            NovaVenda(cliente, produto, FormaPagamento.Pix, 50m, new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026, ana.Id, cliente.Id), CancellationToken.None);

        Assert.Equal(100m, resultado.FaturamentoTotal);
        Assert.Equal(1, resultado.QuantidadeVendas);
    }

    [Fact]
    public async Task Filtro_por_cliente_sem_vendas_no_periodo_devolve_vazio()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var outro = new Cliente("João", "11977776666", "Rua B, 2");
        db.Clientes.Add(outro);
        db.Vendas.Add(NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026, ClienteId: outro.Id), CancellationToken.None);

        Assert.Equal(0, resultado.QuantidadeVendas);
        Assert.Equal(0m, resultado.FaturamentoTotal);
        Assert.Empty(resultado.PorDia);
    }

    [Fact]
    public async Task Produtos_agrupa_por_produto_com_quantidade_e_faturamento()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var agua = new Produto("Água 20L", TipoProduto.Agua, 15m, 8m, 3);
        db.Produtos.Add(agua);
        var primeira = new Venda(cliente.Id, FormaPagamento.Pix, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        primeira.AdicionarItem(produto.Id, 2, 100m, 60m);
        primeira.AdicionarItem(agua.Id, 3, 15m, 8m);
        var segunda = new Venda(cliente.Id, FormaPagamento.Dinheiro, new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc));
        segunda.AdicionarItem(produto.Id, 1, 100m, 60m);
        db.Vendas.AddRange(primeira, segunda);
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        var botijao = resultado.PorProduto.Single(p => p.ProdutoId == produto.Id);
        Assert.Equal("Botijão 13kg", botijao.Nome);
        Assert.Equal(3, botijao.Quantidade);
        Assert.Equal(300m, botijao.Faturamento);
        Assert.Equal(100m, botijao.TicketMedio);
        var linhaAgua = resultado.PorProduto.Single(p => p.ProdutoId == agua.Id);
        Assert.Equal(3, linhaAgua.Quantidade);
        Assert.Equal(45m, linhaAgua.Faturamento);
        // Ordenado por quantidade desc e, no empate, pelo maior faturamento.
        Assert.Equal(produto.Id, resultado.PorProduto[0].ProdutoId);
        // A soma das linhas é o faturamento de itens (a entrega não é item e não entra aqui).
        Assert.Equal(345m, resultado.PorProduto.Sum(p => p.Faturamento));
    }

    [Fact]
    public async Task Produto_desconta_a_parcela_rateada_do_desconto()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var agua = new Produto("Água 20L", TipoProduto.Agua, 100m, 40m, 3);
        db.Produtos.Add(agua);
        var venda = new Venda(cliente.Id, FormaPagamento.Pix, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        venda.AdicionarItem(produto.Id, 1, 100m, 60m);
        venda.AdicionarItem(agua.Id, 1, 100m, 40m);
        venda.AplicarDesconto(40m); // 20 para cada item (metade do valor bruto cada)
        db.Vendas.Add(venda);
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        var botijao = resultado.PorProduto.Single(p => p.ProdutoId == produto.Id);
        Assert.Equal(20m, botijao.Desconto);
        Assert.Equal(80m, botijao.Faturamento);
        Assert.Equal(20m, botijao.Lucro); // (100 − 60) − 20
        Assert.Equal(80m, botijao.TicketMedio);
        Assert.Equal(resultado.DescontoTotal, resultado.PorProduto.Sum(p => p.Desconto));
    }

    [Fact]
    public async Task Produto_reconhece_lucro_proporcional_ao_pago_no_fiado()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        var venda = NovaVenda(cliente, produto, FormaPagamento.Fiado, 100m,
            new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        venda.AbaterFiado(50m);
        db.Vendas.Add(venda);
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        // Lucro do item = 40; metade paga → 20 — a coluna fecha com o card de lucro.
        Assert.Equal(20m, resultado.PorProduto.Single().Lucro);
        Assert.Equal(resultado.LucroTotal, resultado.PorProduto.Sum(p => p.Lucro));
    }

    [Fact]
    public async Task Filtro_por_cliente_afeta_tambem_a_tabela_de_produtos()
    {
        var (db, maria, produto) = await CriarBaseAsync();
        var joao = new Cliente("João", "11977776666", "Rua B, 2");
        var agua = new Produto("Água 20L", TipoProduto.Agua, 15m, 8m, 3);
        db.Clientes.Add(joao);
        db.Produtos.Add(agua);
        db.Vendas.AddRange(
            NovaVenda(maria, produto, FormaPagamento.Pix, 100m, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(joao, agua, FormaPagamento.Dinheiro, 15m, new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026, ClienteId: maria.Id), CancellationToken.None);

        var linha = Assert.Single(resultado.PorProduto);
        Assert.Equal(produto.Id, linha.ProdutoId);
    }

    [Fact]
    public async Task Produto_sem_cadastro_aparece_como_removido()
    {
        var (db, cliente, _) = await CriarBaseAsync();
        // Defensivo: item cujo produto não está mais no cadastro não pode quebrar o relatório
        // (o nome vem de uma consulta separada, não de um Include).
        var produtoFantasma = Guid.NewGuid();
        var venda = new Venda(cliente.Id, FormaPagamento.Pix, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        venda.AdicionarItem(produtoFantasma, 1, 100m, 60m);
        db.Vendas.Add(venda);
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        var linha = Assert.Single(resultado.PorProduto);
        Assert.Equal(produtoFantasma, linha.ProdutoId);
        Assert.Equal("Produto removido", linha.Nome);
    }

    /// <summary>
    /// Cria a base com a portaria configurada. O <c>Id</c> da <see cref="Empresa"/> é gerado no
    /// construtor, então ele <b>é</b> o tenant do contexto: o handler lê a portaria pela empresa do
    /// tenant, e o filtro global precisa enxergar os mesmos clientes que o teste criou.
    /// </summary>
    private static async Task<(RevendaApp.Infrastructure.AppDbContext Db, Cliente Maria, Cliente Portaria,
        Produto Produto, FakeTenantContext Tenant)> CriarBaseComPortariaAsync()
    {
        var empresa = new Empresa("empresa-portaria", "Empresa Portaria");
        var portaria = new Cliente("Portaria", "11955554444", "Rua da Portaria, 0");
        empresa.DefinirClientePortaria(portaria.Id);

        var db = InMemoryDbContextFactory.Create(empresa.Id);
        db.Set<Empresa>().Add(empresa);
        db.Clientes.AddRange(portaria, new Cliente("Maria", "11988887777", "Rua A, 1"));
        var maria = db.Clientes.Local.Single(c => c.Nome == "Maria");
        var produto = new Produto("Botijão 13kg", TipoProduto.Gas, 100m, 60m, 5);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();

        return (db, maria, portaria, produto, new FakeTenantContext(empresa.Id));
    }

    [Fact]
    public async Task Canal_portaria_conta_somente_as_vendas_do_cliente_de_portaria()
    {
        var (db, maria, portaria, produto, tenant) = await CriarBaseComPortariaAsync();
        db.Vendas.AddRange(
            NovaVenda(portaria, produto, FormaPagamento.Dinheiro, 100m, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(maria, produto, FormaPagamento.Pix, 40m, new DateTime(2026, 11, 5, 13, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, tenant);

        var resultado = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026, Canal: FiltroCanalVenda.Portaria), CancellationToken.None);

        Assert.Equal(100m, resultado.FaturamentoTotal);
        Assert.Equal(1, resultado.QuantidadeVendas);
        Assert.Equal(100m, resultado.PorDia.Sum(d => d.Faturamento));
        Assert.Equal(100m, resultado.PorFuncionario.Sum(f => f.Faturamento));
        Assert.Equal(100m, resultado.PorProduto.Sum(p => p.Faturamento));
    }

    [Fact]
    public async Task Canal_tele_entrega_exclui_as_vendas_do_cliente_de_portaria()
    {
        var (db, maria, portaria, produto, tenant) = await CriarBaseComPortariaAsync();
        db.Vendas.AddRange(
            NovaVenda(portaria, produto, FormaPagamento.Dinheiro, 100m, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(maria, produto, FormaPagamento.Pix, 40m, new DateTime(2026, 11, 5, 13, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, tenant);

        var resultado = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026, Canal: FiltroCanalVenda.TeleEntrega), CancellationToken.None);

        Assert.Equal(40m, resultado.FaturamentoTotal);
        Assert.Equal(1, resultado.QuantidadeVendas);
    }

    /// <summary>
    /// O default <c>Todas</c> soma portaria + tele-entrega: portaria e tele-entrega são recortes do
    /// mesmo total, não categorias que se somam.
    /// </summary>
    [Fact]
    public async Task Canal_todas_soma_portaria_e_tele_entrega()
    {
        var (db, maria, portaria, produto, tenant) = await CriarBaseComPortariaAsync();
        db.Vendas.AddRange(
            NovaVenda(portaria, produto, FormaPagamento.Dinheiro, 100m, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(maria, produto, FormaPagamento.Pix, 40m, new DateTime(2026, 11, 5, 13, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, tenant);

        var portariaResult = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026, Canal: FiltroCanalVenda.Portaria), CancellationToken.None);
        var entregaResult = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026, Canal: FiltroCanalVenda.TeleEntrega), CancellationToken.None);
        var todasResult = await handler.Handle(
            new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

        Assert.Equal(140m, todasResult.FaturamentoTotal);
        Assert.Equal(todasResult.FaturamentoTotal, portariaResult.FaturamentoTotal + entregaResult.FaturamentoTotal);
    }

    /// <summary>
    /// Sem portaria configurada, "Portaria"/"Tele-entrega" não têm significado: devolver zero (ou o
    /// total, no caso de Tele-entrega) seria um número errado sem explicação. Falha alto.
    /// </summary>
    [Theory]
    [InlineData(FiltroCanalVenda.Portaria)]
    [InlineData(FiltroCanalVenda.TeleEntrega)]
    public async Task Canal_de_portaria_sem_portaria_configurada_lanca(FiltroCanalVenda canal)
    {
        var (db, _, _) = await CriarBaseAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

        var excecao = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(new ObterRelatorioVendasQuery(Novembro2026, Canal: canal), CancellationToken.None).AsTask());

        Assert.Contains("cliente de portaria", excecao.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Intervalo que cruza meses: cada dia é uma data própria, não "dia 1" repetido.</summary>
    [Fact]
    public async Task Periodo_que_cruza_meses_agrupa_por_data()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        db.Vendas.AddRange(
            NovaVenda(cliente, produto, FormaPagamento.Pix, 100m, new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(cliente, produto, FormaPagamento.Pix, 40m, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());
        var periodo = new PeriodoRelatorio(new DateOnly(2026, 11, 29), new DateOnly(2026, 12, 2));

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(periodo), CancellationToken.None);

        Assert.Equal(2, resultado.PorDia.Count);
        Assert.Equal(100m, resultado.PorDia.Single(d => d.Dia == new DateOnly(2026, 11, 30)).Faturamento);
        Assert.Equal(40m, resultado.PorDia.Single(d => d.Dia == new DateOnly(2026, 12, 1)).Faturamento);
    }

    /// <summary>O período é exatamente o intervalo pedido: o dia anterior e o posterior ficam fora.</summary>
    [Fact]
    public async Task Vendas_fora_do_periodo_ficam_de_fora()
    {
        var (db, cliente, produto) = await CriarBaseAsync();
        db.Vendas.AddRange(
            NovaVenda(cliente, produto, FormaPagamento.Pix, 10m, new DateTime(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(cliente, produto, FormaPagamento.Pix, 100m, new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc)),
            NovaVenda(cliente, produto, FormaPagamento.Pix, 20m, new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
        await db.SaveChangesAsync();
        var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());
        var umDia = new PeriodoRelatorio(new DateOnly(2026, 11, 5), new DateOnly(2026, 11, 5));

        var resultado = await handler.Handle(new ObterRelatorioVendasQuery(umDia), CancellationToken.None);

        Assert.Equal(100m, resultado.FaturamentoTotal);
        Assert.Equal(1, resultado.QuantidadeVendas);
    }

    [Fact]
    public async Task Vendas_sem_empresa_selecionada_lanca()
    {
        var tenant = new FakeTenantContext(empresaId: null, ehSuperAdmin: true);
        await using var db = InMemoryDbContextFactory.Create(tenant: tenant);
        var handler = new ObterRelatorioVendasQueryHandler(db, tenant);

        var excecao = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None).AsTask());

        Assert.Contains("exige uma empresa", excecao.Message);
    }
}