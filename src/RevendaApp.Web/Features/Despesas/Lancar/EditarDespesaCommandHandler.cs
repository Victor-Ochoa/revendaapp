using Mediator;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;

namespace RevendaApp.Web.Features.Despesas.Lancar;

public sealed class EditarDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    DespesasAtualizadasNotifier? notifier = null)
    : ICommandHandler<EditarDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(EditarDespesaCommand command, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("editar despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var despesa = await db.Despesas.FindAsync([command.Id], cancellationToken);
        if (despesa is null)
        {
            return false;
        }

        var tipo = await DespesaComandoComum.ObterTipoAsync(db, command.TipoDespesaId, cancellationToken);
        await DespesaComandoComum.ValidarVinculoAsync(
            db, tipo, command.VeiculoId, command.FuncionarioId, command.ProdutoId, cancellationToken);

        despesa.Atualizar(
            command.Descricao,
            command.TipoDespesaId,
            command.Valor,
            command.DataVencimento,
            command.VeiculoId,
            command.FuncionarioId,
            command.ProdutoId,
            command.Observacao);

        await db.SaveChangesAsync(cancellationToken);

        if (notifier is not null)
        {
            await notifier.NotificarDespesaAtualizada();
        }

        return true;
    }
}