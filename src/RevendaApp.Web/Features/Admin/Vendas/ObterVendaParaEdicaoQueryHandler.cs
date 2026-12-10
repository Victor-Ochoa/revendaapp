using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;

namespace RevendaApp.Web.Features.Admin.Vendas;

public sealed class ObterVendaParaEdicaoQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ObterVendaParaEdicaoQuery, ObterVendaParaEdicaoResult?>
{
    public async ValueTask<ObterVendaParaEdicaoResult?> Handle(ObterVendaParaEdicaoQuery query, CancellationToken cancellationToken)
    {
        // Exige empresa selecionada (venda localizada pelo filtro global do tenant).
        _ = tenant.EmpresaIdRequerida("obter venda para edição");

        var venda = await db.Vendas
            .AsNoTracking()
            .Include(v => v.Itens)
                .ThenInclude(i => i.Produto)
            .Include(v => v.Cliente)
            .FirstOrDefaultAsync(v => v.Id == query.VendaId
                                      && v.ExcluidaEm == null, cancellationToken);

        if (venda is null)
        {
            return null;
        }

        var itens = venda.Itens
            .Select(i => new VendaItemEdicao(
                i.ProdutoId,
                i.Produto?.Nome ?? "Produto removido",
                i.Quantidade,
                i.PrecoUnitario,
                i.EhEmprestimo))
            .ToList();

        return new ObterVendaParaEdicaoResult(
            venda.Id,
            venda.ClienteId,
            venda.Cliente?.Nome ?? string.Empty,
            venda.Cliente?.Telefone,
            venda.FormaPagamento,
            venda.Status,
            venda.Desconto,
            venda.ValorEntrega,
            venda.Cliente?.SaldoDevedor ?? 0m,
            itens,
            BrasilTimeZone.ParaBrasilia(venda.DataHora),
            venda.FuncionarioId);
    }
}