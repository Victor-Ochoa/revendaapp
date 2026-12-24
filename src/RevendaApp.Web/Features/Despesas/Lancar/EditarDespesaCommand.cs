using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.Lancar;

/// <summary>
/// Atualiza os dados de uma despesa (mesmo que já paga — o lucro é derivado e se recalcula).
/// Restrito a administradores.
/// </summary>
public sealed record EditarDespesaCommand(
    Guid Id,
    string Descricao,
    Guid TipoDespesaId,
    decimal Valor,
    DateOnly DataVencimento,
    Guid? VeiculoId = null,
    Guid? FuncionarioId = null,
    Guid? ProdutoId = null,
    string? Observacao = null) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}