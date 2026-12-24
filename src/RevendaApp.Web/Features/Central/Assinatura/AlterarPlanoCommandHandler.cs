using Mediator;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;

namespace RevendaApp.Web.Features.Central.Assinatura;

/// <summary>
/// Altera o plano de uma empresa. O vencimento é calculado a partir do "hoje" de Brasília (nunca do
/// relógio do cliente) e o valor é congelado na empresa para proteger o preço de quem já é cliente.
/// </summary>
/// <remarks>
/// O plano gratuito limpa vencimento e valor (<see cref="Empresa.DefinirAssinatura"/>). A operação
/// grava <c>AssinaturaAlterada</c> com o antes → depois na mesma transação implícita.
/// </remarks>
public sealed class AlterarPlanoCommandHandler(
    AppDbContext db,
    ITenantContext tenant,
    TimeProvider timeProvider,
    AuthenticationStateProvider? authStateProvider = null)
    : ICommandHandler<AlterarPlanoCommand, bool>
{
    public async ValueTask<bool> Handle(AlterarPlanoCommand command, CancellationToken cancellationToken)
    {
        // Limite real de segurança: a política da rota não basta, o handler reforça no servidor.
        if (!tenant.EhSuperAdmin)
        {
            throw new InvalidOperationException("Somente o super administrador da central pode alterar a assinatura.");
        }

        if (command.Meses < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(command), "Os meses de assinatura não podem ser negativos.");
        }

        var empresa = await db.Set<Empresa>().FirstOrDefaultAsync(e => e.Id == command.EmpresaId, cancellationToken);
        if (empresa is null)
        {
            return false;
        }

        var antes = Descrever(empresa);

        // O vencimento é o último instante do dia civil de Brasília, convertido para UTC: a coluna é
        // `timestamptz` e o Npgsql recusa DateTime com Kind=Unspecified (o `ToDateTime` do DateOnly
        // produz Unspecified). Brasília é UTC−3, então o fim do dia local é a meia-noite UTC do dia
        // seguinte.
        DateTime? vencimento = command.Plano == PlanoAssinatura.Gratis
            ? null
            : BrasilTimeZone.ParaUtc(
                DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(timeProvider.GetUtcNow().UtcDateTime))
                    .AddMonths(command.Meses)
                    .ToDateTime(TimeOnly.MaxValue));

        // Valor nulo = usar o preço de referência da tabela (só faz sentido em plano pago).
        var valor = command.Plano == PlanoAssinatura.Gratis
            ? 0m
            : command.ValorMensal ?? PlanoDefinicao.Obter(command.Plano).PrecoMensal;

        empresa.DefinirAssinatura(command.Plano, vencimento, valor, command.Isento);

        // Cobrança manual: as faturas do período concedido nascem aqui para poderem ser quitadas na
        // própria central (é o que torna o "Registrar pagamento" alcançável).
        var hoje = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(timeProvider.GetUtcNow().UtcDateTime));
        await FaturaAssinaturaEmissor.EmitirPeriodoAsync(db, empresa, hoje, cancellationToken);

        var (usuarioNome, usuarioId) = await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken);
        db.RegistrosAuditoria.Add(new RegistroAuditoria(
            empresa.Id,
            usuarioId,
            usuarioNome,
            RegistroAuditoria.Acoes.AssinaturaAlterada,
            $"Assinatura: {antes} → {Descrever(empresa)}",
            RegistroAuditoria.Origens.Central));

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static string Descrever(Empresa empresa) =>
        $"{PlanoDefinicao.Nome(empresa.Plano)}, "
        + $"vencimento {(empresa.VencimentoEm is { } v ? v.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : "—")}, "
        + $"valor R$ {empresa.ValorMensal:0.00}, "
        + (empresa.Isento ? "isenta" : "cobrável");
}