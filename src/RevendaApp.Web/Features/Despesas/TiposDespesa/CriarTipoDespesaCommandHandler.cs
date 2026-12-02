using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

public sealed class CriarTipoDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<CriarTipoDespesaCommand, Guid>
{
    public async ValueTask<Guid> Handle(CriarTipoDespesaCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("cadastrar tipo de despesa");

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
        await db.SaveChangesAsync(cancellationToken);

        return tipo.Id;
    }
}