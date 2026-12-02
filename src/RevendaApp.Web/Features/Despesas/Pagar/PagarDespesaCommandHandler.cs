using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Pagar;

public sealed class PagarDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    DespesasAtualizadasNotifier? notifier = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<PagarDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(PagarDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("pagar despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var despesa = await db.Despesas.FindAsync([command.Id], cancellationToken);
        if (despesa is null)
        {
            return false;
        }

        despesa.Pagar(command.DataPagamento);

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            RegistroAuditoria.Acoes.DespesaPaga,
            $"{DescritorDespesa.Resumo(despesa)} | paga em {DescritorDespesa.Data(command.DataPagamento)}",
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        if (notifier is not null)
        {
            await notifier.NotificarDespesaAtualizada();
        }

        return true;
    }
}

public sealed class ReabrirDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    IUsuarioAutenticado? usuarioAutenticado = null,
    DespesasAtualizadasNotifier? notifier = null,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<ReabrirDespesaCommand, bool>
{
    public async ValueTask<bool> Handle(ReabrirDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("reabrir despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var despesa = await db.Despesas.FindAsync([command.Id], cancellationToken);
        if (despesa is null)
        {
            return false;
        }

        // Reabrir() é idempotente: numa despesa já em aberto nada muda, então não há evento.
        if (despesa.EstaPaga)
        {
            var dataAnterior = despesa.DataPagamento;
            despesa.Reabrir();

            var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
            db.RegistrosAuditoria.Add(new RegistroAuditoria(
                empresaId,
                usuarioId,
                usuario,
                RegistroAuditoria.Acoes.DespesaReaberta,
                $"{DescritorDespesa.Resumo(despesa)} | pagamento de "
                    + $"{(dataAnterior is { } d ? DescritorDespesa.Data(d) : "?")} desfeito",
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