using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

public sealed class ListarVeiculosQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ListarVeiculosQuery, IReadOnlyList<VeiculoListItem>>
{
    public async ValueTask<IReadOnlyList<VeiculoListItem>> Handle(
        ListarVeiculosQuery query, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("listar veículos");

        return await db.Veiculos
            .AsNoTracking()
            .Where(v => query.IncluirInativos || v.Ativo)
            .OrderBy(v => v.Placa)
            .Select(v => new VeiculoListItem(
                v.Id, v.Placa, v.Modelo, v.Marca, v.Ano, v.MesVencimentoIpva, v.Ativo, v.Observacao))
            .ToListAsync(cancellationToken);
    }
}