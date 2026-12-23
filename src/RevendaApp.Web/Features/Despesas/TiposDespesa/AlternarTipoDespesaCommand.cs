using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

/// <summary>Ativa ou inativa um tipo de despesa. Restrito a administradores.</summary>
public sealed record AlternarTipoDespesaCommand(Guid Id) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}