using Mediator;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

public sealed class AlternarVeiculoCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<AlternarVeiculoCommand, bool>
{
    public async ValueTask<bool> Handle(AlternarVeiculoCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("alterar veículo");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var veiculo = await db.Veiculos.FindAsync([command.Id], cancellationToken);
        if (veiculo is null)
        {
            return false;
        }

        if (veiculo.Ativo)
        {
            veiculo.Desativar();
        }
        else
        {
            veiculo.Ativar();
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}