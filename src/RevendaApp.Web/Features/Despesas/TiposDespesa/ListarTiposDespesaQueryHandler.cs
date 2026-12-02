using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

public sealed class ListarTiposDespesaQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ListarTiposDespesaQuery, IReadOnlyList<TipoDespesaListItem>>
{
    public async ValueTask<IReadOnlyList<TipoDespesaListItem>> Handle(
        ListarTiposDespesaQuery query, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("listar tipos de despesa");

        return await db.TiposDespesa
            .AsNoTracking()
            .Where(t => query.IncluirInativos || t.Ativo)
            .OrderBy(t => t.Nome)
            .Select(t => new TipoDespesaListItem(t.Id, t.Nome, t.Vinculo, t.Ativo, t.Padrao))
            .ToListAsync(cancellationToken);
    }
}