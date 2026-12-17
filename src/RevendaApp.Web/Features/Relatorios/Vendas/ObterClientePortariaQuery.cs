using Mediator;

using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common.Empresas;

namespace RevendaApp.Web.Features.Relatorios.Vendas;

/// <summary>
/// Cliente de portaria da empresa, para rotular o filtro de canal na tela do relatório.
/// Devolve <c>null</c> quando não há portaria configurada.
/// </summary>
/// <remarks>
/// Existe separada do <c>ObterConfigEmpresaQuery</c> (que é a tela de Configurações) porque o
/// relatório é acessível a qualquer usuário da empresa e só precisa do nome; e separada do
/// <see cref="ClientePortaria.ObterIdAsync"/> porque a tela precisa do nome, não do id.
/// </remarks>
public sealed record ObterClientePortariaQuery : IQuery<ClientePortariaDetalhe?>;

/// <summary>Identificação mínima do cliente de portaria (id e nome).</summary>
public sealed record ClientePortariaDetalhe(Guid Id, string Nome);

public sealed class ObterClientePortariaQueryHandler(AppDbContext db, ITenantContext tenant)
    : IQueryHandler<ObterClientePortariaQuery, ClientePortariaDetalhe?>
{
    public async ValueTask<ClientePortariaDetalhe?> Handle(
        ObterClientePortariaQuery query, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("consultar o cliente de portaria");

        var clienteId = await ClientePortaria.ObterIdAsync(db, empresaId, cancellationToken);
        if (clienteId is not { } id)
        {
            return null;
        }

        // Nome via DbSet filtrado: se o cliente for de outra empresa, o filtro devolve vazio e a
        // tela trata como "não configurado" em vez de exibir o nome de outro tenant.
        var nome = await db.Clientes
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => c.Nome)
            .FirstOrDefaultAsync(cancellationToken);

        return nome is null ? null : new ClientePortariaDetalhe(id, nome);
    }
}