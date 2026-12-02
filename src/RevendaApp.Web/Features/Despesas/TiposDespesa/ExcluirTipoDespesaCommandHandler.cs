using Mediator;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

public sealed class ExcluirTipoDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<ExcluirTipoDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(ExcluirTipoDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("excluir tipo de despesa");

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

        // O texto é montado ANTES do Remove: depois da exclusão a entidade sai do change tracker.
        var detalhes = DescritorCadastro.TipoDespesa(tipo);
        db.TiposDespesa.Remove(tipo);

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            RegistroAuditoria.Acoes.TipoDespesaExcluido,
            detalhes,
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}