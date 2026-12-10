using Mediator;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

/// <summary>Lista os funcionários da empresa. Por padrão só os ativos.</summary>
public sealed record ListarFuncionariosQuery(bool IncluirInativos = false)
    : IQuery<IReadOnlyList<FuncionarioListItem>>;

public sealed record FuncionarioListItem(
    Guid Id,
    string Nome,
    string Cargo,
    string? Foto,
    Guid? UsuarioId,
    string? UsuarioEmail,
    bool Ativo,
    string? Descricao = null,
    TimeOnly? HoraInicioTurno = null,
    TimeOnly? HoraFimTurno = null,
    bool EhUsuarioAtual = false);