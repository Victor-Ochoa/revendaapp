using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Lancar;

public sealed class EditarDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    DespesasAtualizadasNotifier? notifier = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<EditarDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(EditarDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("editar despesa");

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

        // Retrato ANTES da mutação: a entidade é a mesma instância rastreada, então ler depois
        // devolveria os valores novos e o "antes → depois" viraria "depois → depois".
        var antes = DescritorDespesa.Descrever(despesa, tipo);

        despesa.Atualizar(
            command.Descricao,
            command.TipoDespesaId,
            command.Valor,
            command.DataVencimento,
            command.VeiculoId,
            command.FuncionarioId,
            command.ProdutoId,
            command.Observacao);

        var depois = DescritorDespesa.Descrever(despesa, tipo);

        // Sem alteração real não há evento (mesmo critério da aba "Minha Empresa").
        if (antes != depois)
        {
            var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);

            db.RegistrosAuditoria.Add(new RegistroAuditoria(
                empresaId,
                usuarioId,
                usuario,
                RegistroAuditoria.Acoes.DespesaEditada,
                $"{antes} → {depois}",
                RegistroAuditoria.Origens.App));
        }

        await db.SaveChangesAsync(cancellationToken);

        if (notifier is not null)
        {
            await notifier.NotificarDespesaAtualizada();
        }

        return true;
    }
}