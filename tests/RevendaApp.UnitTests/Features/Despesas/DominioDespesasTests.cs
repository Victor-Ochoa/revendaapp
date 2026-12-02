using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;

namespace RevendaApp.UnitTests.Features.Despesas;

/// <summary>
/// Regras de domínio do módulo de despesas: normalização de placa, validação do mês do IPVA,
/// valor positivo, transições de pagamento e cálculo de status.
/// </summary>
public class DominioDespesasTests
{
    [Fact]
    public void Placa_e_normalizada_para_maiusculas_sem_separadores()
    {
        var veiculo = new Veiculo("abc-1d23", "Fiorino", mesVencimentoIpva: 3);

        Assert.Equal("ABC1D23", veiculo.Placa);
        Assert.True(veiculo.Ativo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Mes_do_ipva_fora_de_1_a_12_lanca(int mes)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new Veiculo("ABC1234", "Fiorino", mes));

    [Fact]
    public void Despesa_exige_valor_positivo()
        => Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Despesa("Luz", Guid.NewGuid(), 0m, new DateOnly(2026, 12, 10)));

    [Fact]
    public void Despesa_paga_e_reaberta_alternam_o_status()
    {
        var despesa = new Despesa("Luz", Guid.NewGuid(), 100m, new DateOnly(2026, 12, 10));

        Assert.Equal(StatusDespesa.EmAberto, despesa.Status(new DateOnly(2026, 12, 1)));
        Assert.Equal(StatusDespesa.Atrasada, despesa.Status(new DateOnly(2026, 12, 11)));

        despesa.Pagar(new DateOnly(2026, 12, 9));
        Assert.True(despesa.EstaPaga);
        Assert.Equal(StatusDespesa.Paga, despesa.Status(new DateOnly(2026, 12, 11)));

        despesa.Reabrir();
        Assert.Null(despesa.DataPagamento);
        Assert.Equal(StatusDespesa.Atrasada, despesa.Status(new DateOnly(2026, 12, 11)));
    }

    [Fact]
    public void Pagar_duas_vezes_lanca()
    {
        var despesa = new Despesa("Luz", Guid.NewGuid(), 100m, new DateOnly(2026, 12, 10));
        despesa.Pagar(new DateOnly(2026, 12, 9));

        Assert.Throws<InvalidOperationException>(() => { despesa.Pagar(new DateOnly(2026, 12, 10)); });
    }

    [Fact]
    public void Excluir_marca_ExcluidaEm()
    {
        var despesa = new Despesa("Luz", Guid.NewGuid(), 100m, new DateOnly(2026, 12, 10));

        despesa.Excluir(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));

        Assert.NotNull(despesa.ExcluidaEm);
    }

    [Fact]
    public void Tipo_despesa_normaliza_nome_para_busca_case_insensitive()
    {
        var tipo = new TipoDespesa("  Conta de Luz ", VinculoDespesa.Nenhum);

        Assert.Equal("Conta de Luz", tipo.Nome);
        Assert.Equal("conta de luz", tipo.NomeNormalizado);
    }
}