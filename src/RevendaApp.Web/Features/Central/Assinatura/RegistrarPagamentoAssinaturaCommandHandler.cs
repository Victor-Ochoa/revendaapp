using Mediator;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;

namespace RevendaApp.Web.Features.Central.Assinatura;

/// <summary>
/// Marca uma fatura de assinatura como paga e <b>renova o vencimento</b> da empresa para a data de
/// pagamento + 1 mês, quando a fatura é da competência corrente ou futura.
/// </summary>
/// <remarks>
/// <para>
/// <b>Idempotência:</b> <see cref="FaturaAssinatura.RegistrarPagamento"/> ignora uma fatura já paga,
/// então um clique duplo não reescreve a data nem renova duas vezes.
/// </para>
/// <para>
/// <b>Renovação:</b> o vencimento é estendido a partir do <b>maior</b> entre o vencimento atual e o
/// "hoje" — pagar adiantado não encurta a assinatura, e pagar atrasado não empilha meses no passado.
/// </para>
/// </remarks>
public sealed class RegistrarPagamentoAssinaturaCommandHandler(
    AppDbContext db,
    ITenantContext tenant,
    TimeProvider timeProvider,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<RegistrarPagamentoAssinaturaCommand, bool>
{
    public async ValueTask<bool> Handle(RegistrarPagamentoAssinaturaCommand command, CancellationToken cancellationToken)
    {
        if (!tenant.EhSuperAdmin)
        {
            throw new InvalidOperationException("Somente o super administrador da central pode registrar o pagamento.");
        }

        var fatura = await db.FaturasAssinatura.FirstOrDefaultAsync(f => f.Id == command.FaturaId, cancellationToken);
        if (fatura is null)
        {
            return false;
        }

        var jaPaga = fatura.Paga;

        var agoraUtc = timeProvider.GetUtcNow().UtcDateTime;
        var hojeBrasilia = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(agoraUtc));
        fatura.RegistrarPagamento(agoraUtc, command.Observacao);

        // Só a primeira quitação renova a assinatura.
        if (!jaPaga)
        {
            var empresa = await db.Set<Empresa>().FirstOrDefaultAsync(e => e.Id == fatura.EmpresaId, cancellationToken);
            if (empresa is { Isento: false } && empresa.Plano != Domain.Enums.PlanoAssinatura.Gratis)
            {
                // Quitar uma parcela intermediária de um período já concedido (ex.: a 1ª de 3 meses)
                // não compra mês novo: o vencimento só avança quando a fatura quitada é a que FECHA
                // o período corrente.
                var vencimentoAtual = empresa.VencimentoEm is { } v
                    ? DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(v))
                    : hojeBrasilia;
                var vencimentoDaFatura = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(fatura.VencimentoEm));

                if (vencimentoDaFatura >= vencimentoAtual)
                {
                    var baseRenovacao = vencimentoAtual > hojeBrasilia ? vencimentoAtual : hojeBrasilia;
                    empresa.DefinirAssinatura(
                        empresa.Plano,
                        BrasilTimeZone.ParaUtc(baseRenovacao.AddMonths(1).ToDateTime(TimeOnly.MaxValue)));

                    // Fecha o período: emite a fatura seguinte para a cobrança recorrente continuar
                    // alcançável no mês que vem.
                    await FaturaAssinaturaEmissor.EmitirPeriodoAsync(db, empresa, hojeBrasilia, cancellationToken);
                }
            }
        }

        var (usuarioNome, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            fatura.EmpresaId,
            usuarioId,
            usuarioNome,
            RegistroAuditoria.Acoes.AssinaturaPaga,
            $"Fatura {fatura.Competencia} (R$ {fatura.Valor:0.00}) marcada como paga."
                + (string.IsNullOrWhiteSpace(command.Observacao) ? string.Empty : $" Obs.: {command.Observacao.Trim()}"),
            RegistroAuditoria.Origens.Central));

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}