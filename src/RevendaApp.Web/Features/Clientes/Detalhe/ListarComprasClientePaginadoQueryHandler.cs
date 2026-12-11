using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;

namespace RevendaApp.Web.Features.Clientes.Detalhe;

/// <summary>
/// Lê o histórico de compras de um cliente, paginado e mais recente primeiro, para a tela do
/// cliente.
/// </summary>
/// <remarks>
/// <para>
/// <b>Sem carregar os itens:</b> <c>ValorTotal</c>/<c>LucroTotal</c> são calculados em memória no
/// agregado <c>Venda</c>; aqui os agregados são projetados em SQL (<c>Sum</c> sobre <c>Itens</c>)
/// para que o banco devolva só a página pedida.
/// </para>
/// <para>
/// <b>Não confundir com o agregado por produto:</b> o total comprado por produto continua no
/// <c>ObterClienteDetalheQuery</c>, que agrega todas as compras numa única consulta — não é
/// paginável por natureza.
/// </para>
/// </remarks>
public sealed class ListarComprasClientePaginadoQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ListarComprasClientePaginadoQuery, ComprasClientePaginadas>
{
    public async ValueTask<ComprasClientePaginadas> Handle(
        ListarComprasClientePaginadoQuery query, CancellationToken cancellationToken)
    {
        // Primeira instrução: o histórico é de uma empresa.
        _ = tenant.EmpresaIdRequerida("listar compras do cliente");

        var vendas = db.Vendas
            .AsNoTracking()
            .Where(v => v.ClienteId == query.ClienteId && v.ExcluidaEm == null);

        var pagina = Math.Max(1, query.Pagina);
        var tamanho = Math.Clamp(query.TamanhoPagina, 1, 100);

        // Contagem separada: a página pode vir vazia com total > 0 (página fora do intervalo).
        var total = await vendas.CountAsync(cancellationToken);
        var totalPaginas = total == 0 ? 0 : (int)Math.Ceiling(total / (double)tamanho);

        var itens = await vendas
            .OrderByDescending(v => v.DataHora)
            .ThenBy(v => v.Id)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho)
            .Select(v => new
            {
                v.Id,
                v.DataHora,
                v.FormaPagamento,
                v.Status,
                // ValorTotal = Σ(preço × quantidade) − desconto + entrega (mesma regra do domínio).
                ValorTotal = v.Itens.Sum(i => i.PrecoUnitario * i.Quantidade) - v.Desconto + v.ValorEntrega,
                // LucroTotal = Σ(lucro bruto − desconto rateado) (mesma regra de ItemVenda.Lucro).
                LucroTotal = v.Itens.Sum(i => (i.PrecoUnitario - i.PrecoCustoUnitario) * i.Quantidade - i.DescontoRateado),
                v.ValorEntrega,
            })
            .ToListAsync(cancellationToken);

        var historico = itens
            .Select(v => new VendaHistoricoItem(
                v.Id,
                BrasilTimeZone.ParaBrasilia(v.DataHora),
                v.FormaPagamento,
                v.Status,
                v.ValorTotal,
                v.LucroTotal,
                v.ValorEntrega))
            .ToList();

        return new ComprasClientePaginadas(historico, total, totalPaginas);
    }
}