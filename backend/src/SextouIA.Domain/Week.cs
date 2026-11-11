namespace SextouIA.Domain;

/// <summary>Semana do SextouIA: de segunda a domingo (week_end - week_start = 6 no banco).</summary>
public static class Week
{
    public static DateOnly StartOf(DateOnly date)
    {
        // DayOfWeek: domingo = 0, segunda = 1 ... sábado = 6. Dias desde a última segunda:
        var daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysSinceMonday);
    }

    public static DateOnly EndOf(DateOnly date) => StartOf(date).AddDays(6);
}
