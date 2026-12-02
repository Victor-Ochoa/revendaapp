using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Excluir;

public sealed class ExcluirDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    DespesasAtualizadasNotifier? notifier = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<ExcluirDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(ExcluirDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("excluir despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var despesa = await db.Despesas.FindAsync([command.Id], cancellationToken);
        if (despesa is null)
        {
            return false;
        }

        // Excluir() é idempotente: excluir de novo não muda nada e não gera evento.
        if (despesa.ExcluidaEm is not null)
        {
            return true;
        }

        despesa.Excluir();

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            RegistroAuditoria.Acoes.DespesaExcluida,
            DescritorDespesa.Resumo(despesa),
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        if (notifier is not null)
        {
            await notifier.NotificarDespesaAtualizada();
        }

        return true;
    }
}