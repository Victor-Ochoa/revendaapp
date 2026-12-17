using RevendaApp.Web.Common.Relatorios;

namespace RevendaApp.UnitTests.Common.Relatorios;

/// <summary>
/// O <see cref="PeriodoRelatorio"/> é a fonte única do intervalo UTC do relatório de vendas. Um erro
/// de um dia aqui inclui ou exclui vendas inteiras: o fim é <b>inclusivo</b> na data de Brasília e
/// vira meia-noite local do dia seguinte, exclusiva, no UTC.
/// </summary>
public class PeriodoRelatorioTests
{
    [Fact]
    public void FimUtc_e_exclusivo_e_cobre_o_ultimo_dia_inteiro()
    {
        var periodo = new PeriodoRelatorio(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // 1º de novembro 00:00 BRT = 03:00 UTC; 1º de dezembro 00:00 BRT = 03:00 UTC (exclusivo).
        Assert.Equal(new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), periodo.InicioUtc);
        Assert.Equal(new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc), periodo.FimUtc);
        Assert.Equal(30, periodo.Dias);
    }

    [Fact]
    public void Periodo_de_um_unico_dia_ainda_cobre_24_horas()
    {
        var periodo = new PeriodoRelatorio(new DateOnly(2026, 11, 5), new DateOnly(2026, 11, 5));

        Assert.Equal(1, periodo.Dias);
        Assert.Equal(new DateTime(2026, 11, 6, 3, 0, 0, DateTimeKind.Utc), periodo.FimUtc);
    }

    [Fact]
    public void Hoje_usa_o_dia_civil_informado()
    {
        var periodo = PeriodoRelatorio.Hoje(new DateOnly(2026, 11, 5));

        Assert.Equal(new DateOnly(2026, 11, 5), periodo.Inicio);
        Assert.Equal(new DateOnly(2026, 11, 5), periodo.Fim);
    }

    [Fact]
    public void UltimosDias_inclui_o_dia_de_hoje()
    {
        var periodo = PeriodoRelatorio.UltimosDias(7, new DateOnly(2026, 11, 5));

        // "Últimos 7 dias" = hoje + os 6 anteriores.
        Assert.Equal(new DateOnly(2026, 10, 30), periodo.Inicio);
        Assert.Equal(new DateOnly(2026, 11, 5), periodo.Fim);
        Assert.Equal(7, periodo.Dias);
    }

    [Fact]
    public void UltimosDias_rejeita_quantidade_invalida()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PeriodoRelatorio.UltimosDias(0, new DateOnly(2026, 11, 5)));
    }

    /// <summary>A semana do negócio começa na segunda-feira (não no domingo do calendário americano).</summary>
    [Fact]
    public void SemanaAtual_vai_de_segunda_a_domingo()
    {
        // 05/11/2026 é uma quinta-feira.
        var periodo = PeriodoRelatorio.SemanaAtual(new DateOnly(2026, 11, 5));

        Assert.Equal(new DateOnly(2026, 11, 2), periodo.Inicio); // segunda
        Assert.Equal(new DateOnly(2026, 11, 8), periodo.Fim);    // domingo
        Assert.Equal(7, periodo.Dias);
    }

    [Fact]
    public void SemanaAtual_de_um_domingo_pertence_a_semana_que_comecou_na_segunda()
    {
        // 08/11/2026 é domingo: a semana ainda é a que começou em 02/11.
        var periodo = PeriodoRelatorio.SemanaAtual(new DateOnly(2026, 11, 8));

        Assert.Equal(new DateOnly(2026, 11, 2), periodo.Inicio);
        Assert.Equal(new DateOnly(2026, 11, 8), periodo.Fim);
    }

    [Fact]
    public void DoMes_cobre_o_mes_civil_inteiro()
    {
        var periodo = PeriodoRelatorio.DoMes(2026, 2);

        Assert.Equal(new DateOnly(2026, 2, 1), periodo.Inicio);
        Assert.Equal(new DateOnly(2026, 2, 28), periodo.Fim);
        Assert.Equal(28, periodo.Dias);
    }

    [Fact]
    public void Fim_antes_do_inicio_lanca()
    {
        Assert.Throws<ArgumentException>(() =>
            new PeriodoRelatorio(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 1)));
    }

    [Fact]
    public void Rotulo_de_um_dia_mostra_apenas_a_data()
    {
        var periodo = new PeriodoRelatorio(new DateOnly(2026, 11, 5), new DateOnly(2026, 11, 5));

        Assert.Equal("05/11/2026", periodo.Rotulo);
    }

    [Fact]
    public void Rotulo_de_intervalo_mostra_as_duas_pontas()
    {
        var periodo = new PeriodoRelatorio(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.Equal("01/11/2026 – 30/11/2026", periodo.Rotulo);
    }

    /// <summary>Um intervalo pode cruzar meses — o relatório precisa dizer isso, não "dia 1".</summary>
    [Fact]
    public void Intervalo_que_cruza_meses_e_aceito()
    {
        var periodo = new PeriodoRelatorio(new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 5));

        Assert.Equal(11, periodo.Dias);
        Assert.Equal(new DateTime(2026, 12, 6, 3, 0, 0, DateTimeKind.Utc), periodo.FimUtc);
    }
}