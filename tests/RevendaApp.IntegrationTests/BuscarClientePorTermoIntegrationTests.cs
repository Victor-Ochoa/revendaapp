using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.IntegrationTests.TestHelpers;
using RevendaApp.Web.Features.Vendas.NovaVenda;

namespace RevendaApp.IntegrationTests.Tests;

/// <summary>
/// Testes da busca de clientes por termo (nome, telefone ou endereço) contra o Postgres real,
/// validando a tradução de <c>EF.Functions.ILike</c> do Npgsql (case-insensitive). Rodam em
/// integração porque o provider InMemory do EF não traduz ILike.
/// </summary>
public class BuscarClientePorTermoIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await fixture.ResetDatabaseAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<Guid> CriarClienteAsync(string nome, string telefone, string endereco)
    {
        using var db = fixture.CreateDbContext();
        var cliente = new Cliente(nome, telefone, endereco);
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return cliente.Id;
    }

    [Fact]
    public async Task Buscar_DeveEncontrarPorNome_CaseInsensitive()
    {
        var id = await CriarClienteAsync("Maria Souza", "11988887777", "Rua A, 1");

        using var db = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db, TenantIntegracao.Contexto());
        var result = await handler.Handle(new BuscarClientePorTermoQuery("maria"), CancellationToken.None);

        // Pode existir mais de uma "Maria" no banco compartilhado; o importante é que a
        // criada por este teste esteja nos resultados (case-insensitive).
        Assert.Contains(result, s => s.Id == id);
    }

    [Fact]
    public async Task Buscar_DeveEncontrarPorEndereco()
    {
        await CriarClienteAsync("Maria Souza", "11988887777", "Rua A, 1");

        using var db = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db, TenantIntegracao.Contexto());
        var result = await handler.Handle(new BuscarClientePorTermoQuery("rua a"), CancellationToken.None);

        Assert.Single(result);
    }

    [Fact]
    public async Task Buscar_DeveEncontrarPorTelefone()
    {
        await CriarClienteAsync("Maria Souza", "11988887777", "Rua A, 1");

        using var db = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db, TenantIntegracao.Contexto());
        var result = await handler.Handle(new BuscarClientePorTermoQuery("88887"), CancellationToken.None);

        Assert.Single(result);
    }

    [Fact]
    public async Task Buscar_DeveRetornarVazio_QuandoNaoExiste()
    {
        await CriarClienteAsync("Maria Souza", "11988887777", "Rua A, 1");

        using var db = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db, TenantIntegracao.Contexto());
        var result = await handler.Handle(new BuscarClientePorTermoQuery("zingale"), CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task Buscar_DeveRetornarTrazerSaldoDevedor_EUltimaValorEntrega()
    {
        var id = await CriarClienteAsync("Maria Souza", "11988887777", "Rua A, 1");

        using (var db = fixture.CreateDbContext())
        {
            var cliente = db.Clientes.First(c => c.Id == id);
            cliente.AdicionarSaldoDevedor(50m);
            var venda = new Venda(cliente.Id, FormaPagamento.Dinheiro);
            venda.DefinirValorEntrega(15m);
            db.Vendas.Add(venda);
            await db.SaveChangesAsync();
        }

        using var db2 = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db2, TenantIntegracao.Contexto());
        var result = await handler.Handle(new BuscarClientePorTermoQuery("maria"), CancellationToken.None);

        Assert.Contains(result, s => s.Id == id && s.SaldoDevedor == 50m && s.UltimaValorEntrega == 15m);
    }

    [Fact]
    public async Task Buscar_DeveLimitarAResultados()
    {
        // Cria 12 clientes que casam por "alpha".
        using (var db = fixture.CreateDbContext())
        {
            for (var i = 0; i < 12; i++)
            {
                db.Clientes.Add(new Cliente($"Cliente {i} Alpha", $"11998888{i:000}", $"Rua {i}, {i}"));
            }
            await db.SaveChangesAsync();
        }

        using var db2 = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db2, TenantIntegracao.Contexto());
        var result = await handler.Handle(new BuscarClientePorTermoQuery("alpha"), CancellationToken.None);

        Assert.Equal(10, result.Count);
    }

    /// <summary>
    /// Portaria primeiro no autocomplete da Nova Venda, mesmo com nome depois dos demais na ordem
    /// alfabética. Contra o Postgres real: é ele que traduz o <c>OrderByDescending(bool)</c>.
    /// </summary>
    [Fact]
    public async Task Buscar_DeveTrazer_o_cliente_de_portaria_primeiro()
    {
        var portariaId = await CriarClienteAsync("Portaria", "11999990000", "Rua da Portaria, 0");
        await CriarClienteAsync("Ana Paula", "11922222222", "Rua A, 2");
        await CriarClienteAsync("Bruno Lima", "11933333333", "Rua B, 3");

        using (var db = fixture.CreateDbContext())
        {
            var empresa = await db.Set<Empresa>().SingleAsync(e => e.Id == TenantIntegracao.EmpresaId);
            empresa.DefinirClientePortaria(portariaId);
            await db.SaveChangesAsync();
        }

        using var db2 = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db2, TenantIntegracao.Contexto());

        // Termo "a" casa com os três nomes: a ordem não pode ser só alfabética.
        var result = await handler.Handle(new BuscarClientePorTermoQuery("a"), CancellationToken.None);

        Assert.Equal(portariaId, result[0].Id);
        Assert.Equal("Portaria", result[0].Nome);
        // Controle positivo: os outros dois continuam na ordem alfabética.
        Assert.Equal("Ana Paula", result[1].Nome);
    }

    /// <summary>
    /// Termo vazio devolve só o cliente de portaria — é o que aparece na abertura do autocomplete
    /// da Nova Venda, sem exigir que o operador digite.
    /// </summary>
    [Fact]
    public async Task Buscar_com_termo_vazio_devolve_o_cliente_de_portaria()
    {
        var portariaId = await CriarClienteAsync("Portaria", "11999990000", "Rua da Portaria, 0");
        await CriarClienteAsync("Ana Paula", "11922222222", "Rua A, 2");

        using (var db = fixture.CreateDbContext())
        {
            var empresa = await db.Set<Empresa>().SingleAsync(e => e.Id == TenantIntegracao.EmpresaId);
            empresa.DefinirClientePortaria(portariaId);
            await db.SaveChangesAsync();
        }

        using var db2 = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db2, TenantIntegracao.Contexto());

        var result = await handler.Handle(new BuscarClientePorTermoQuery(""), CancellationToken.None);

        var unico = Assert.Single(result);
        Assert.Equal(portariaId, unico.Id);
    }

    /// <summary>Sem portaria configurada, termo vazio continua devolvendo nada (comportamento antigo).</summary>
    [Fact]
    public async Task Buscar_com_termo_vazio_sem_portaria_devolve_vazio()
    {
        await CriarClienteAsync("Ana Paula", "11922222222", "Rua A, 2");

        using var db = fixture.CreateDbContext();
        var handler = new BuscarClientePorTermoQueryHandler(db, TenantIntegracao.Contexto());

        var result = await handler.Handle(new BuscarClientePorTermoQuery(""), CancellationToken.None);

        Assert.Empty(result);
    }
}