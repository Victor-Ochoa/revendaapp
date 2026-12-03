using Mediator;

using Microsoft.AspNetCore.Components.Authorization;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Authorization;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Lancar;

public sealed class RegistrarDespesaCommandHandler(AppDbContext db, ITenantContext tenant,
    AuthenticationStateProvider? authStateProvider = null,
    IUsuarioAutenticado? usuarioAutenticado = null,
    DespesasAtualizadasNotifier? notifier = null)
    : ICommandHandler<RegistrarDespesaCommand, Guid>
{
    public async ValueTask<Guid> Handle(RegistrarDespesaCommand command, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("lançar despesa");

        if (usuarioAutenticado is not null)
        {
            await usuarioAutenticado.RequerAdminAsync(cancellationToken);
        }

        var tipo = await DespesaComandoComum.ObterTipoAsync(db, command.TipoDespesaId, cancellationToken);
        await DespesaComandoComum.ValidarVinculoAsync(
            db, tipo, command.VeiculoId, command.FuncionarioId, command.ProdutoId, cancellationToken);

        var (usuario, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);

        var despesa = new Despesa(
            command.Descricao,
            command.TipoDespesaId,
            command.Valor,
            command.DataVencimento,
            command.DataPagamento,
            command.VeiculoId,
            command.FuncionarioId,
            command.ProdutoId,
            usuarioId,
            usuario,
            command.Observacao);

        db.Despesas.Add(despesa);

        // Auditoria no MESMO SaveChanges: ou grava a despesa e o registro, ou nenhum dos dois.
        // EmpresaId explícito porque RegistroAuditoria é global (sem interceptor).
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresaId,
            usuarioId,
            usuario,
            RegistroAuditoria.Acoes.DespesaRegistrada,
            $"{DescritorDespesa.Resumo(despesa)} | tipo {tipo.Nome}"
                + (despesa.DataPagamento is { } pagamento
                    ? $" | paga em {DescritorDespesa.Data(pagamento)}"
                    : $" | vence {DescritorDespesa.Data(despesa.DataVencimento)}"),
            RegistroAuditoria.Origens.App));

        await db.SaveChangesAsync(cancellationToken);

        if (notifier is not null)
        {
            await notifier.NotificarDespesaAtualizada();
        }

        return despesa.Id;
    }
}