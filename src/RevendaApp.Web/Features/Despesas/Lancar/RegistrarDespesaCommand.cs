using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.Lancar;

/// <summary>
/// Lança uma despesa. Pode nascer em aberto (só vencimento) ou já paga
/// (<paramref name="DataPagamento"/> preenchida). Restrito a administradores.
/// </summary>
public sealed record RegistrarDespesaCommand(
    string Descricao,
    Guid TipoDespesaId,
    decimal Valor,
    DateOnly DataVencimento,
    DateOnly? DataPagamento = null,
    Guid? VeiculoId = null,
    Guid? FuncionarioId = null,
    Guid? ProdutoId = null,
    string? Observacao = null) : ICommand<Guid>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}