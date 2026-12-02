using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Listar;

public sealed class ListarDespesasQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ListarDespesasQuery, IReadOnlyList<DespesaListItem>>
{
    public async ValueTask<IReadOnlyList<DespesaListItem>> Handle(
        ListarDespesasQuery query, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("listar despesas");

        var hoje = DespesaFiltroHelper.Hoje();
        var baseQuery = DespesaFiltroHelper.Aplicar(db.Despesas.AsNoTracking(), query.Filtro, hoje);

        var linhas = await baseQuery
            .Include(d => d.TipoDespesa)
            .Include(d => d.Veiculo)
            .Include(d => d.Funcionario)
            .Include(d => d.Produto)
            .OrderBy(d => d.DataVencimento)
            .ToListAsync(cancellationToken);

        return linhas.Select(d => new DespesaListItem(
            d.Id,
            d.Descricao,
            d.TipoDespesaId,
            d.TipoDespesa?.Nome ?? "—",
            d.TipoDespesa?.Vinculo ?? Domain.Enums.VinculoDespesa.Nenhum,
            DescreverVinculo(d),
            d.Valor,
            d.DataVencimento,
            d.DataPagamento,
            d.Status(hoje),
            d.QuemLancouNome,
            d.Observacao,
            d.VeiculoId,
            d.FuncionarioId,
            d.ProdutoId))
            .ToList();
    }

    private static string? DescreverVinculo(Domain.Entities.Despesa despesa) =>
        despesa.Veiculo is { } v ? $"{v.Placa} — {v.Modelo}"
        : despesa.Funcionario is { } f ? f.Nome
        : despesa.Produto is { } p ? p.Nome
        : null;
}