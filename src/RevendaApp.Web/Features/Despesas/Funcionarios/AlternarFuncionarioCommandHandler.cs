using Mediator;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

public sealed class AlternarFuncionarioCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<AlternarFuncionarioCommand, bool>
{
    public async ValueTask<bool> Handle(AlternarFuncionarioCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("alterar funcionário");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var funcionario = await db.Funcionarios.FindAsync([command.Id], cancellationToken);
        if (funcionario is null)
        {
            return false;
        }

        if (funcionario.Ativo)
        {
            funcionario.Desativar();
        }
        else
        {
            funcionario.Ativar();
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}