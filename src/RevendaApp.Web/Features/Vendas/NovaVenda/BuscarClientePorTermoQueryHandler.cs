using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Empresas;

namespace RevendaApp.Web.Features.Vendas.NovaVenda;

public sealed class BuscarClientePorTermoQueryHandler(AppDbContext db, ITenantContext tenant) : IQueryHandler<BuscarClientePorTermoQuery, IReadOnlyList<ClienteSugestao>>
{
    public async ValueTask<IReadOnlyList<ClienteSugestao>> Handle(BuscarClientePorTermoQuery query, CancellationToken cancellationToken)
    {
        // Exige empresa selecionada (autocomplete só busca clientes da empresa).
        var empresaId = tenant.EmpresaIdRequerida("buscar cliente");

        var termo = query.Termo.Trim();
        if (termo.Length == 0)
        {
            // Termo vazio: devolve o cliente de portaria para ele já aparecer na abertura do
            // autocomplete da Nova Venda. Sem portaria configurada, mantém o comportamento
            // anterior (nada) — o autocomplete continua exibindo só a opção "Novo cliente".
            return await BuscarPortariaAsync(empresaId, cancellationToken);
        }

        // O cliente de portaria vem primeiro na ordenação (o operador o procura primeiro); o
        // desempate continua sendo o nome.
        var portariaId = await ClientePortaria.ObterIdAsync(db, empresaId, cancellationToken);

        // Busca parcial e case-insensitive por nome, telefone ou endereço usando ILIKE do
        // Postgres (EF.Functions.ILike). O backslash "\" é passado como escapeCharacter para
        // que os curingas de LIKE escapados por EscapeLike (%, _) sejam tratados como literal.
        // Sem o escape explícito, o Npgsql gera "ILIKE ... ESCAPE ''" e o "\" não escapa nada.
        // Ordena com a portaria na frente e limita aos 10 primeiros para o autocomplete.
        var padrao = $"%{EscapeLike(termo)}%";
        var clientes = await db.Clientes
            .Where(c => EF.Functions.ILike(c.Nome, padrao, "\\")
                || EF.Functions.ILike(c.Telefone, padrao, "\\")
                || EF.Functions.ILike(c.Endereco, padrao, "\\"))
            .OrderByDescending(c => c.Id == portariaId)
            .ThenBy(c => c.Nome)
            .Take(10)
            .Select(c => new { c.Id, c.Nome, c.Telefone, c.Endereco, c.SaldoDevedor })
            .ToListAsync(cancellationToken);

        // Valor de entrega da venda mais recente de cada cliente (0 se ainda não houve venda ou se a
        // última venda não teve entrega) — usado para sugerir o campo na tela de nova venda. Uma
        // única query agrupada evita o N+1 do loop anterior (1 query por cliente no autocomplete).
        var ultimasEntregas = await VendaQueries.ObtemUltimaEntregaPorClienteAsync(
            db, clientes.Select(c => c.Id), cancellationToken);

        return clientes
            .Select(c => new ClienteSugestao(
                c.Id, c.Nome, c.Telefone, c.Endereco, c.SaldoDevedor,
                ultimasEntregas.GetValueOrDefault(c.Id)))
            .ToList();
    }

    /// <summary>
    /// O cliente de portaria, já no formato de sugestão (com o valor de entrega da última venda),
    /// para o termo vazio. Reusa <see cref="ObterClienteParaVendaQueryHandler"/> para o valor de
    /// entrega sair da mesma consulta usada pela pré-seleção.
    /// </summary>
    private async Task<IReadOnlyList<ClienteSugestao>> BuscarPortariaAsync(
        Guid empresaId, CancellationToken cancellationToken)
    {
        var portariaId = await ClientePortaria.ObterIdAsync(db, empresaId, cancellationToken);
        if (portariaId is not { } id)
        {
            return [];
        }

        var sugestao = await new ObterClienteParaVendaQueryHandler(db, tenant)
            .Handle(new ObterClienteParaVendaQuery(id), cancellationToken);

        return sugestao is null ? [] : [sugestao];
    }

    /// <summary>Escapa caracteres curinga de LIKE (%) e underline (_) para busca literal.</summary>
    private static string EscapeLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}