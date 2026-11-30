using System.Globalization;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Vorläufige Zeitformatierung für die Skizzen. Wird durch <c>Zeitformat</c> aus Shared ersetzt (Teil 1B).
/// </summary>
public static class ZeitAnzeige
{
    /// <summary>Rundenzeit: 62345 ms → "1:02.345", 58123 ms → "58.123".</summary>
    public static string Runde(int zeitMs)
    {
        var zeit = TimeSpan.FromMilliseconds(zeitMs);
        return zeit.TotalMinutes >= 1
            ? $"{(int)zeit.TotalMinutes}:{zeit.Seconds:00}.{zeit.Milliseconds:000}"
            : $"{zeit.Seconds}.{zeit.Milliseconds:000}";
    }

    /// <summary>Abstand in Sekunden mit Vorzeichen: 312 → "+0,312 s".</summary>
    public static string Abstand(int abstandMs)
    {
        var vorzeichen = abstandMs > 0 ? "+" : abstandMs < 0 ? "−" : "±";
        return $"{vorzeichen}{(Math.Abs(abstandMs) / 1000.0).ToString("0.000", CultureInfo.GetCultureInfo("de-DE"))} s";
    }

    /// <summary>Prozentwert: 0.0123 → "1,23 %".</summary>
    public static string Prozent(double anteil) =>
        $"{(anteil * 100).ToString("0.00", CultureInfo.GetCultureInfo("de-DE"))} %";
}
