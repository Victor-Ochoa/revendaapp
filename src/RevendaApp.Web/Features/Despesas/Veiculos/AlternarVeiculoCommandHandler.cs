using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

public sealed class AlternarVeiculoCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<AlternarVeiculoCommand, bool>
{
    public async ValueTask<bool> Handle(AlternarVeiculoCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("alterar veículo");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var veiculo = await db.Veiculos.FindAsync([command.Id], cancellationToken);
        if (veiculo is null)
        {
            return false;
        }

        string acao;
        if (veiculo.Ativo)
        {
            veiculo.Desativar();
            acao = RegistroAuditoria.Acoes.VeiculoInativado;
        }
        else
        {
            veiculo.Ativar();
            acao = RegistroAuditoria.Acoes.VeiculoReativado;
        }

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            acao,
            DescritorCadastro.Veiculo(veiculo),
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}