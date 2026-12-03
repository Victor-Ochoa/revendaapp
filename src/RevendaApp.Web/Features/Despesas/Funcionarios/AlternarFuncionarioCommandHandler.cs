using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

public sealed class AlternarFuncionarioCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<AlternarFuncionarioCommand, bool>
{
    public async ValueTask<bool> Handle(AlternarFuncionarioCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("alterar funcionário");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var funcionario = await db.Funcionarios.FindAsync([command.Id], cancellationToken);
        if (funcionario is null)
        {
            return false;
        }

        string acao;
        if (funcionario.Ativo)
        {
            funcionario.Desativar();
            acao = RegistroAuditoria.Acoes.FuncionarioInativado;
        }
        else
        {
            funcionario.Ativar();
            acao = RegistroAuditoria.Acoes.FuncionarioReativado;
        }

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            acao,
            DescritorCadastro.Funcionario(funcionario),
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}