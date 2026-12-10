using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

public sealed class EditarFuncionarioCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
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

        // Retrato antes da mutação (mesma instância rastreada devolveria o valor novo).
        var antes = DescritorCadastro.Funcionario(funcionario);

        funcionario.Atualizar(command.Nome, command.Cargo, command.Descricao, command.Foto);
        funcionario.VincularUsuario(command.UsuarioId);
        funcionario.DefinirTurno(command.HoraInicioTurno, command.HoraFimTurno);

        var depois = DescritorCadastro.Funcionario(funcionario);

        if (antes != depois)
        {
            var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);

            db.RegistrosAuditoria.Add(new RegistroAuditoria(
                empresaId,
                usuarioId,
                usuario,
                RegistroAuditoria.Acoes.FuncionarioEditado,
                $"{antes} → {depois}",
                RegistroAuditoria.Origens.App));
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}