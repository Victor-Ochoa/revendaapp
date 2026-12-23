using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

/// <summary>Ativa ou inativa um veículo. Restrito a administradores.</summary>
public sealed record AlternarVeiculoCommand(Guid Id) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}