using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;

namespace RevendaApp.Web.Features.Despesas.Listar;

/// <summary>
/// KPIs da tela de despesas. "Em aberto" e "Atrasadas" são <b>totais</b> (a carteira inteira da
/// empresa), não recortados pelo período do filtro — é o mesmo número que a Home mostra. Só
/// "Pagas" é do período, porque é a única que responde "quanto saiu neste mês".
/// </summary>
/// <remarks>
/// O filtro de tipo continua valendo para os três números: quem filtra "Combustível" quer ver o
/// combustível em aberto. O período, não — senão a tela mostraria "Atrasadas: R$ 0,00" enquanto a
/// Home mostra uma dívida vencida grande, e o operador concluiria que a conta não existe.
/// </remarks>
public sealed class ObterResumoDespesasQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ObterResumoDespesasQuery, ResumoDespesas>
{
    public async ValueTask<ResumoDespesas> Handle(
        ObterResumoDespesasQuery query, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("obter resumo de despesas");

        var hoje = DespesaFiltroHelper.Hoje();

        // Sem período: a carteira é a mesma qualquer que seja o mês que o operador está olhando.
        var semPeriodo = query.Filtro with { De = null, Ate = null };
        var carteira = await DespesaFiltroHelper
            .Aplicar(db.Despesas.AsNoTracking(), semPeriodo, hoje)
            .Select(d => new { d.Valor, d.DataPagamento, d.DataVencimento })
            .ToListAsync(cancellationToken);

        // "Pagas" respeita o período pedido: é o único número que fala de um intervalo.
        var pagas = await DespesaFiltroHelper
            .Aplicar(db.Despesas.AsNoTracking(), query.Filtro, hoje)
            .Where(d => d.DataPagamento != null)
            .SumAsync(d => d.Valor, cancellationToken);

        var emAberto = carteira
            .Where(d => d.DataPagamento is null && d.DataVencimento >= hoje)
            .Sum(d => d.Valor);

        var atrasadas = carteira
            .Where(d => d.DataPagamento is null && d.DataVencimento < hoje)
            .Sum(d => d.Valor);

        return new ResumoDespesas(EmAberto: emAberto, Atrasadas: atrasadas, Pagas: pagas);
    }
}