using RevendaApp.Domain.Entities;

namespace RevendaApp.UnitTests.Domain;

public class FuncionarioTurnoTests
{
    [Fact]
    public void DefinirTurno_grava_inicio_e_fim()
    {
        var f = new Funcionario("Ana", "Atendente");
        f.DefinirTurno(new TimeOnly(8, 0), new TimeOnly(18, 0));
        Assert.Equal(new TimeOnly(8, 0), f.HoraInicioTurno);
        Assert.Equal(new TimeOnly(18, 0), f.HoraFimTurno);
    }

    [Fact]
    public void DefinirTurno_sem_horarios_limpa_o_turno()
    {
        var f = new Funcionario("Ana", "Atendente");
        f.DefinirTurno(new TimeOnly(8, 0), new TimeOnly(18, 0));
        f.DefinirTurno(null, null);
        Assert.Null(f.HoraInicioTurno);
        Assert.Null(f.HoraFimTurno);
    }

    [Fact]
    public void DefinirTurno_com_apenas_um_horario_lanca()
    {
        var f = new Funcionario("Ana", "Atendente");
        Assert.Throws<ArgumentException>(() => f.DefinirTurno(new TimeOnly(8, 0), null));
        Assert.Throws<ArgumentException>(() => f.DefinirTurno(null, new TimeOnly(18, 0)));
    }

    [Fact]
    public void DefinirTurno_com_inicio_igual_ao_fim_lanca()
    {
        var f = new Funcionario("Ana", "Atendente");
        Assert.Throws<ArgumentException>(() => f.DefinirTurno(new TimeOnly(8, 0), new TimeOnly(8, 0)));
    }
}