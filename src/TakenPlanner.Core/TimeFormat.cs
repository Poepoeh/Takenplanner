using System.Globalization;
using System.Text.RegularExpressions;

namespace TakenPlanner.Core;

/// <summary>Invoer en weergave van tijden. Opslag is altijd in hele minuten.</summary>
public static class TimeFormat
{
    public const int MaxMinutes = 999 * 60;

    /// <summary>
    /// Leest een tijd: "1:30" (uren:minuten), "1,5" of "1.5" (uren), "2" (uren), "45m" (minuten), "1u30" / "1u 30m".
    /// Lege invoer geeft null.
    /// </summary>
    public static int? Parse(string? text)
    {
        string s = (text ?? "").Trim().ToLowerInvariant().Replace(" ", "");
        if (s.Length == 0) return null;
        int minutes;
        Match m;
        if ((m = Regex.Match(s, @"^(\d{1,3}):([0-5]?\d)$")).Success)
            minutes = int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value);
        else if ((m = Regex.Match(s, @"^(\d{1,3})(?:u|uur|h)(?:(\d{1,2})(?:m|min)?)?$")).Success)
            minutes = int.Parse(m.Groups[1].Value) * 60 + (m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0);
        else if ((m = Regex.Match(s, @"^(\d{1,5})(?:m|min)$")).Success)
            minutes = int.Parse(m.Groups[1].Value);
        else if ((m = Regex.Match(s, @"^(\d{1,3})(?:[.,](\d{1,2}))?$")).Success)
            minutes = (int)Math.Round(decimal.Parse(m.Groups[1].Value + "." + (m.Groups[2].Success ? m.Groups[2].Value : "0"),
                CultureInfo.InvariantCulture) * 60);
        else
            throw new InvalidOperationException($"'{text}' is geen geldige tijd. Gebruik bijvoorbeeld 1:30, 1,5 of 45m.");
        if (minutes > MaxMinutes) throw new InvalidOperationException("De tijd is te groot (maximaal 999 uur).");
        return minutes;
    }

    /// <summary>Weergave als u:mm, bijvoorbeeld 1:30. Null geeft een lege tekst.</summary>
    public static string Format(int? minutes) =>
        minutes is int m ? $"{m / 60}:{m % 60:00}" : "";

    /// <summary>Uren als decimaal getal met komma (voor Excel), bijvoorbeeld 1,50.</summary>
    public static string Hours(int? minutes) =>
        minutes is int m ? (m / 60m).ToString("0.00", new CultureInfo("nl-NL")) : "";
}
