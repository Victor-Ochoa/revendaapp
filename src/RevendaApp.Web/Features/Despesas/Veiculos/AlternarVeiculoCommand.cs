using Mediator;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

/// <summary>Ativa ou inativa um veículo. Restrito a administradores.</summary>
public sealed record AlternarVeiculoCommand(Guid Id) : ICommand<bool>;