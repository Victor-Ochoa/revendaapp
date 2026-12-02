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

public sealed class EditarTipoDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<EditarTipoDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(EditarTipoDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("editar tipo de despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var tipo = await db.TiposDespesa.FindAsync([command.Id], cancellationToken);
        if (tipo is null)
        {
            return false;
        }

        var normalizado = command.Nome.Trim().ToLowerInvariant();
        if (await db.TiposDespesa.AnyAsync(
                t => t.NomeNormalizado == normalizado && t.Id != command.Id, cancellationToken))
        {
            throw new InvalidOperationException("Já existe um tipo de despesa com este nome.");
        }

        var antes = DescritorCadastro.TipoDespesa(tipo);

        tipo.Atualizar(command.Nome, command.Vinculo);

        var depois = DescritorCadastro.TipoDespesa(tipo);

        if (antes != depois)
        {
            var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);

            db.RegistrosAuditoria.Add(new RegistroAuditoria(
                empresaId,
                usuarioId,
                usuario,
                RegistroAuditoria.Acoes.TipoDespesaEditado,
                $"{antes} → {depois}",
                RegistroAuditoria.Origens.App));
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}