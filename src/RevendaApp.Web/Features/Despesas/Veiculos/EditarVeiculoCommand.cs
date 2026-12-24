using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

/// <summary>Atualiza os dados de um veículo. Restrito a administradores.</summary>
public sealed record EditarVeiculoCommand(
    Guid Id,
    string Placa,
    string Modelo,
    int MesVencimentoIpva,
    string? Marca = null,
    int? Ano = null,
    string? Observacao = null) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}