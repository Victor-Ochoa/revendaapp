using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Enums;

namespace RevendaApp.UnitTests.Assinatura;

/// <summary>
/// A central precisa enxergar quem está a vencer antes de vencer, para cobrar a tempo. A janela de
/// antecedência é regra de negócio: fica num helper único para o aviso, o filtro e a ordenação da
/// listagem não divergirem.
/// </summary>
public class AvisoCobrancaTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 21);

    [Fact]
    public void Assinatura_vencida_exige_cobranca()
    {
        var aviso = AvisoCobrancaHelper.Avaliar(
            PlanoAssinatura.Prata, vencimentoEm: Hoje.AddDays(-40), isento: false, Hoje);

        Assert.Equal(AvisoCobranca.Vencida, aviso);
    }

    [Fact]
    public void Assinatura_em_carencia_exige_cobranca()
    {
        var aviso = AvisoCobrancaHelper.Avaliar(
            PlanoAssinatura.Prata, vencimentoEm: Hoje.AddDays(-3), isento: false, Hoje);

        Assert.Equal(AvisoCobranca.Vencida, aviso);
    }

    [Fact]
    public void Assinatura_dentro_da_janela_de_aviso_esta_a_vencer()
    {
        var aviso = AvisoCobrancaHelper.Avaliar(
            PlanoAssinatura.Prata,
            vencimentoEm: Hoje.AddDays(AvisoCobrancaHelper.DiasDeAviso),
            isento: false,
            Hoje);

        Assert.Equal(AvisoCobranca.AVencer, aviso);
    }

    [Fact]
    public void Assinatura_vencendo_hoje_esta_a_vencer()
    {
        var aviso = AvisoCobrancaHelper.Avaliar(
            PlanoAssinatura.Prata, vencimentoEm: Hoje, isento: false, Hoje);

        Assert.Equal(AvisoCobranca.AVencer, aviso);
    }

    [Fact]
    public void Assinatura_fora_da_janela_nao_gera_aviso()
    {
        var aviso = AvisoCobrancaHelper.Avaliar(
            PlanoAssinatura.Prata,
            vencimentoEm: Hoje.AddDays(AvisoCobrancaHelper.DiasDeAviso + 1),
            isento: false,
            Hoje);

        Assert.Equal(AvisoCobranca.Nenhum, aviso);
    }

    [Fact]
    public void Plano_gratis_nunca_gera_aviso()
    {
        // Grátis não tem vencimento nem cobrança: avisar seria ruído permanente na central.
        var aviso = AvisoCobrancaHelper.Avaliar(
            PlanoAssinatura.Gratis, vencimentoEm: Hoje.AddDays(-100), isento: false, Hoje);

        Assert.Equal(AvisoCobranca.Nenhum, aviso);
    }

    [Fact]
    public void Empresa_isenta_nunca_gera_aviso()
    {
        var aviso = AvisoCobrancaHelper.Avaliar(
            PlanoAssinatura.Ouro, vencimentoEm: Hoje.AddYears(-1), isento: true, Hoje);

        Assert.Equal(AvisoCobranca.Nenhum, aviso);
    }

    [Fact]
    public void Plano_pago_sem_vencimento_nao_gera_aviso()
    {
        var aviso = AvisoCobrancaHelper.Avaliar(
            PlanoAssinatura.Prata, vencimentoEm: null, isento: false, Hoje);

        Assert.Equal(AvisoCobranca.Nenhum, aviso);
    }

    [Fact]
    public void Dias_restantes_conta_a_distancia_ate_o_vencimento()
    {
        var dias = AvisoCobrancaHelper.DiasRestantes(vencimentoEm: Hoje.AddDays(5), Hoje);

        Assert.Equal(5, dias);
    }

    [Fact]
    public void Dias_restantes_fica_negativo_quando_ja_venceu()
    {
        var dias = AvisoCobrancaHelper.DiasRestantes(vencimentoEm: Hoje.AddDays(-4), Hoje);

        Assert.Equal(-4, dias);
    }

    [Fact]
    public void Dias_restantes_de_assinatura_sem_vencimento_e_nulo()
    {
        Assert.Null(AvisoCobrancaHelper.DiasRestantes(vencimentoEm: null, Hoje));
    }
}