using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Empresas;

namespace RevendaApp.Web.Features.Clientes.Listar;

public sealed class ListarClientesQueryHandler(AppDbContext db, ITenantContext tenant) : IQueryHandler<ListarClientesQuery, IReadOnlyList<ClienteListItem>>
{
    public async ValueTask<IReadOnlyList<ClienteListItem>> Handle(ListarClientesQuery query, CancellationToken cancellationToken)
    {
        // Exige empresa selecionada (central não lista clientes de todas as empresas).
        var empresaId = tenant.EmpresaIdRequerida("listar clientes");

        // Portaria primeiro, como nas demais listas de cliente.
        var portariaId = await ClientePortaria.ObterIdAsync(db, empresaId, cancellationToken);

        return await db.Clientes
            .AsNoTracking()
            .OrderByDescending(c => c.Id == portariaId)
            .ThenBy(c => c.Nome)
            .Select(c => new ClienteListItem(
                c.Id,
                c.Nome,
                c.Telefone,
                c.Endereco,
                c.SaldoDevedor,
                c.Ativo,
                db.EmprestimosVasilhames
                    .Where(e => e.ClienteId == c.Id && e.DevolvidoEm == null)
                    .Sum(e => e.Quantidade - e.QuantidadeDevolvida)))
            .ToListAsync(cancellationToken);
    }
}