using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;

namespace RevendaApp.Web.Features.Despesas.Seed;

/// <summary>Resumo do backfill, para log do bootstrap.</summary>
public sealed record ResultadoBackfillTiposDespesa(int EmpresasAnalisadas, int EmpresasSemeadas);

/// <summary>
/// Garante os <see cref="Common.Despesas.TiposDespesaPadrao"/> em <b>todas as empresas existentes</b>
/// — inclusive as que foram criadas antes do módulo de despesas e nunca passaram pelo caminho de
/// criação de empresa nem pelo seed de demonstração (desligado em Produção).
/// </summary>
/// <remarks>
/// <para>
/// Roda no bootstrap, depois das migrações. A lista de empresas é lida no contexto central
/// (a tabela <c>Empresas</c> não é filtrada); a escrita acontece sempre num contexto
/// <b>tenant-bound</b> — o interceptor lança ao gravar domínio em modo central, e o filtro global
/// garante que a semeadura de uma empresa nunca enxergue/altere outra.
/// </para>
/// <para>
/// <b>Idempotente e auto-curável:</b> delega a decisão a <see cref="SemearTiposDespesaPadrao"/>,
/// que não faz nada quando a empresa já tem qualquer tipo. Rodar a cada boot nunca duplica nem
/// sobrescreve a organização feita pelo admin.
/// </para>
/// </remarks>
public static class SemearTiposDespesaPadraoBackfill
{
    public static async Task<ResultadoBackfillTiposDespesa> ExecutarAsync(
        AppDbContext dbCentral,
        Func<Guid, AppDbContext> criarContextoDaEmpresa,
        CancellationToken cancellationToken = default)
    {
        var empresas = await dbCentral.Set<Empresa>()
            .AsNoTracking()
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var semeadas = 0;

        foreach (var empresaId in empresas)
        {
            await using var db = criarContextoDaEmpresa(empresaId);

            // Só conta como semeada a empresa que estava vazia: numa já povoada a chamada é no-op.
            var estavaVazia = !await db.TiposDespesa
                .IgnoreQueryFilters()
                .AnyAsync(t => t.EmpresaId == empresaId, cancellationToken);

            await SemearTiposDespesaPadrao.ExecutarAsync(db, empresaId, cancellationToken);

            if (estavaVazia)
            {
                semeadas++;
            }
        }

        return new ResultadoBackfillTiposDespesa(empresas.Count, semeadas);
    }
}