using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.UnitTests.Assinatura;

/// <summary>
/// O limite de usuários é o único item da matriz que não é "liga/desliga" — é uma contagem, e um
/// erro de fronteira (permitir o 2º usuário no Grátis) é receita perdida silenciosa.
/// </summary>
public class LimiteUsuariosPlanoTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    public void Gratis_permite_apenas_um_usuario_ativo(int ativos, bool bloqueado)
    {
        var mensagem = LimiteUsuariosPlano.Avaliar(PlanoAssinatura.Gratis, ativos);

        Assert.Equal(bloqueado, mensagem is not null);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void Prata_permite_ate_tres_usuarios_ativos(int ativos, bool bloqueado)
    {
        var mensagem = LimiteUsuariosPlano.Avaliar(PlanoAssinatura.Prata, ativos);

        Assert.Equal(bloqueado, mensagem is not null);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(50, false)]
    [InlineData(10_000, false)]
    public void Ouro_nao_tem_limite(int ativos, bool bloqueado)
    {
        var mensagem = LimiteUsuariosPlano.Avaliar(PlanoAssinatura.Ouro, ativos);

        Assert.Equal(bloqueado, mensagem is not null);
    }

    [Fact]
    public void Mensagem_de_bloqueio_cita_o_plano_e_o_limite()
    {
        var mensagem = LimiteUsuariosPlano.Avaliar(PlanoAssinatura.Prata, 3);

        Assert.NotNull(mensagem);
        Assert.Contains("Prata", mensagem);
        Assert.Contains("3", mensagem);
    }
}