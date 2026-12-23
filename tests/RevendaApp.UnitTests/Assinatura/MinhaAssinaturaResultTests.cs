using RevendaApp.Domain.Enums;
using RevendaApp.Web.Features.Assinatura;

namespace RevendaApp.UnitTests.Assinatura;

/// <summary>
/// <see cref="MinhaAssinaturaResult.PermiteModulo"/> é o que as telas usam para decidir se enviam
/// ou não a query gated. Se ele divergir da matriz de planos, a tela manda a query e o
/// <c>AssinaturaBehavior</c> derruba a página com erro 500 no prerender — o bug que este helper
/// existe para evitar.
/// </summary>
public class MinhaAssinaturaResultTests
{
    private static MinhaAssinaturaResult Resultado(PlanoAssinatura plano) =>
        new(ModoCentral: false, plano, StatusAssinatura.Ativa, VencimentoEm: null, ValorMensal: 0m, Isento: false);

    [Theory]
    [InlineData(PlanoAssinatura.Gratis, ModuloPlano.Vendas, true)]
    [InlineData(PlanoAssinatura.Gratis, ModuloPlano.Fiado, false)]
    [InlineData(PlanoAssinatura.Gratis, ModuloPlano.Vasilhames, false)]
    [InlineData(PlanoAssinatura.Gratis, ModuloPlano.Recorrencia, false)]
    [InlineData(PlanoAssinatura.Gratis, ModuloPlano.RelatorioPeriodo, false)]
    [InlineData(PlanoAssinatura.Gratis, ModuloPlano.Despesas, false)]
    [InlineData(PlanoAssinatura.Prata, ModuloPlano.Fiado, true)]
    [InlineData(PlanoAssinatura.Prata, ModuloPlano.RelatorioPeriodo, true)]
    [InlineData(PlanoAssinatura.Prata, ModuloPlano.Despesas, false)]
    [InlineData(PlanoAssinatura.Ouro, ModuloPlano.Despesas, true)]
    public void PermiteModulo_segue_a_matriz_de_planos(PlanoAssinatura plano, ModuloPlano modulo, bool esperado) =>
        Assert.Equal(esperado, Resultado(plano).PermiteModulo(modulo));

    /// <summary>
    /// Paridade com a fonte única: o resultado não pode divergir de <c>PlanoDefinicao</c> em
    /// nenhum par plano × módulo — é a duplicação dessa regra que produz o furo.
    /// </summary>
    [Fact]
    public void PermiteModulo_e_identico_a_PlanoDefinicao_em_todos_os_pares()
    {
        foreach (var definicao in RevendaApp.Domain.Assinatura.PlanoDefinicao.Todos)
        {
            foreach (var modulo in Enum.GetValues<ModuloPlano>())
            {
                Assert.Equal(definicao.Permite(modulo), Resultado(definicao.Plano).PermiteModulo(modulo));
            }
        }
    }
}