using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Seed;

/// <summary>
/// Semeia os <see cref="TiposDespesaPadrao"/> de uma empresa na primeira vez, para que a tela de
/// despesas já nasça utilizável.
/// </summary>
/// <remarks>
/// <para>
/// <b>Recebe o <c>empresaId</c> explicitamente</b> em vez de depender do <c>ITenantContext</c>:
/// o caminho de criação de empresa (central) roda sem tenant selecionado, e
/// <c>EmpresaIdRequerida</c> lançaria no meio da transação de cadastro.
/// </para>
/// <para>
/// <b>Idempotência por empresa:</b> se a empresa já tem qualquer tipo de despesa, a rotina não faz
/// nada — os tipos semeados aqui são um ponto de partida, não uma verdade a ser reimposta.
/// </para>
/// </remarks>
public static class SemearTiposDespesaPadrao
{
    public static async Task ExecutarAsync(
        AppDbContext db,
        Guid empresaId,
        CancellationToken cancellationToken = default)
    {
        var jaTemTipo = await db.TiposDespesa
            .IgnoreQueryFilters()
            .AnyAsync(t => t.EmpresaId == empresaId, cancellationToken);

        if (jaTemTipo)
        {
            return;
        }

        foreach (var (nome, vinculo) in TiposDespesaPadrao.Todos)
        {
            var tipo = new TipoDespesa(nome, vinculo, padrao: true);
            db.Entry(tipo).Property(nameof(TipoDespesa.EmpresaId)).CurrentValue = empresaId;
            db.TiposDespesa.Add(tipo);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}