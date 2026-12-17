using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Empresas;

namespace RevendaApp.Web.Features.Relatorios.Vendas;

/// <summary>
/// Agrega as vendas do período por dia (faturamento, lucro, desconto) e por forma de pagamento.
/// O lucro usa <see cref="VendaLucro"/> — a mesma regra do dashboard, para não haver duas verdades.
/// </summary>
public sealed class ObterRelatorioVendasQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ObterRelatorioVendasQuery, RelatorioVendasResult>
{
    public async ValueTask<RelatorioVendasResult> Handle(
        ObterRelatorioVendasQuery query, CancellationToken cancellationToken)
    {
        // Exige empresa selecionada (vendas vêm pelo filtro global do tenant).
        var empresaId = tenant.EmpresaIdRequerida("obter relatório de vendas");

        var periodo = query.Periodo;

        // O canal de portaria só tem significado com o cliente configurado. Sem ele, filtrar por
        // "Portaria" devolveria zero e "Tele-entrega" devolveria tudo — números plausíveis e
        // errados. Falhar aqui aponta a configuração que falta.
        var portariaId = query.Canal == FiltroCanalVenda.Todas
            ? null
            : await ClientePortaria.ObterIdAsync(db, empresaId, cancellationToken);

        if (query.Canal != FiltroCanalVenda.Todas && portariaId is null)
        {
            throw new InvalidOperationException(
                "Configure o cliente de portaria em Configurações → Minha Empresa para usar o filtro Portaria/Tele-entrega.");
        }

        // ValorTotal/LucroTotal não são colunas: os itens precisam vir carregados.
        var vendas = await db.Vendas
            .AsNoTracking()
            .Include(v => v.Itens)
            .Where(v => v.ExcluidaEm == null
                        && v.DataHora >= periodo.InicioUtc
                        && v.DataHora < periodo.FimUtc
                        && (query.FuncionarioId == null || v.FuncionarioId == query.FuncionarioId)
                        && (query.ClienteId == null || v.ClienteId == query.ClienteId)
                        && (query.Canal == FiltroCanalVenda.Todas
                            || (query.Canal == FiltroCanalVenda.Portaria && v.ClienteId == portariaId)
                            || (query.Canal == FiltroCanalVenda.TeleEntrega && v.ClienteId != portariaId)))
            .ToListAsync(cancellationToken);

        // Agrupar em memória: o EF não traduz TimeZoneInfo. A chave é a data de Brasília, não o
        // número do dia: o período pode cruzar meses.
        var porDia = vendas
            .GroupBy(v => DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(v.DataHora)))
            .OrderBy(g => g.Key)
            .Select(g => new VendaDoDia(
                g.Key,
                g.Count(),
                g.Sum(v => v.ValorTotal),
                VendaLucro.Reconhecido(g),
                g.Sum(v => v.Desconto)))
            .ToList();

        var porForma = vendas
            .GroupBy(v => v.FormaPagamento)
            .OrderByDescending(g => g.Sum(v => v.ValorTotal))
            .Select(g => new VendaPorFormaNoMes(g.Key, g.Count(), g.Sum(v => v.ValorTotal)))
            .ToList();

        var faturamentoTotal = vendas.Sum(v => v.ValorTotal);
        var quantidade = vendas.Count;

        // Nomes: consulta tenant-bound incluindo inativos (histórico). Venda sem funcionário ->
        // "Não informado" (bucket que mantém a soma dos faturamentos igual ao total).
        var funcionarioIds = vendas
            .Where(v => v.FuncionarioId is not null)
            .Select(v => v.FuncionarioId!.Value)
            .Distinct()
            .ToList();
        var nomes = funcionarioIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Funcionarios.AsNoTracking()
                .Where(f => funcionarioIds.Contains(f.Id))
                .ToDictionaryAsync(f => f.Id, f => f.Nome, cancellationToken);

        var porFuncionario = vendas
            .GroupBy(v => v.FuncionarioId)
            .Select(g => new VendaPorFuncionario(
                g.Key,
                g.Key is { } id ? nomes.GetValueOrDefault(id, "Funcionário removido") : "Não informado",
                g.Count(),
                g.Sum(v => v.ValorTotal),
                VendaLucro.Reconhecido(g),
                g.Sum(v => v.Desconto),
                g.Sum(v => v.ValorTotal) / g.Count()))
            .OrderByDescending(x => x.Faturamento)
            .ToList();

        return new RelatorioVendasResult(
            periodo,
            porDia,
            porForma,
            faturamentoTotal,
            VendaLucro.Reconhecido(vendas),
            vendas.Sum(v => v.Desconto),
            quantidade,
            quantidade == 0 ? 0m : faturamentoTotal / quantidade,
            porFuncionario,
            await AgruparPorProdutoAsync(vendas, cancellationToken));
    }

    /// <summary>
    /// Mix de vendas do mês: uma linha por produto, com quantidade, faturamento, lucro, desconto
    /// e preço médio. Os valores são dos itens — a entrega não é item e não entra aqui, então a
    /// soma das linhas fecha com o faturamento <b>de itens</b>, não com o card de faturamento.
    /// O lucro usa <see cref="VendaLucro.ProporcaoReconhecida"/> por venda, para fiado em aberto
    /// não inflar a coluna.
    /// </summary>
    private async Task<IReadOnlyList<VendaPorProduto>> AgruparPorProdutoAsync(
        IReadOnlyCollection<Venda> vendas, CancellationToken cancellationToken)
    {
        // Projeta cada item junto da fração de lucro reconhecida da sua venda antes de agrupar:
        // o lucro do item é líquido do desconto rateado e o reconhecimento é por venda.
        var itens = vendas
            .SelectMany(v => v.Itens.Select(i => new
            {
                i.ProdutoId,
                i.Quantidade,
                Faturamento = i.ValorTotal - i.DescontoRateado,
                Lucro = i.Lucro * VendaLucro.ProporcaoReconhecida(v),
                i.DescontoRateado,
            }))
            .ToList();

        if (itens.Count == 0)
        {
            return [];
        }

        // Nomes: consulta tenant-bound (inclui inativos, que continuam válidos no histórico).
        var produtoIds = itens.Select(i => i.ProdutoId).Distinct().ToList();
        var nomes = await db.Produtos.AsNoTracking()
            .Where(p => produtoIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Nome, cancellationToken);

        return itens
            .GroupBy(i => i.ProdutoId)
            .Select(g =>
            {
                var quantidade = g.Sum(i => i.Quantidade);
                var faturamento = g.Sum(i => i.Faturamento);
                return new VendaPorProduto(
                    g.Key,
                    nomes.GetValueOrDefault(g.Key, "Produto removido"),
                    quantidade,
                    faturamento,
                    g.Sum(i => i.Lucro),
                    g.Sum(i => i.DescontoRateado),
                    quantidade == 0 ? 0m : faturamento / quantidade);
            })
            .OrderByDescending(p => p.Quantidade)
            .ThenByDescending(p => p.Faturamento)
            .ToList();
    }
}