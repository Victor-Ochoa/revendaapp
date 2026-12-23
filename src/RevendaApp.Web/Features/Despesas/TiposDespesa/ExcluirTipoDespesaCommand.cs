using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

/// <summary>
/// Exclui um tipo de despesa sem uso. Devolve <c>false</c> quando o tipo não existe, é padrão ou
/// está em uso (nesses casos, oriente o usuário a desativá-lo). Restrito a administradores.
/// </summary>
public sealed record ExcluirTipoDespesaCommand(Guid Id) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}