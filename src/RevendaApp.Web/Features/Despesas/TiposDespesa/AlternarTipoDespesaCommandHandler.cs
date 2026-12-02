using Mediator;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

public sealed class AlternarTipoDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<AlternarTipoDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(AlternarTipoDespesaCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("alterar tipo de despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var tipo = await db.TiposDespesa.FindAsync([command.Id], cancellationToken);
        if (tipo is null)
        {
            return false;
        }

        if (tipo.Ativo)
        {
            tipo.Desativar();
        }
        else
        {
            tipo.Ativar();
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}