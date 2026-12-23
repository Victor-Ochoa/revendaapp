using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Planos;
using RevendaApp.Web.Features.Clientes.Emprestimos;

namespace RevendaApp.Web.Features.Clientes.Detalhe;

public sealed class ObterClienteDetalheQueryHandler(
    AppDbContext db,
    ITenantContext tenant,
    IAssinaturaContext assinatura,
    TimeProvider? timeProvider = null)
    : IQueryHandler<ObterClienteDetalheQuery, ClienteDetalheResult?>
{
    public async ValueTask<ClienteDetalheResult?> Handle(ObterClienteDetalheQuery query, CancellationToken cancellationToken)
    {
        // Exige empresa selecionada (cliente/vendas localizados pelo filtro global do tenant).
        _ = tenant.EmpresaIdRequerida("obter detalhe do cliente");

        // Empréstimos de vasilhame são do módulo Vasilhames (Prata+): no plano Grátis o detalhe
        // abre sem a lista de empréstimos, em vez de esconder o cliente inteiro.
        await assinatura.ObterAsync(cancellationToken);
        var mostrarEmprestimos = assinatura.PermiteModulo(ModuloPlano.Vasilhames);
        // Recompra é do módulo Recorrência (Prata+): sem ele a lista vem vazia (e nem é consultada).
        var mostrarRecompras = assinatura.PermiteModulo(ModuloPlano.Recorrencia);

        var cliente = await db.Clientes.FindAsync([query.ClienteId], cancellationToken);
        if (cliente is null)
        {
            return null;
        }

        // Reaproveita o agrupamento de empréstimos em aberto do slice de Empréstimos (Task 8).
        var emprestimosHandler = new ObterEmprestimosClienteQueryHandler(db, tenant);
        var emprestimos = mostrarEmprestimos
            ? await emprestimosHandler.Handle(
                new ObterEmprestimosClienteQuery(query.ClienteId),
                cancellationToken)
            : [];

        // Agrega por produto a quantidade total comprada (todas as vendas não excluídas,
        // incluindo itens empréstimo), direto em SQL: a agregação é a única razão de olhar os itens
        // aqui — o histórico em si é paginado por ListarComprasClientePaginadoQuery.
        var produtosComprados = await (
                from i in db.ItensVenda
                join v in db.Vendas on i.VendaId equals v.Id
                join p in db.Produtos on i.ProdutoId equals p.Id into produtos
                from p in produtos.DefaultIfEmpty()
                where v.ClienteId == query.ClienteId && v.ExcluidaEm == null
                group i by new { i.ProdutoId, Nome = p != null ? p.Nome : "Produto removido" } into g
                orderby g.Sum(x => x.Quantidade) descending, g.Key.Nome
                select new ProdutoCompradoItem(g.Key.ProdutoId, g.Key.Nome, g.Sum(x => x.Quantidade)))
            .ToListAsync(cancellationToken);

        // Recompra atual por produto com aviso: intervalo aprendido (dias) e data prevista da
        // próxima compra, calculados em dias de calendário de Brasília (mesma regra do dashboard).
        var agora = (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime;
        var hojeBrasilia = BrasilTimeZone.ParaBrasilia(agora).Date;
        var recompras = mostrarRecompras
            ? await db.RecorrenciasCompra
                .Where(r => r.ClienteId == query.ClienteId
                    && r.IntervaloMedioDias > 0
                    && r.Produto != null && r.Produto.AvisarRecompra)
                .Include(r => r.Produto)
                .ToListAsync(cancellationToken)
            : [];

        var recomprasCliente = recompras
            .Where(r => r.Produto is not null)
            .Select(r => new
            {
                r,
                UltimaCompraBrasilia = BrasilTimeZone.ParaBrasilia(r.DataUltimaCompra).Date,
                IntervaloDias = (double)r.IntervaloMedioDias,
            })
            .OrderBy(x => x.UltimaCompraBrasilia.AddDays(x.IntervaloDias))
            .Select(x => new RecompraClienteItem(
                x.r.Produto!.Id,
                x.r.Produto!.Nome,
                BrasilTimeZone.ParaBrasilia(x.r.DataUltimaCompra),
                x.r.IntervaloMedioDias,
                x.UltimaCompraBrasilia.AddDays(x.IntervaloDias),
                (int)(hojeBrasilia - x.UltimaCompraBrasilia.AddDays(x.IntervaloDias)).TotalDays,
                x.r.QuantidadeCompras))
            .ToList();

        return new ClienteDetalheResult(
            cliente.Id,
            cliente.Nome,
            cliente.Telefone,
            cliente.Endereco,
            cliente.SaldoDevedor,
            cliente.Ativo,
            emprestimos,
            produtosComprados,
            recomprasCliente)
        {
            PermiteVasilhames = mostrarEmprestimos,
            PermiteRecorrencia = mostrarRecompras,
        };
    }
}