using Mediator;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

/// <summary>Ativa ou inativa um funcionário. Restrito a administradores.</summary>
public sealed record AlternarFuncionarioCommand(Guid Id) : ICommand<bool>;