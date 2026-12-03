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

public sealed class CriarVeiculoCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<CriarVeiculoCommand, Guid>
{
    public async ValueTask<Guid> Handle(CriarVeiculoCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("cadastrar veículo");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var placa = Veiculo.NormalizarPlaca(command.Placa);
        if (await db.Veiculos.AnyAsync(v => v.Placa == placa, cancellationToken))
        {
            throw new InvalidOperationException("Já existe um veículo com esta placa.");
        }

        var veiculo = new Veiculo(command.Placa, command.Modelo, command.MesVencimentoIpva,
            command.Marca, command.Ano, command.Observacao);

        db.Veiculos.Add(veiculo);

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            RegistroAuditoria.Acoes.VeiculoCriado,
            DescritorCadastro.Veiculo(veiculo),
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        return veiculo.Id;
    }
}