namespace RevendaApp.Web.Features.Usuarios.Cadastrar;

/// <summary>
/// Abstração fina sobre o <c>UserManager</c> do Identity para criação de usuário e atribuição de
/// papel, mantendo o <see cref="CadastrarUsuarioCommandHandler"/> testável sem depender de uma
/// classe com muitas dependências (mesmo princípio do <c>IPasswordSignIn</c> do login).
/// </summary>
public interface IUsuarioWriter
{
    /// <summary>Verifica se já existe um usuário com o e-mail informado (case-insensitive).</summary>
    Task<bool> EmailJaUsadoAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>
    /// Conta os usuários <b>ativos</b> vinculados à empresa — a base do limite de usuários do plano.
    /// Usuários inativos não ocupam vaga.
    /// </summary>
    Task<int> ContarUsuariosAtivosAsync(Guid empresaId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cria o usuário com a senha fornecida e o vincula à role indicada, associando-o à empresa
    /// (<paramref name="empresaId"/>) do tenant corrente. Retorna o Id do usuário criado, ou null
    /// com uma descrição de erro em caso de falha do Identity.
    /// </summary>
    Task<(Guid? UsuarioId, string? Erro)> CriarComRoleAsync(
        string nome, string email, string papel, string senha, Guid? empresaId,
        CancellationToken cancellationToken = default);
}