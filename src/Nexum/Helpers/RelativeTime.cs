using Nexum.Localization;

namespace Nexum.Helpers;

/// <summary>
/// Formatea una fecha como tiempo relativo legible. Se usa en la lista de sitios recientes de la
/// página de inicio, donde el valor absoluto no aporta y el intervalo sí.
/// </summary>
public static class RelativeTime
{
    public static string Format(DateTime localTime)
    {
        TimeSpan delta = DateTime.Now - localTime;
        if (delta < TimeSpan.Zero)
        {
            // Un reloj desajustado no debe producir textos negativos.
            delta = TimeSpan.Zero;
        }

        if (delta.TotalSeconds < 60)
        {
            return Loc.Get("RelativeNow");
        }

        if (delta.TotalMinutes < 60)
        {
            return Loc.Format("RelativeMinutes", Math.Max(1, (int)delta.TotalMinutes));
        }

        if (delta.TotalHours < 24)
        {
            return Loc.Format("RelativeHours", Math.Max(1, (int)delta.TotalHours));
        }

        // Los días se cuentan por fecha de calendario y no por tramos de 24 horas: así una visita de
        // ayer por la noche y otra de hoy por la mañana no se confunden con "hace 2 días".
        int days = (DateTime.Today - localTime.Date).Days;

        if (days <= 1)
        {
            return Loc.Get("RelativeYesterday");
        }

        if (days < 30)
        {
            return Loc.Format("RelativeDays", days);
        }

        if (days < 365)
        {
            int months = Math.Max(1, days / 30);
            return months == 1 ? Loc.Get("RelativeMonthOne") : Loc.Format("RelativeMonths", months);
        }

        return localTime.ToString("dd/MM/yyyy");
    }
}
