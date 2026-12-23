using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

/// <summary>Atualiza um tipo de despesa. Restrito a administradores.</summary>
public sealed record EditarTipoDespesaCommand(Guid Id, string Nome, VinculoDespesa Vinculo) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}