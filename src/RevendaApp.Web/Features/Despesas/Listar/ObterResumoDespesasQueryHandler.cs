using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;

namespace RevendaApp.Web.Features.Despesas.Listar;

public sealed class ObterResumoDespesasQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ObterResumoDespesasQuery, ResumoDespesas>
{
    public async ValueTask<ResumoDespesas> Handle(
        ObterResumoDespesasQuery query, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("obter resumo de despesas");

        var hoje = DespesaFiltroHelper.Hoje();
        var despesas = await DespesaFiltroHelper
            .Aplicar(db.Despesas.AsNoTracking(), query.Filtro, hoje)
            .Select(d => new { d.Valor, d.DataPagamento, d.DataVencimento })
            .ToListAsync(cancellationToken);

        var pagas = despesas
            .Where(d => d.DataPagamento is not null)
            .Sum(d => d.Valor);

        var emAberto = despesas
            .Where(d => d.DataPagamento is null && d.DataVencimento >= hoje)
            .Sum(d => d.Valor);

        var atrasadas = despesas
            .Where(d => d.DataPagamento is null && d.DataVencimento < hoje)
            .Sum(d => d.Valor);

        return new ResumoDespesas(EmAberto: emAberto, Atrasadas: atrasadas, Pagas: pagas);
    }
}