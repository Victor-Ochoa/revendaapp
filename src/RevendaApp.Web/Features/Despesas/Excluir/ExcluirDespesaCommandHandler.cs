using Mediator;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.Excluir;

public sealed class ExcluirDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    DespesasAtualizadasNotifier? notifier = null)
    : ICommandHandler<ExcluirDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(ExcluirDespesaCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("excluir despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var despesa = await db.Despesas.FindAsync([command.Id], cancellationToken);
        if (despesa is null)
        {
            return false;
        }

        despesa.Excluir();
        await db.SaveChangesAsync(cancellationToken);

        if (notifier is not null)
        {
            await notifier.NotificarDespesaAtualizada();
        }

        return true;
    }
}