using Mediator;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

/// <summary>
/// Lista os funcionários da empresa. Por padrão só os ativos. Com <see cref="ParaVenda"/>,
/// prioriza quem está no turno agora e marca o funcionário vinculado ao usuário logado.
/// </summary>
public sealed record ListarFuncionariosQuery(bool IncluirInativos = false, bool ParaVenda = false)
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