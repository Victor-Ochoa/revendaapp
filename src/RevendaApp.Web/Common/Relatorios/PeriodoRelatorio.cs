using System.Globalization;

namespace RevendaApp.Web.Common.Relatorios;
/// <summary>
/// Intervalo de datas de Brasília para o relatório de vendas, com o intervalo UTC correspondente.
/// Fonte única do período: nenhum handler monta o intervalo na mão.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Fim"/> é <b>inclusivo</b> (é o dia que a tela mostra) e <see cref="FimUtc"/> é o
/// primeiro instante do dia seguinte, <b>exclusivo</b> — o mesmo critério de
/// <c>ListarVendasPaginadoQuery</c>. Misturar os dois é o erro clássico que inclui ou descarta um
/// dia inteiro de vendas.
/// </para>
/// <para>
/// Diferente de <see cref="PeriodoMes"/>, o intervalo pode cruzar meses e anos; por isso o
/// agrupamento por dia do relatório usa a data (<c>DateOnly</c>), não o número do dia.
/// </para>
/// </remarks>
public readonly record struct PeriodoRelatorio
{
    public PeriodoRelatorio(DateOnly inicio, DateOnly fim)
    {
        if (fim < inicio)
        {
            throw new ArgumentException("O fim do período não pode ser anterior ao início.", nameof(fim));
        }

        Inicio = inicio;
        Fim = fim;
    }

    /// <summary>Primeiro dia do intervalo (inclusivo), no calendário de Brasília.</summary>
    public DateOnly Inicio { get; }

    /// <summary>Último dia do intervalo (inclusivo), no calendário de Brasília.</summary>
    public DateOnly Fim { get; }

    /// <summary>Primeiro instante do intervalo em UTC (00:00 de Brasília do primeiro dia).</summary>
    public DateTime InicioUtc => BrasilTimeZone.ParaUtc(Inicio.ToDateTime(TimeOnly.MinValue));

    /// <summary>Primeiro instante do dia seguinte ao último dia, em UTC — fim <b>exclusivo</b>.</summary>
    public DateTime FimUtc => BrasilTimeZone.ParaUtc(Fim.AddDays(1).ToDateTime(TimeOnly.MinValue));

    /// <summary>Quantidade de dias do intervalo, contando as duas pontas.</summary>
    public int Dias => Fim.DayNumber - Inicio.DayNumber + 1;

    /// <summary>Rótulo pt-BR: uma data quando o período é de um dia, as duas pontas caso contrário.</summary>
    public string Rotulo
    {
        get
        {
            var inicio = Inicio.ToString(FormatoData, CultureInfo.GetCultureInfo("pt-BR"));
            if (Inicio == Fim)
            {
                return inicio;
            }

            return $"{inicio} – {Fim.ToString(FormatoData, CultureInfo.GetCultureInfo("pt-BR"))}";
        }
    }

    private const string FormatoData = "dd/MM/yyyy";

    /// <summary>O dia informado como período (o "hoje" de Brasília de quem chama).</summary>
    public static PeriodoRelatorio Hoje(DateOnly hoje) => new(hoje, hoje);

    /// <summary>
    /// Os últimos <paramref name="dias"/> dias <b>incluindo</b> hoje (7 = hoje + os 6 anteriores),
    /// que é como o operador lê "últimos 7 dias".
    /// </summary>
    public static PeriodoRelatorio UltimosDias(int dias, DateOnly hoje)
    {
        if (dias < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(dias), "A quantidade de dias deve ser pelo menos 1.");
        }

        return new PeriodoRelatorio(hoje.AddDays(-(dias - 1)), hoje);
    }

    /// <summary>Semana do negócio: de segunda a domingo, contendo <paramref name="hoje"/>.</summary>
    public static PeriodoRelatorio SemanaAtual(DateOnly hoje)
    {
        // DayOfWeek traz domingo = 0; deslocar 6 e usar o resto faz segunda = 0.
        var diasDesdeSegunda = ((int)hoje.DayOfWeek + 6) % 7;
        var segunda = hoje.AddDays(-diasDesdeSegunda);
        return new PeriodoRelatorio(segunda, segunda.AddDays(6));
    }

    /// <summary>O mês civil inteiro.</summary>
    public static PeriodoRelatorio DoMes(int ano, int mes) => new(
        new DateOnly(ano, mes, 1),
        new DateOnly(ano, mes, DateTime.DaysInMonth(ano, mes)));
}