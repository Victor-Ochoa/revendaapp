using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Web.Common;

namespace RevendaApp.Web.Features.Central.Assinatura;

/// <summary>
/// Emite as faturas mensais do período concedido a uma empresa com plano pago: uma fatura por mês,
/// valor congelado em <c>Empresa.ValorMensal</c> e vencimentos espaçados de um mês terminando
/// exatamente em <c>Empresa.VencimentoEm</c>.
/// </summary>
/// <remarks>
/// <para>
/// Sem isso o botão "Registrar pagamento" da central nunca fica alcançável — a cobrança é manual,
/// mas a fatura precisa existir para ser quitada.
/// </para>
/// <para>
/// <b>Idempotente por competência:</b> competências já faturadas são ignoradas. Reaplicar o mesmo
/// plano (que devolve o mesmo vencimento) não duplica a cobrança, e uma fatura já paga também
/// bloqueia a reedição.
/// </para>
/// <para>
/// <b>Quantidade de faturas:</b> uma por mês concedido — <c>Meses: 3</c> gera três, a última com o
/// vencimento da assinatura. A fatura cujo vencimento coincide com <c>Empresa.VencimentoEm</c> é a
/// que <b>fecha</b> o período; só quitá-la renova a assinatura (ver
/// <c>RegistrarPagamentoAssinaturaCommandHandler</c>).
/// </para>
/// </remarks>
internal static class FaturaAssinaturaEmissor
{
    /// <summary>
    /// Emite as faturas do período concedido, se a empresa for cobrável (plano pago, não isenta).
    /// Não chama <c>SaveChanges</c>: entra na mesma transação implícita do handler.
    /// </summary>
    public static async Task EmitirPeriodoAsync(
        AppDbContext db, Empresa empresa, DateOnly hoje, CancellationToken cancellationToken)
    {
        if (empresa.Isento
            || empresa.Plano == PlanoAssinatura.Gratis
            || empresa.VencimentoEm is not { } vencimentoUtc)
        {
            return;
        }

        var vencimentos = VencimentosDasFaturas(vencimentoUtc, hoje);

        if (vencimentos.Count == 0)
        {
            return;
        }

        var jaFaturadas = await db.FaturasAssinatura
            .Where(f => f.EmpresaId == empresa.Id)
            .Select(f => f.Competencia)
            .ToListAsync(cancellationToken);

        var existentes = jaFaturadas.ToHashSet(StringComparer.Ordinal);

        foreach (var vencimentoDaFatura in vencimentos)
        {
            var competencia = Competencia(vencimentoDaFatura);

            if (existentes.Contains(competencia))
            {
                continue;
            }

            db.FaturasAssinatura.Add(
                new FaturaAssinatura(empresa.Id, competencia, empresa.ValorMensal, vencimentoDaFatura));
        }
    }

    /// <summary>
    /// Vencimentos das faturas do período, do mais antigo ao que fecha a assinatura. A quantidade é
    /// a diferença em meses entre <paramref name="hoje"/> e o vencimento (mínimo 1, para uma
    /// assinatura já vencida ainda ter a fatura em aberto que a regulariza).
    /// </summary>
    private static List<DateTime> VencimentosDasFaturas(DateTime vencimentoUtc, DateOnly hoje)
    {
        var vencimentoBrasilia = BrasilTimeZone.ParaBrasilia(vencimentoUtc);
        var diaDoVencimento = DateOnly.FromDateTime(vencimentoBrasilia);

        var meses = MesesEntre(hoje, diaDoVencimento);
        var quantidade = Math.Max(1, meses);

        var vencimentos = new List<DateTime>(quantidade);
        for (var i = quantidade - 1; i >= 0; i--)
        {
            vencimentos.Add(vencimentoUtc.AddMonths(-i));
        }

        return vencimentos;
    }

    /// <summary>Diferença em meses civis entre dois dias (negativa se o vencimento já passou).</summary>
    private static int MesesEntre(DateOnly de, DateOnly ate) =>
        ((ate.Year - de.Year) * 12) + ate.Month - de.Month;

    /// <summary>Competência <c>AAAA-MM</c> do mês civil de Brasília em que a fatura vence.</summary>
    private static string Competencia(DateTime vencimentoUtc) =>
        BrasilTimeZone.ParaBrasilia(vencimentoUtc).ToString(
            "yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
}