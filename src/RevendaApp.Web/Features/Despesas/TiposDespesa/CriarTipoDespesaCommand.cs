using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

/// <summary>Cadastra um tipo de despesa. Restrito a administradores.</summary>
public sealed record CriarTipoDespesaCommand(string Nome, VinculoDespesa Vinculo) : ICommand<Guid>;