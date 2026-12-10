namespace RevendaApp.Web.Common.Funcionarios;

/// <summary>
/// Regra única de "o funcionário está no turno agora". Suporta turno que cruza a meia-noite
/// (ex.: 18:00 → 02:00). Sem turno definido, nunca está no turno.
/// </summary>
internal static class TurnoFuncionario
{
    public static bool EstaAtivoAgora(TimeOnly? inicio, TimeOnly? fim, TimeOnly agora)
    {
        if (inicio is not { } i || fim is not { } f)
        {
            return false;
        }

        // Turno normal: [inicio, fim). Turno noturno: [inicio, 24h) ∪ [00:00, fim).
        return i < f
            ? agora >= i && agora < f
            : agora >= i || agora < f;
    }
}