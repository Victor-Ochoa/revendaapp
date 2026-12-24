using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Common.Planos;

/// <summary>
/// Regra única do limite de usuários por plano: decide se ainda cabe mais um usuário ativo na
/// empresa. Compartilhada pelo cadastro do admin da empresa e pelo cadastro da central.
/// </summary>
public static class LimiteUsuariosPlano
{
    /// <summary>
    /// Verifica se a empresa pode criar mais um usuário. Devolve <c>null</c> quando pode, ou a
    /// mensagem de recusa quando atingiu o limite do plano.
    /// </summary>
    public static string? Avaliar(PlanoAssinatura plano, int usuariosAtivos)
    {
        var definicao = PlanoDefinicao.Obter(plano);

        if (usuariosAtivos < definicao.LimiteUsuarios)
        {
            return null;
        }

        return definicao.UsuariosIlimitados
            ? null
            : $"O plano {definicao.Nome} permite até {definicao.LimiteUsuarios} usuário(s) ativo(s). "
              + "Inative um usuário ou faça upgrade para adicionar outro.";
    }
}