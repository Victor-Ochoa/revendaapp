using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common;

namespace RevendaApp.Web.Features.Despesas.Listar;

/// <summary>
/// Traduz <see cref="FiltroDespesas"/> em consultas EF. Regra de período explícita: despesa paga
/// entra pelo <c>DataPagamento</c>; despesa em aberto/atrasada entra pelo <c>DataVencimento</c>.
/// </summary>
internal static class DespesaFiltroHelper
{
    public static DateOnly Hoje() => DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));

    public static IQueryable<Despesa> Aplicar(IQueryable<Despesa> query, FiltroDespesas filtro, DateOnly hoje)
    {
        query = query.Where(d => d.ExcluidaEm == null);

        if (filtro.TipoDespesaId is { } tipoId)
        {
            query = query.Where(d => d.TipoDespesaId == tipoId);
        }

        // Período: paga → DataPagamento; aberta/atrasada → DataVencimento.
        if (filtro.De is { } de)
        {
            query = filtro.Status == StatusDespesa.Paga
                ? query.Where(d => d.DataPagamento != null && d.DataPagamento >= de)
                : query.Where(d => d.DataPagamento != null ? d.DataPagamento >= de : d.DataVencimento >= de);
        }

        if (filtro.Ate is { } ate)
        {
            query = filtro.Status == StatusDespesa.Paga
                ? query.Where(d => d.DataPagamento != null && d.DataPagamento <= ate)
                : query.Where(d => d.DataPagamento != null ? d.DataPagamento <= ate : d.DataVencimento <= ate);
        }

        query = filtro.Status switch
        {
            StatusDespesa.Paga => query.Where(d => d.DataPagamento != null),
            StatusDespesa.Atrasada => query.Where(d => d.DataPagamento == null && d.DataVencimento < hoje),
            StatusDespesa.EmAberto => query.Where(d => d.DataPagamento == null && d.DataVencimento >= hoje),
            _ => query,
        };

        return query;
    }
}