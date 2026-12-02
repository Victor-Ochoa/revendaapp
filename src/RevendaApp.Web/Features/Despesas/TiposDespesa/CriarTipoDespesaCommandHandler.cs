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

public sealed class CriarTipoDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<CriarTipoDespesaCommand, Guid>
{
    public async ValueTask<Guid> Handle(CriarTipoDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("cadastrar tipo de despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var normalizado = command.Nome.Trim().ToLowerInvariant();
        if (await db.TiposDespesa.AnyAsync(t => t.NomeNormalizado == normalizado, cancellationToken))
        {
            throw new InvalidOperationException("Já existe um tipo de despesa com este nome.");
        }

        var tipo = new TipoDespesa(command.Nome, command.Vinculo);
        db.TiposDespesa.Add(tipo);

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            RegistroAuditoria.Acoes.TipoDespesaCriado,
            DescritorCadastro.TipoDespesa(tipo),
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        return tipo.Id;
    }
}