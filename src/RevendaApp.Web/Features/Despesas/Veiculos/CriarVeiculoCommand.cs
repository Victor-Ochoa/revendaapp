using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.Veiculos;

/// <summary>Cadastra um veículo da empresa. Restrito a administradores.</summary>
public sealed record CriarVeiculoCommand(
    string Placa,
    string Modelo,
    int MesVencimentoIpva,
    string? Marca = null,
    int? Ano = null,
    string? Observacao = null) : ICommand<Guid>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}