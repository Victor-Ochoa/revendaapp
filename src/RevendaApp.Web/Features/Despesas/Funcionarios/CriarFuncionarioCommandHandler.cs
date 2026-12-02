using Mediator;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

public sealed class CriarFuncionarioCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<CriarFuncionarioCommand, Guid>
{
    public async ValueTask<Guid> Handle(CriarFuncionarioCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("cadastrar funcionário");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        await FuncionarioUsuarioValidador.ValidarAsync(
            db, empresaId, command.UsuarioId, ignorarFuncionarioId: null, cancellationToken);

        var funcionario = new Funcionario(
            command.Nome, command.Cargo, command.Descricao, command.Foto, command.UsuarioId);

        db.Funcionarios.Add(funcionario);
        await db.SaveChangesAsync(cancellationToken);

        return funcionario.Id;
    }
}