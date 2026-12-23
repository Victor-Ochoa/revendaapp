using RevendaApp.Domain.Entities;

namespace RevendaApp.UnitTests.Domain;

public class FaturaAssinaturaTests
{
    [Fact]
    public void Fatura_nasce_em_aberto_sem_data_de_pagamento()
    {
        var empresaId = Guid.NewGuid();

        var fatura = new FaturaAssinatura(empresaId, "2027-01", 49m, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc));

        Assert.NotEqual(Guid.Empty, fatura.Id);
        Assert.Equal(empresaId, fatura.EmpresaId);
        Assert.Equal("2027-01", fatura.Competencia);
        Assert.Equal(49m, fatura.Valor);
        Assert.Null(fatura.PagoEm);
    }

    [Fact]
    public void Fatura_RegistrarPagamento_preenche_a_data_e_preserva_o_resto()
    {
        var fatura = new FaturaAssinatura(Guid.NewGuid(), "2027-01", 49m, DateTime.UtcNow);
        var pagoEm = new DateTime(2027, 1, 8, 12, 0, 0, DateTimeKind.Utc);

        fatura.RegistrarPagamento(pagoEm);

        Assert.Equal(pagoEm, fatura.PagoEm);
        Assert.Equal("2027-01", fatura.Competencia);
        Assert.Equal(49m, fatura.Valor);
    }

    [Fact]
    public void Fatura_RegistrarPagamento_duas_vezes_e_idempotente()
    {
        var fatura = new FaturaAssinatura(Guid.NewGuid(), "2027-01", 49m, DateTime.UtcNow);
        var primeiro = new DateTime(2027, 1, 8, 12, 0, 0, DateTimeKind.Utc);

        fatura.RegistrarPagamento(primeiro);
        fatura.RegistrarPagamento(primeiro.AddDays(1));

        Assert.Equal(primeiro, fatura.PagoEm);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Fatura_lanca_quando_competencia_vazia(string competencia)
    {
        Assert.Throws<ArgumentException>(
            () => new FaturaAssinatura(Guid.NewGuid(), competencia, 49m, DateTime.UtcNow));
    }

    [Fact]
    public void Fatura_lanca_quando_empresa_vazia()
    {
        Assert.Throws<ArgumentException>(
            () => new FaturaAssinatura(Guid.Empty, "2027-01", 49m, DateTime.UtcNow));
    }

    [Fact]
    public void Fatura_lanca_quando_valor_negativo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new FaturaAssinatura(Guid.NewGuid(), "2027-01", -1m, DateTime.UtcNow));
    }
}