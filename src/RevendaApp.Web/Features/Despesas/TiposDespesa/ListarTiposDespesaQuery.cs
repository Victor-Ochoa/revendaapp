using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

/// <summary>Lista os tipos de despesa da empresa. Por padrão só os ativos.</summary>
public sealed record ListarTiposDespesaQuery(bool IncluirInativos = false)
    : IQuery<IReadOnlyList<TipoDespesaListItem>>;

public sealed record TipoDespesaListItem(
    Guid Id,
    string Nome,
    VinculoDespesa Vinculo,
    bool Ativo,
    bool Padrao);