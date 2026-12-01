using System.Globalization;

namespace TakenPlanner.Core;

public enum RecurrenceType { None, Daily, Weekly, Monthly, Yearly }

public enum RecurrenceMode
{
    /// <summary>Volgende datum wordt berekend vanaf de geplande datum (vast schema).</summary>
    FixedSchedule,
    /// <summary>Volgende datum wordt berekend vanaf de datum van gereedmelding.</summary>
    AfterCompletion
}

public class Recurrence
{
    public RecurrenceType Type { get; set; } = RecurrenceType.None;
    public int Interval { get; set; } = 1;
    /// <summary>Alleen voor wekelijks. Leeg = zelfde weekdag als de geplande datum.</summary>
    public List<DayOfWeek> DaysOfWeek { get; set; } = new();
    public RecurrenceMode Mode { get; set; } = RecurrenceMode.FixedSchedule;
    /// <summary>Dag van de maand voor maandelijkse/jaarlijkse herhaling (onthoudt bv. de 31e ook na februari).</summary>
    public int AnchorDay { get; set; }
    public DateTime? EndDate { get; set; }

    public bool IsRecurring => Type != RecurrenceType.None;

    /// <summary>
    /// Berekent de volgende datum na <paramref name="current"/>. Geeft null als er geen volgende keer is.
    /// </summary>
    public DateTime? Next(DateTime current)
    {
        current = current.Date;
        int interval = Math.Max(1, Interval);
        DateTime next;
        switch (Type)
        {
            case RecurrenceType.None:
                return null;
            case RecurrenceType.Daily:
                next = current.AddDays(interval);
                break;
            case RecurrenceType.Weekly:
                next = NextWeekly(current, interval);
                break;
            case RecurrenceType.Monthly:
                next = AddMonthsAnchored(current, interval);
                break;
            case RecurrenceType.Yearly:
                next = AddMonthsAnchored(current, 12 * interval);
                break;
            default:
                return null;
        }
        if (EndDate.HasValue && next > EndDate.Value.Date) return null;
        return next;
    }

    /// <summary>Geeft de eerstvolgende <paramref name="count"/> datums vanaf (en inclusief) <paramref name="start"/>.</summary>
    public IEnumerable<DateTime> Preview(DateTime start, int count)
    {
        DateTime? d = start.Date;
        for (int i = 0; i < count && d.HasValue; i++)
        {
            yield return d.Value;
            d = Next(d.Value);
        }
    }

    private DateTime NextWeekly(DateTime current, int interval)
    {
        if (DaysOfWeek.Count == 0)
            return current.AddDays(7 * interval);

        DateTime week = WeekStart(current);
        // Eerst de rest van de huidige week, daarna steeds 'interval' weken verder.
        for (int w = 0; w < 520; w++)
        {
            DateTime weekStart = week.AddDays(7 * interval * w);
            for (int i = 0; i < 7; i++)
            {
                DateTime d = weekStart.AddDays(i);
                if (d > current && DaysOfWeek.Contains(d.DayOfWeek))
                    return d;
            }
        }
        return current.AddDays(7 * interval);
    }

    private DateTime AddMonthsAnchored(DateTime current, int months)
    {
        int anchor = AnchorDay is >= 1 and <= 31 ? AnchorDay : current.Day;
        DateTime firstOfMonth = new DateTime(current.Year, current.Month, 1).AddMonths(months);
        int day = Math.Min(anchor, DateTime.DaysInMonth(firstOfMonth.Year, firstOfMonth.Month));
        return firstOfMonth.AddDays(day - 1);
    }

    public static DateTime WeekStart(DateTime d)
    {
        int diff = ((int)d.DayOfWeek + 6) % 7; // maandag = 0
        return d.Date.AddDays(-diff);
    }

    private static readonly CultureInfo Nl = new("nl-NL");

    public string Describe()
    {
        int n = Math.Max(1, Interval);
        string text = Type switch
        {
            RecurrenceType.None => "Eenmalig",
            RecurrenceType.Daily => n == 1 ? "Elke dag" : $"Elke {n} dagen",
            RecurrenceType.Weekly => (n == 1 ? "Elke week" : $"Elke {n} weken") + WeekDaysText(),
            RecurrenceType.Monthly => (n == 1 ? "Elke maand" : $"Elke {n} maanden") + (AnchorDay > 0 ? $" op de {AnchorDay}e" : ""),
            RecurrenceType.Yearly => n == 1 ? "Elk jaar" : $"Elke {n} jaar",
            _ => ""
        };
        if (IsRecurring && Mode == RecurrenceMode.AfterCompletion) text += " (na gereedmelding)";
        if (IsRecurring && EndDate.HasValue) text += $" t/m {EndDate.Value:dd-MM-yyyy}";
        return text;
    }

    private string WeekDaysText()
    {
        if (DaysOfWeek.Count == 0) return "";
        var ordered = DaysOfWeek.Distinct().OrderBy(d => ((int)d + 6) % 7)
            .Select(d => Nl.DateTimeFormat.GetAbbreviatedDayName(d));
        return " op " + string.Join(", ", ordered);
    }

    public Recurrence Clone() => new()
    {
        Type = Type,
        Interval = Interval,
        DaysOfWeek = new List<DayOfWeek>(DaysOfWeek),
        Mode = Mode,
        AnchorDay = AnchorDay,
        EndDate = EndDate
    };
}
