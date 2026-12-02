using Mediator;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

public sealed class EditarFuncionarioCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<EditarFuncionarioCommand, bool>
{
    public async ValueTask<bool> Handle(EditarFuncionarioCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("editar funcionário");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var funcionario = await db.Funcionarios.FindAsync([command.Id], cancellationToken);
        if (funcionario is null)
        {
            return false;
        }

        await FuncionarioUsuarioValidador.ValidarAsync(
            db, empresaId, command.UsuarioId, ignorarFuncionarioId: command.Id, cancellationToken);

        funcionario.Atualizar(command.Nome, command.Cargo, command.Descricao, command.Foto);
        funcionario.VincularUsuario(command.UsuarioId);

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}