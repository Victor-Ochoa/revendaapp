using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;

namespace RevendaApp.Web.Common.Empresas;

/// <summary>
/// Fonte única do "cliente de portaria" da empresa (<see cref="Empresa.ClientePortariaId"/>).
/// </summary>
/// <remarks>
/// <para>
/// Existe para que a busca de clientes, as listagens e o relatório de vendas concordem sobre quem é
/// a portaria. Se cada handler lesse o campo por conta própria, bastaria um esquecer o filtro do
/// tenant para a tela mostrar a portaria de outra empresa.
/// </para>
/// <para>
/// A leitura é sempre pelo <c>EmpresaId</c> explícito: a tabela <c>Empresas</c> não tem filtro
/// global, e o id pode vir do tenant ou de um teste. O <c>EmpresaId</c> é o único critério — não
/// há fallback "primeira empresa".
/// </para>
/// </remarks>
public static class ClientePortaria
{
    /// <summary>
    /// Id do cliente de portaria da empresa, ou <c>null</c> quando não configurado (ou quando o
    /// cliente apontado não existe mais na empresa).
    /// </summary>
    public static async Task<Guid?> ObterIdAsync(
        AppDbContext db, Guid empresaId, CancellationToken cancellationToken)
    {
        var configurado = await db.Set<Empresa>()
            .AsNoTracking()
            .Where(e => e.Id == empresaId)
            .Select(e => e.ClientePortariaId)
            .FirstOrDefaultAsync(cancellationToken);

        if (configurado is not { } clienteId)
        {
            return null;
        }

        // O cliente pode ter sido excluído/desativado depois de configurado. Devolver o id mesmo
        // assim faria "Portaria" virar um filtro que não casa com nada (relatório zerado sem
        // explicação); melhor tratar como não configurado. A consulta é tenant-bound de propósito:
        // é também a prova de que o cliente pertence a esta empresa.
        var existe = await db.Clientes
            .AsNoTracking()
            .AnyAsync(c => c.Id == clienteId, cancellationToken);

        return existe ? clienteId : null;
    }
}