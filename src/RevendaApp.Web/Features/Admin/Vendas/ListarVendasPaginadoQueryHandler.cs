using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;

namespace RevendaApp.Web.Features.Admin.Vendas;

/// <summary>
/// Lê a listagem administrativa de vendas (Configurações → Vendas) paginada e mais recente
/// primeiro.
/// </summary>
/// <remarks>
/// <para>
/// <b>Sem carregar os itens:</b> <c>ValorTotal</c>/<c>LucroTotal</c> são propriedades calculadas em
/// memória no agregado, então a consulta projeta os agregados em SQL (<c>Sum</c> sobre
/// <c>Itens</c>). Um <c>Include</c> aqui materializaria o histórico inteiro só para desenhar uma
/// página — exatamente o que a paginação server-side evita.
/// </para>
/// <para>
/// <b>Filtro por período:</b> as datas chegam como dia civil de Brasília (o que a tela mostra) e
/// são convertidas para UTC; <c>Ate</c> inclui o dia inteiro (limite superior = meia-noite local
/// do dia seguinte, exclusivo). O índice <c>IX_Vendas_EmpresaId_DataHora</c> cobre a ordenação.
/// </para>
/// </remarks>
public sealed class ListarVendasPaginadoQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ListarVendasPaginadoQuery, VendasPaginadas>
{
    public async ValueTask<VendasPaginadas> Handle(
        ListarVendasPaginadoQuery query, CancellationToken cancellationToken)
    {
        // Primeira instrução: gestão de vendas é por empresa.
        _ = tenant.EmpresaIdRequerida("listar vendas");

        // Somente vendas ativas (exclusão lógica): excluídas ficam no banco, mas não contam.
        var vendas = db.Vendas
            .AsNoTracking()
            .Where(v => v.ExcluidaEm == null);

        if (query.PeriodoDe is { } de)
        {
            var deUtc = BrasilTimeZone.ParaUtc(de.Date);
            vendas = vendas.Where(v => v.DataHora >= deUtc);
        }

        if (query.PeriodoAte is { } ate)
        {
            var ateUtcExclusivo = BrasilTimeZone.ParaUtc(ate.Date.AddDays(1));
            vendas = vendas.Where(v => v.DataHora < ateUtcExclusivo);
        }

        if (!string.IsNullOrWhiteSpace(query.TermoCliente))
        {
            // Mesmo padrão da busca de clientes: ILIKE parcial, com os curingas escapados.
            // O provider InMemory dos testes não traduz ILike — a busca é provada nos testes
            // de integração contra o Postgres real.
            var padrao = $"%{EscapeLike(query.TermoCliente.Trim())}%";
            vendas = vendas.Where(v => EF.Functions.ILike(v.Cliente!.Nome, padrao, "\\")
                || EF.Functions.ILike(v.Cliente!.Telefone, padrao, "\\"));
        }

        if (query.ClienteId is { } clienteId)
        {
            vendas = vendas.Where(v => v.ClienteId == clienteId);
        }
        else if (query.ClienteIdExcluido is { } clienteIdExcluido)
        {
            // "Todos menos este" (canal Tele-entrega do relatório de vendas).
            vendas = vendas.Where(v => v.ClienteId != clienteIdExcluido);
        }

        if (query.FuncionarioId is { } funcionarioId)
        {
            vendas = vendas.Where(v => v.FuncionarioId == funcionarioId);
        }

        if (query.FormaPagamento is { } forma)
        {
            vendas = vendas.Where(v => v.FormaPagamento == forma);
        }

        if (query.Status is { } status)
        {
            vendas = vendas.Where(v => v.Status == status);
        }

        var pagina = Math.Max(1, query.Pagina);
        var tamanho = Math.Clamp(query.TamanhoPagina, 1, 100);

        // Contagem separada: a página pode vir vazia com total > 0 (página fora do intervalo).
        var total = await vendas.CountAsync(cancellationToken);
        var totalPaginas = total == 0 ? 0 : (int)Math.Ceiling(total / (double)tamanho);

        var linhas = await vendas
            .OrderByDescending(v => v.DataHora)
            .ThenBy(v => v.Id)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho)
            .Select(v => new
            {
                v.Id,
                v.DataHora,
                ClienteNome = v.Cliente != null ? v.Cliente.Nome : string.Empty,
                ClienteTelefone = v.Cliente != null ? v.Cliente.Telefone : null,
                v.FormaPagamento,
                v.Status,
                // ValorTotal = Σ(preço × quantidade) − desconto + entrega (mesma regra do domínio).
                ValorTotal = v.Itens.Sum(i => i.PrecoUnitario * i.Quantidade) - v.Desconto + v.ValorEntrega,
                // LucroTotal = Σ(lucro bruto − desconto rateado) (mesma regra de ItemVenda.Lucro).
                LucroTotal = v.Itens.Sum(i => (i.PrecoUnitario - i.PrecoCustoUnitario) * i.Quantidade - i.DescontoRateado),
                v.Desconto,
                v.ValorEntrega,
                QuantidadeItens = v.Itens.Sum(i => i.Quantidade),
                v.VendedorId,
            })
            .ToListAsync(cancellationToken);

        // Nome do vendedor: o Identity não tem filtro global, então a checagem por empresa é
        // explícita. Uma segunda consulta só para os ids da página evita o N+1.
        var vendedorIds = linhas
            .Where(l => l.VendedorId is not null)
            .Select(l => l.VendedorId!.Value)
            .Distinct()
            .ToArray();

        var nomesVendedores = vendedorIds.Length == 0
            ? new Dictionary<Guid, string?>()
            : await db.Users
                .Where(u => vendedorIds.Contains(u.Id))
                .Select(u => new { u.Id, Nome = u.Nome ?? u.Email })
                .ToDictionaryAsync(u => u.Id, u => u.Nome, cancellationToken);

        var itens = linhas
            .Select(l => new VendaAdminListItem(
                l.Id,
                BrasilTimeZone.ParaBrasilia(l.DataHora),
                l.ClienteNome,
                l.ClienteTelefone,
                l.FormaPagamento,
                l.Status,
                l.ValorTotal,
                l.LucroTotal,
                l.Desconto,
                l.ValorEntrega,
                l.QuantidadeItens,
                l.VendedorId is { } vid ? nomesVendedores.GetValueOrDefault(vid) : null))
            .ToList();

        return new VendasPaginadas(itens, total, totalPaginas);
    }

    /// <summary>Escapa caracteres curinga de LIKE (%) e underline (_) para busca literal.</summary>
    private static string EscapeLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}