using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

/// <summary>Atualiza um tipo de despesa. Restrito a administradores.</summary>
public sealed record EditarTipoDespesaCommand(Guid Id, string Nome, VinculoDespesa Vinculo) : ICommand<bool>;