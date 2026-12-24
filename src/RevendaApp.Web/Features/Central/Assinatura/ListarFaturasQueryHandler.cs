using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;

namespace RevendaApp.Web.Features.Central.Assinatura;

/// <summary>
/// Lista as faturas de uma empresa na central. <c>FaturasAssinatura</c> é global (sem filtro por
/// tenant), então a consulta <b>filtra explicitamente</b> por <c>EmpresaId</c>.
/// </summary>
public sealed class ListarFaturasQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ListarFaturasQuery, IReadOnlyList<FaturaAssinaturaItem>>
{
    public async ValueTask<IReadOnlyList<FaturaAssinaturaItem>> Handle(
        ListarFaturasQuery query, CancellationToken cancellationToken)
    {
        if (!tenant.EhSuperAdmin)
        {
            throw new InvalidOperationException("Somente o super administrador da central pode listar as faturas.");
        }

        return await db.FaturasAssinatura
            .AsNoTracking()
            .Where(f => f.EmpresaId == query.EmpresaId)
            .OrderByDescending(f => f.Competencia)
            .Select(f => new FaturaAssinaturaItem(
                f.Id, f.Competencia, f.Valor, f.VencimentoEm, f.PagoEm, f.Observacao))
            .ToListAsync(cancellationToken);
    }
}