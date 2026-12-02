using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

public sealed class ExcluirTipoDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<ExcluirTipoDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(ExcluirTipoDespesaCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("excluir tipo de despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var tipo = await db.TiposDespesa.FindAsync([command.Id], cancellationToken);
        if (tipo is null || tipo.Padrao)
        {
            return false;
        }

        var emUso = await db.Despesas.AnyAsync(
            d => d.TipoDespesaId == command.Id && d.ExcluidaEm == null, cancellationToken);
        if (emUso)
        {
            return false;
        }

        db.TiposDespesa.Remove(tipo);
        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}