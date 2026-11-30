namespace Rundenschmiede.Shared.Auswertung;

/// <summary>Schlanke Eingabe für die Rechenlogik: eine Runde.</summary>
/// <param name="Nummer">Rundennummer innerhalb des Fahrzeugs in der Session.</param>
/// <param name="ZeitMs">Rundenzeit in Millisekunden.</param>
/// <param name="Gueltig">False, wenn die Runde als ungültig markiert ist (Outlap, Box, Gelb, Dreher …).</param>
public sealed record RundenDaten(int Nummer, int ZeitMs, bool Gueltig = true);

/// <summary>Abstand einer Zeit zu einer Referenzzeit.</summary>
/// <param name="Ms">Differenz in ms (positiv = langsamer als die Referenz).</param>
/// <param name="Prozent">Differenz in Prozent der Referenz (positiv = langsamer).</param>
public sealed record Abstand(int Ms, double Prozent)
{
    /// <summary>Berechnet den Abstand von <paramref name="zeitMs"/> zu <paramref name="referenzMs"/>.</summary>
    public static Abstand Zwischen(int zeitMs, int referenzMs)
    {
        if (referenzMs <= 0) throw new ArgumentOutOfRangeException(nameof(referenzMs), "Referenzzeit muss positiv sein.");
        var ms = zeitMs - referenzMs;
        return new Abstand(ms, ms * 100.0 / referenzMs);
    }

    /// <summary>Anzeige wie <c>+0.312 (+0.53 %)</c>.</summary>
    public override string ToString() => $"{Zeitformat.Abstand(Ms)} ({Zeitformat.Prozent(Prozent)})";
}

internal static class Statistik
{
    /// <summary>Median einer nicht leeren Liste (bei gerader Anzahl Mittel der beiden mittleren Werte).</summary>
    public static double Median(IReadOnlyList<int> werte)
    {
        var sortiert = werte.OrderBy(w => w).ToArray();
        var mitte = sortiert.Length / 2;
        return sortiert.Length % 2 == 1 ? sortiert[mitte] : (sortiert[mitte - 1] + (double)sortiert[mitte]) / 2;
    }
}
