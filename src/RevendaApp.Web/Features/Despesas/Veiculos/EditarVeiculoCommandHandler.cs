using Mediator;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

public sealed class EditarVeiculoCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<EditarVeiculoCommand, bool>
{
    public async ValueTask<bool> Handle(EditarVeiculoCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("editar veículo");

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

        // Retrato antes da mutação (mesma instância rastreada devolveria o valor novo).
        var antes = DescritorCadastro.Veiculo(veiculo);

        veiculo.Atualizar(command.Placa, command.Modelo, command.MesVencimentoIpva,
            command.Marca, command.Ano, command.Observacao);

        var depois = DescritorCadastro.Veiculo(veiculo);

        if (antes != depois)
        {
            var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);

            db.RegistrosAuditoria.Add(new RegistroAuditoria(
                empresaId,
                usuarioId,
                usuario,
                RegistroAuditoria.Acoes.VeiculoEditado,
                $"{antes} → {depois}",
                RegistroAuditoria.Origens.App));
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}