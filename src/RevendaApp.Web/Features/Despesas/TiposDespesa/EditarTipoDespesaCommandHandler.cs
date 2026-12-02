using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

public sealed class EditarTipoDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<EditarTipoDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(EditarTipoDespesaCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("editar tipo de despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var tipo = await db.TiposDespesa.FindAsync([command.Id], cancellationToken);
        if (tipo is null)
        {
            return false;
        }

        var normalizado = command.Nome.Trim().ToLowerInvariant();
        if (await db.TiposDespesa.AnyAsync(
                t => t.NomeNormalizado == normalizado && t.Id != command.Id, cancellationToken))
        {
            throw new InvalidOperationException("Já existe um tipo de despesa com este nome.");
        }

        tipo.Atualizar(command.Nome, command.Vinculo);
        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}