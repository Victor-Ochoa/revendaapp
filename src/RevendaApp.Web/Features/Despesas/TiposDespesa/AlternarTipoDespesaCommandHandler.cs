using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

public sealed class AlternarTipoDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<AlternarTipoDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(AlternarTipoDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("alterar tipo de despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var tipo = await db.TiposDespesa.FindAsync([command.Id], cancellationToken);
        if (tipo is null)
        {
            return false;
        }

        string acao;
        if (tipo.Ativo)
        {
            tipo.Desativar();
            acao = RegistroAuditoria.Acoes.TipoDespesaInativado;
        }
        else
        {
            tipo.Ativar();
            acao = RegistroAuditoria.Acoes.TipoDespesaReativado;
        }

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            acao,
            DescritorCadastro.TipoDespesa(tipo),
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}