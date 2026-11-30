using System.Globalization;
using System.Text.RegularExpressions;

namespace Rundenschmiede.Shared;

/// <summary>Formatieren und Parsen von Rundenzeiten (Millisekunden).</summary>
public static partial class Zeitformat
{
    /// <summary>Kleinste plausible Rundenzeit (10 s). Kürzere Eingaben werden beim Parsen abgelehnt.</summary>
    public const int MinMs = 10_000;

    /// <summary>Größte plausible Rundenzeit (60 min). Längere Eingaben werden beim Parsen abgelehnt.</summary>
    public const int MaxMs = 3_600_000;

    /// <summary>Typografisches Minuszeichen (U+2212) für deutsche Anzeigetexte.</summary>
    public const string Minus = "−";

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Formatiert Millisekunden als Rundenzeit: <c>1:02.345</c>, unter einer Minute <c>58.123</c>.</summary>
    public static string Formatieren(int ms)
    {
        var vorzeichen = ms < 0 ? "-" : "";
        var betrag = Math.Abs((long)ms);
        var minuten = betrag / 60_000;
        var sekunden = betrag / 1000 % 60;
        var tausendstel = betrag % 1000;
        return minuten > 0
            ? $"{vorzeichen}{minuten}:{sekunden:00}.{tausendstel:000}"
            : $"{vorzeichen}{sekunden}.{tausendstel:000}";
    }

    /// <summary>Abstand mit Vorzeichen: <c>+0.312</c>, <c>-0.300</c>, ab einer Minute <c>+1:02.345</c>. Null ergibt <c>+0.000</c>.</summary>
    public static string Abstand(int differenzMs)
        => (differenzMs < 0 ? "-" : "+") + Formatieren((int)Math.Min(Math.Abs((long)differenzMs), int.MaxValue));

    /// <summary>
    /// Abstand in Sekunden mit deutschem Komma für Anzeigetexte: <c>−0,3 s</c>, <c>+1,2 s</c>, <c>±0,0 s</c>.
    /// Gerundet kaufmännisch auf <paramref name="nachkommastellen"/>; das Vorzeichen bleibt auch bei gerundet 0 erhalten.
    /// </summary>
    public static string AbstandDeutsch(int differenzMs, int nachkommastellen = 1)
    {
        var sekunden = Math.Round(Math.Abs((decimal)differenzMs) / 1000m, nachkommastellen, MidpointRounding.AwayFromZero);
        var vorzeichen = differenzMs < 0 ? Minus : differenzMs > 0 ? "+" : "±";
        return vorzeichen + MitKomma(sekunden.ToString("F" + nachkommastellen, Invariant)) + " s";
    }

    /// <summary>Prozentwert mit Vorzeichen: <c>+0.53 %</c> bzw. mit <paramref name="deutsch"/> <c>+0,53 %</c>.</summary>
    public static string Prozent(double prozent, int nachkommastellen = 2, bool deutsch = false)
    {
        var gerundet = Math.Round(prozent, nachkommastellen, MidpointRounding.AwayFromZero);
        var vorzeichen = gerundet < 0 ? (deutsch ? Minus : "-") : "+";
        var zahl = Math.Abs(gerundet).ToString("F" + nachkommastellen, Invariant);
        return vorzeichen + (deutsch ? MitKomma(zahl) : zahl) + " %";
    }

    // Bewusst ohne de-DE-Kultur: Blazor WASM kann mit invarianter Globalisierung laufen.
    private static string MitKomma(string zahl) => zahl.Replace('.', ',');

    /// <summary>
    /// Liest eine Rundenzeit tolerant: <c>1:02.345</c>, <c>1:02,345</c>, <c>62.345</c>, <c>62,345</c>, <c>1:02.3</c>,
    /// <c>01:02.345</c>, Leerzeichen um Trennzeichen. Gibt <c>null</c> bei unlesbaren oder unplausiblen Werten
    /// (außerhalb <see cref="MinMs"/>..<see cref="MaxMs"/>, Sekunden ≥ 60 bei Minutenangabe, mehr als 3 Nachkommastellen).
    /// </summary>
    public static int? Parse(string? text) => TryParse(text, out var ms) ? ms : null;

    /// <summary>Wie <see cref="Parse"/>, im TryParse-Muster.</summary>
    public static bool TryParse(string? text, out int ms)
    {
        ms = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var m = ZeitRegex().Match(text);
        if (!m.Success) return false;

        long minuten = m.Groups["min"].Success ? long.Parse(m.Groups["min"].Value, Invariant) : 0;
        var sekText = m.Groups["sek"].Value;
        if (m.Groups["min"].Success && sekText.Length > 2) return false;
        long sekunden = long.Parse(sekText, Invariant);
        if (m.Groups["min"].Success && sekunden >= 60) return false;

        long bruchteil = 0;
        if (m.Groups["frac"].Success)
        {
            var frac = m.Groups["frac"].Value.PadRight(3, '0');
            bruchteil = long.Parse(frac, Invariant);
        }

        var gesamt = minuten * 60_000 + sekunden * 1000 + bruchteil;
        if (gesamt < MinMs || gesamt > MaxMs) return false;
        ms = (int)gesamt;
        return true;
    }

    [GeneratedRegex(@"^\s*(?:(?<min>\d{1,3})\s*:\s*)?(?<sek>\d{1,4})(?:\s*[.,]\s*(?<frac>\d{1,3}))?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex ZeitRegex();
}
