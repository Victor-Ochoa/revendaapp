using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure;
using RevendaApp.Web.Common.Despesas;

namespace RevendaApp.Web.Features.Despesas.Lancar;

/// <summary>
/// Validações compartilhadas entre lançar e editar despesa: o tipo pertence à empresa (DbSet
/// filtrado), o vínculo informado é compatível com o tipo e o cadastro vinculado existe na empresa.
/// </summary>
internal static class DespesaComandoComum
{
    public static async Task<TipoDespesa> ObterTipoAsync(
        AppDbContext db, Guid tipoDespesaId, CancellationToken cancellationToken)
    {
        var tipo = await db.TiposDespesa
            .FirstOrDefaultAsync(t => t.Id == tipoDespesaId, cancellationToken);

        return tipo ?? throw new InvalidOperationException("Tipo de despesa não encontrado.");
    }

    public static async Task ValidarVinculoAsync(
        AppDbContext db,
        TipoDespesa tipo,
        Guid? veiculoId,
        Guid? funcionarioId,
        Guid? produtoId,
        CancellationToken cancellationToken)
    {
        if (!VinculoDespesaHelper.Compatível(tipo.Vinculo, veiculoId, funcionarioId, produtoId))
        {
            throw new InvalidOperationException(
                $"O tipo de despesa \"{tipo.Nome}\" exige um vínculo do tipo {VinculoDespesaHelper.Rotulo(tipo.Vinculo)}.");
        }

        if (veiculoId is { } v && !await db.Veiculos.AnyAsync(x => x.Id == v, cancellationToken))
        {
            throw new InvalidOperationException("Veículo não encontrado.");
        }

        if (funcionarioId is { } f && !await db.Funcionarios.AnyAsync(x => x.Id == f, cancellationToken))
        {
            throw new InvalidOperationException("Funcionário não encontrado.");
        }

        if (produtoId is { } p && !await db.Produtos.AnyAsync(x => x.Id == p, cancellationToken))
        {
            throw new InvalidOperationException("Produto não encontrado.");
        }
    }
}