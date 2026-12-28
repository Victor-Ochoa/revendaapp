using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Relatorios.Despesas;

public sealed class ObterRelatorioDespesasQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ObterRelatorioDespesasQuery, RelatorioDespesasResult>
{
    public async ValueTask<RelatorioDespesasResult> Handle(
        ObterRelatorioDespesasQuery query, CancellationToken cancellationToken)
    {
        _ = tenant.EmpresaIdRequerida("obter relatório de despesas");

        var hoje = DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(DateTime.UtcNow));

        var despesas = await AplicarFiltros(
                db.Despesas.AsNoTracking(), query, hoje)
            .Include(d => d.TipoDespesa)
            .Include(d => d.Veiculo)
            .Include(d => d.Funcionario)
            .Include(d => d.Produto)
            .ToListAsync(cancellationToken);

        var totalGeral = despesas.Sum(d => d.Valor);

        var porTipo = despesas
            .GroupBy(d => d.TipoDespesa?.Nome ?? "—")
            .OrderByDescending(g => g.Sum(d => d.Valor))
            .Select(g => new DespesaPorTipo(g.Key, g.Count(), g.Sum(d => d.Valor)))
            .ToList();

        var porVinculo = despesas
            .GroupBy(d => (Vinculo: d.TipoDespesa?.Vinculo ?? VinculoDespesa.Nenhum, Descricao: DescreverVinculo(d) ?? "Loja"))
            .OrderByDescending(g => g.Sum(d => d.Valor))
            .Select(g => new DespesaPorVinculo(
                VinculoDespesaHelper.Rotulo(g.Key.Vinculo), g.Key.Descricao, g.Count(), g.Sum(d => d.Valor)))
            .ToList();

        var porStatus = despesas
            .GroupBy(d => d.Status(hoje))
            .OrderBy(g => g.Key)
            .Select(g => new DespesaPorStatus(g.Key, g.Count(), g.Sum(d => d.Valor)))
            .ToList();

        var detalhes = despesas
            .OrderByDescending(d => d.DataPagamento ?? d.DataVencimento)
            .Select(d => new DespesaDetalheLinha(
                d.Id,
                d.DataPagamento ?? d.DataVencimento,
                d.Descricao,
                d.TipoDespesa?.Nome ?? "—",
                DescreverVinculo(d),
                d.Valor,
                d.Status(hoje),
                d.QuemLancouNome))
            .ToList();

        var inicioUtc = BrasilTimeZone.ParaUtc(query.De.ToDateTime(TimeOnly.MinValue));
        var fimUtc = BrasilTimeZone.ParaUtc(query.Ate.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var vendas = await db.Vendas
            .AsNoTracking()
            .Include(v => v.Itens)
            .Where(v => v.ExcluidaEm == null && v.DataHora >= inicioUtc && v.DataHora < fimUtc)
            .ToListAsync(cancellationToken);

        var lucroVendas = VendaLucro.Reconhecido(vendas);

        // Só a despesa efetivamente paga dentro do período reduz o lucro: a em aberto ainda não
        // saiu do caixa, e a paga fora do período pertence ao período do pagamento.
        // A soma é INDEPENDENTE dos filtros categoriais: o lucro líquido é do negócio inteiro, e o
        // filtro por tipo/veículo/funcionário só escolhe o que aparece nas tabelas. Somar sobre a
        // lista filtrada mostraria "lucro líquido" ignorando as despesas que o filtro escondeu.
        // A compra de estoque (vínculo Produto) NÃO entra: o custo da mercadoria já está no lucro de
        // cada venda (ItemVenda.PrecoCustoUnitario), então descontá-la de novo conta o custo duas
        // vezes. Ela continua no TotalGeral do relatório — só não reduz o líquido.
        var despesasPagasNoPeriodo = await db.Despesas
            .AsNoTracking()
            .Where(d => d.ExcluidaEm == null
                && d.DataPagamento != null
                && d.DataPagamento >= query.De
                && d.DataPagamento <= query.Ate)
            .Where(CustoDeMercadoria.NaoEhCustoDeMercadoria)
            .SumAsync(d => d.Valor, cancellationToken);

        return new RelatorioDespesasResult(
            totalGeral,
            despesas.Count,
            porTipo,
            porVinculo,
            porStatus,
            detalhes,
            lucroVendas,
            lucroVendas - despesasPagasNoPeriodo);
    }

    private static IQueryable<Despesa> AplicarFiltros(
        IQueryable<Despesa> query, ObterRelatorioDespesasQuery q, DateOnly hoje)
    {
        query = query.Where(d => d.ExcluidaEm == null);

        if (q.TipoDespesaId is { } tipoId)
        {
            query = query.Where(d => d.TipoDespesaId == tipoId);
        }

        if (q.VeiculoId is { } veiculoId)
        {
            query = query.Where(d => d.VeiculoId == veiculoId);
        }

        if (q.FuncionarioId is { } funcionarioId)
        {
            query = query.Where(d => d.FuncionarioId == funcionarioId);
        }

        if (q.ProdutoId is { } produtoId)
        {
            query = query.Where(d => d.ProdutoId == produtoId);
        }

        if (q.QuemLancouUsuarioId is { } quemId)
        {
            query = query.Where(d => d.QuemLancouUsuarioId == quemId);
        }

        // Período: paga → DataPagamento; aberta/atrasada → DataVencimento.
        if (q.Status == StatusDespesa.Paga)
        {
            query = query.Where(d => d.DataPagamento != null
                && d.DataPagamento >= q.De && d.DataPagamento <= q.Ate);
        }
        else if (q.Status is StatusDespesa.EmAberto or StatusDespesa.Atrasada)
        {
            query = query.Where(d => d.DataVencimento >= q.De && d.DataVencimento <= q.Ate);
        }
        else
        {
            query = query.Where(d =>
                (d.DataPagamento != null && d.DataPagamento >= q.De && d.DataPagamento <= q.Ate)
                || (d.DataPagamento == null && d.DataVencimento >= q.De && d.DataVencimento <= q.Ate));
        }

        query = q.Status switch
        {
            StatusDespesa.Paga => query.Where(d => d.DataPagamento != null),
            StatusDespesa.Atrasada => query.Where(d => d.DataPagamento == null && d.DataVencimento < hoje),
            StatusDespesa.EmAberto => query.Where(d => d.DataPagamento == null && d.DataVencimento >= hoje),
            _ => query,
        };

        return query;
    }

    private static string? DescreverVinculo(Despesa despesa) =>
        despesa.Veiculo is { } v ? $"{v.Placa} — {v.Modelo}"
        : despesa.Funcionario is { } f ? f.Nome
        : despesa.Produto is { } p ? p.Nome
        : null;
}