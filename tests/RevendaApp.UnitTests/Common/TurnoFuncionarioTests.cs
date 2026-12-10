using RevendaApp.Web.Common.Funcionarios;

namespace RevendaApp.UnitTests.Common;

public class TurnoFuncionarioTests
{
    private static readonly TimeOnly Inicio = new(8, 0);
    private static readonly TimeOnly Fim = new(18, 0);

    [Theory]
    [InlineData(8, 0, true)]    // borda de início: dentro
    [InlineData(12, 0, true)]
    [InlineData(17, 59, true)]
    [InlineData(18, 0, false)]  // borda de fim: fora
    [InlineData(7, 59, false)]
    [InlineData(23, 0, false)]
    public void Turno_normal_respeita_intervalo(int h, int m, bool esperado) =>
        Assert.Equal(esperado, TurnoFuncionario.EstaAtivoAgora(Inicio, Fim, new TimeOnly(h, m)));

    // Turno noturno 18:00 -> 02:00 cruza a meia-noite.
    [Theory]
    [InlineData(18, 0, true)]
    [InlineData(23, 30, true)]
    [InlineData(0, 30, true)]
    [InlineData(1, 59, true)]
    [InlineData(2, 0, false)]
    [InlineData(17, 59, false)]
    [InlineData(12, 0, false)]
    public void Turno_noturno_cruza_a_meia_noite(int h, int m, bool esperado) =>
        Assert.Equal(esperado, TurnoFuncionario.EstaAtivoAgora(new TimeOnly(18, 0), new TimeOnly(2, 0), new TimeOnly(h, m)));

    [Fact]
    public void Sem_turno_nao_esta_ativo()
    {
        Assert.False(TurnoFuncionario.EstaAtivoAgora(null, null, new TimeOnly(12, 0)));
        Assert.False(TurnoFuncionario.EstaAtivoAgora(new TimeOnly(8, 0), null, new TimeOnly(12, 0)));
        Assert.False(TurnoFuncionario.EstaAtivoAgora(null, new TimeOnly(18, 0), new TimeOnly(12, 0)));
    }
}