using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

public sealed class EditarVeiculoCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null)
    : ICommandHandler<EditarVeiculoCommand, bool>
{
    public async ValueTask<bool> Handle(EditarVeiculoCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("editar veículo");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var veiculo = await db.Veiculos.FindAsync([command.Id], cancellationToken);
        if (veiculo is null)
        {
            return false;
        }

        var placa = Veiculo.NormalizarPlaca(command.Placa);
        if (await db.Veiculos.AnyAsync(v => v.Placa == placa && v.Id != command.Id, cancellationToken))
        {
            throw new InvalidOperationException("Já existe um veículo com esta placa.");
        }

        veiculo.Atualizar(command.Placa, command.Modelo, command.MesVencimentoIpva,
            command.Marca, command.Ano, command.Observacao);

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}