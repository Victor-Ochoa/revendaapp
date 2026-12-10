using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

public sealed class CriarFuncionarioCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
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
        funcionario.DefinirTurno(command.HoraInicioTurno, command.HoraFimTurno);

        db.Funcionarios.Add(funcionario);

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            RegistroAuditoria.Acoes.FuncionarioCriado,
            DescritorCadastro.Funcionario(funcionario),
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        return funcionario.Id;
    }
}