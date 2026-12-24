using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Enums;

namespace RevendaApp.UnitTests.Assinatura;

/// <summary>
/// A regra de status da assinatura é <b>derivada</b> e é o que decide se a empresa pode escrever.
/// Estes testes fixam as fronteiras (vencimento, carência) porque um dia de erro aqui bloqueia (ou
/// libera) a operação de um cliente inteiro.
/// </summary>
public class StatusAssinaturaHelperTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 21);

    [Fact]
    public void Plano_gratis_e_sempre_ativo_mesmo_com_vencimento_no_passado()
    {
        var status = StatusAssinaturaHelper.Calcular(
            PlanoAssinatura.Gratis, vencimentoEm: Hoje.AddDays(-100), isento: false, Hoje);

        Assert.Equal(StatusAssinatura.Ativa, status);
    }

    [Fact]
    public void Empresa_isenta_nunca_vence()
    {
        var status = StatusAssinaturaHelper.Calcular(
            PlanoAssinatura.Ouro, vencimentoEm: Hoje.AddYears(-2), isento: true, Hoje);

        Assert.Equal(StatusAssinatura.Isenta, status);
    }

    [Fact]
    public void Plano_pago_sem_vencimento_esta_ativo()
    {
        var status = StatusAssinaturaHelper.Calcular(
            PlanoAssinatura.Prata, vencimentoEm: null, isento: false, Hoje);

        Assert.Equal(StatusAssinatura.Ativa, status);
    }

    [Fact]
    public void Vencimento_no_futuro_esta_ativo()
    {
        var status = StatusAssinaturaHelper.Calcular(
            PlanoAssinatura.Prata, vencimentoEm: Hoje.AddDays(1), isento: false, Hoje);

        Assert.Equal(StatusAssinatura.Ativa, status);
    }

    [Fact]
    public void Vencimento_hoje_ainda_esta_ativo()
    {
        var status = StatusAssinaturaHelper.Calcular(
            PlanoAssinatura.Prata, vencimentoEm: Hoje, isento: false, Hoje);

        Assert.Equal(StatusAssinatura.Ativa, status);
    }

    [Fact]
    public void Um_dia_vencido_entra_em_carencia()
    {
        var status = StatusAssinaturaHelper.Calcular(
            PlanoAssinatura.Prata, vencimentoEm: Hoje.AddDays(-1), isento: false, Hoje);

        Assert.Equal(StatusAssinatura.EmCarencia, status);
    }

    [Fact]
    public void Ultimo_dia_da_carencia_continua_em_carencia()
    {
        var status = StatusAssinaturaHelper.Calcular(
            PlanoAssinatura.Prata,
            vencimentoEm: Hoje.AddDays(-StatusAssinaturaHelper.DiasDeCarencia),
            isento: false,
            Hoje);

        Assert.Equal(StatusAssinatura.EmCarencia, status);
    }

    [Fact]
    public void Um_dia_apos_a_carencia_esta_vencida()
    {
        var status = StatusAssinaturaHelper.Calcular(
            PlanoAssinatura.Prata,
            vencimentoEm: Hoje.AddDays(-StatusAssinaturaHelper.DiasDeCarencia - 1),
            isento: false,
            Hoje);

        Assert.Equal(StatusAssinatura.Vencida, status);
    }
}