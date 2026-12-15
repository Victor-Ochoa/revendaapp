using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;

namespace RevendaApp.Web.Features.Clientes.Detalhe;

/// <summary>
/// Lê o histórico de pagamentos de um cliente, paginado e mais recente primeiro, para a tela do
/// cliente.
/// </summary>
/// <remarks>
/// O histórico não faz parte de <see cref="ObterClienteDetalheQuery"/>: ele cresce sem limite e
/// carregá-lo no agregado obrigaria a materializar todos os pagamentos do cliente só para desenhar
/// a primeira página. O filtro global do tenant já restringe a empresa; a guarda
/// <c>EmpresaIdRequerida</c> garante que a tela não roda em modo central.
/// </remarks>
public sealed class ListarPagamentosClientePaginadoQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ListarPagamentosClientePaginadoQuery, PagamentosClientePaginados>
{
    public async ValueTask<PagamentosClientePaginados> Handle(
        ListarPagamentosClientePaginadoQuery query, CancellationToken cancellationToken)
    {
        // Primeira instrução: o histórico é de uma empresa.
        _ = tenant.EmpresaIdRequerida("listar pagamentos do cliente");

        var pagamentos = db.Pagamentos
            .AsNoTracking()
            .Where(p => p.ClienteId == query.ClienteId);

        var pagina = Math.Max(1, query.Pagina);
        var tamanho = Math.Clamp(query.TamanhoPagina, 1, 100);

        // Contagem separada: a página pode vir vazia com total > 0 (página fora do intervalo).
        var total = await pagamentos.CountAsync(cancellationToken);
        var totalPaginas = total == 0 ? 0 : (int)Math.Ceiling(total / (double)tamanho);

        var itens = await pagamentos
            .OrderByDescending(p => p.Data)
            .ThenBy(p => p.Id)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho)
            .Select(p => new { p.Id, p.Data, p.Valor, p.FormaPagamento, p.Observacao })
            .ToListAsync(cancellationToken);

        var historico = itens
            .Select(p => new PagamentoHistoricoItem(
                p.Id,
                BrasilTimeZone.ParaBrasilia(p.Data),
                p.Valor,
                p.FormaPagamento,
                p.Observacao))
            .ToList();

        return new PagamentosClientePaginados(historico, total, totalPaginas);
    }
}