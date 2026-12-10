using Mediator;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

/// <summary>Atualiza os dados de um funcionário. Restrito a administradores.</summary>
public sealed record EditarFuncionarioCommand(
    Guid Id,
    string Nome,
    string Cargo,
    string? Descricao = null,
    string? Foto = null,
    Guid? UsuarioId = null,
    TimeOnly? HoraInicioTurno = null,
    TimeOnly? HoraFimTurno = null) : ICommand<bool>;