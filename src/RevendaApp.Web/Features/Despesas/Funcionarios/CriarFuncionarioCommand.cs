using Mediator;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

/// <summary>Cadastra um funcionário. Restrito a administradores.</summary>
public sealed record CriarFuncionarioCommand(
    string Nome,
    string Cargo,
    string? Descricao = null,
    string? Foto = null,
    Guid? UsuarioId = null) : ICommand<Guid>;