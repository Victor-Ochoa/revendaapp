using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Enums;

namespace RevendaApp.UnitTests.Assinatura;

/// <summary>
/// A tabela de planos é a fonte única de "o que cada plano libera". Estes testes travam o contrato
/// comercial: se alguém mexer na matriz sem querer, o teste falha e obriga a decisão consciente.
/// </summary>
public class PlanoDefinicaoTests
{
    [Fact]
    public void Gratis_libera_so_o_basico()
    {
        var definicao = PlanoDefinicao.Obter(PlanoAssinatura.Gratis);

        Assert.True(definicao.Permite(ModuloPlano.Vendas));
        Assert.True(definicao.Permite(ModuloPlano.Clientes));
        Assert.True(definicao.Permite(ModuloPlano.Estoque));
        Assert.True(definicao.Permite(ModuloPlano.Dashboard));

        Assert.False(definicao.Permite(ModuloPlano.Fiado));
        Assert.False(definicao.Permite(ModuloPlano.Vasilhames));
        Assert.False(definicao.Permite(ModuloPlano.Recorrencia));
        Assert.False(definicao.Permite(ModuloPlano.RelatorioPeriodo));
        Assert.False(definicao.Permite(ModuloPlano.Despesas));
        Assert.False(definicao.Permite(ModuloPlano.ClientePortaria));
    }

    [Fact]
    public void Prata_acrescenta_fiado_vasilhames_recorrencia_e_relatorio()
    {
        var definicao = PlanoDefinicao.Obter(PlanoAssinatura.Prata);

        Assert.True(definicao.Permite(ModuloPlano.Fiado));
        Assert.True(definicao.Permite(ModuloPlano.Vasilhames));
        Assert.True(definicao.Permite(ModuloPlano.Recorrencia));
        Assert.True(definicao.Permite(ModuloPlano.RelatorioPeriodo));

        Assert.False(definicao.Permite(ModuloPlano.Despesas));
        Assert.False(definicao.Permite(ModuloPlano.ClientePortaria));
    }

    [Fact]
    public void Ouro_libera_tudo()
    {
        var definicao = PlanoDefinicao.Obter(PlanoAssinatura.Ouro);

        Assert.All(Enum.GetValues<ModuloPlano>(), modulo => Assert.True(definicao.Permite(modulo)));
    }

    [Theory]
    [InlineData(PlanoAssinatura.Gratis, 1)]
    [InlineData(PlanoAssinatura.Prata, 3)]
    [InlineData(PlanoAssinatura.Ouro, int.MaxValue)]
    public void Limite_de_usuarios_por_plano(PlanoAssinatura plano, int esperado)
    {
        Assert.Equal(esperado, PlanoDefinicao.Obter(plano).LimiteUsuarios);
    }

    [Theory]
    [InlineData(PlanoAssinatura.Gratis, 0)]
    [InlineData(PlanoAssinatura.Prata, 49)]
    [InlineData(PlanoAssinatura.Ouro, 99)]
    public void Preco_de_referencia_por_plano(PlanoAssinatura plano, int esperado)
    {
        Assert.Equal(esperado, PlanoDefinicao.Obter(plano).PrecoMensal);
    }

    [Fact]
    public void Rotulo_de_cada_plano_esta_em_portugues()
    {
        Assert.Equal("Grátis", PlanoDefinicao.Obter(PlanoAssinatura.Gratis).Nome);
        Assert.Equal("Prata", PlanoDefinicao.Obter(PlanoAssinatura.Prata).Nome);
        Assert.Equal("Ouro", PlanoDefinicao.Obter(PlanoAssinatura.Ouro).Nome);
    }
}