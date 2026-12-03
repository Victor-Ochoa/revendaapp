using Mediator;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

/// <summary>Lista os veículos da empresa. Por padrão só os ativos.</summary>
public sealed record ListarVeiculosQuery(bool IncluirInativos = false)
    : IQuery<IReadOnlyList<VeiculoListItem>>;

public sealed record VeiculoListItem(
    Guid Id,
    string Placa,
    string Modelo,
    string? Marca,
    int? Ano,
    int MesVencimentoIpva,
    bool Ativo,
    string? Observacao = null);