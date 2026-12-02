using Mediator;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

/// <summary>Ativa ou inativa um tipo de despesa. Restrito a administradores.</summary>
public sealed record AlternarTipoDespesaCommand(Guid Id) : ICommand<bool>;