using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.Excluir;

/// <summary>Exclusão lógica de uma despesa. Restrito a administradores.</summary>
public sealed record ExcluirDespesaCommand(Guid Id) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}