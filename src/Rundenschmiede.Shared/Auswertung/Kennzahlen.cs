namespace Rundenschmiede.Shared.Auswertung;

/// <summary>Einstellungen für die Kennzahlen.</summary>
/// <param name="AusreisserProzent">Runden, die mehr als so viele Prozent langsamer als die Bestzeit sind, zählen nicht zur Konstanz (Standard 7 %). Genau auf der Grenze zählt noch.</param>
/// <param name="FensterMs">„Runden im Fenster“: höchstens so viele ms hinter der eigenen Bestzeit (Standard 500 ms). Genau auf der Grenze zählt noch.</param>
/// <param name="BesteN">Anzahl Runden für „Ø beste N“ (Standard 5).</param>
public sealed record KennzahlOptionen(double AusreisserProzent = 7, int FensterMs = 500, int BesteN = 5)
{
    /// <summary>Standardwerte laut Konzept.</summary>
    public static KennzahlOptionen Standard { get; } = new();
}

/// <summary>Kennzahlen der gültigen Runden einer Auswahl. Ohne gültige Runde sind alle Zeitwerte <c>null</c>.</summary>
/// <param name="SchnellsteMs">Schnellste gültige Runde.</param>
/// <param name="SchnellsteRunde">Nummer der schnellsten gültigen Runde (bei Gleichstand die früheste).</param>
/// <param name="AnzahlGueltig">Anzahl gültiger Runden.</param>
/// <param name="DurchschnittBesteMs">Ø der besten N gültigen Runden (bei weniger als N: Ø aller gültigen).</param>
/// <param name="DurchschnittBesteAnzahl">Wie viele Runden in den Ø eingeflossen sind.</param>
/// <param name="DurchschnittBesteUnvollstaendig">True, wenn weniger als N gültige Runden vorhanden sind (in der Anzeige kenntlich machen).</param>
/// <param name="KonstanzMs">Standardabweichung (Grundgesamtheit) der gültigen Runden ohne Ausreißer; <c>null</c> bei weniger als 2 Runden.</param>
/// <param name="KonstanzAnzahl">Anzahl Runden, die in die Konstanz eingeflossen sind.</param>
/// <param name="AusreisserAnzahl">Anzahl gültiger Runden, die als Ausreißer ignoriert wurden.</param>
/// <param name="RundenImFenster">Anzahl gültiger Runden höchstens <see cref="KennzahlOptionen.FensterMs"/> hinter der Bestzeit.</param>
/// <param name="AnteilImFenster">Anteil 0..1 der gültigen Runden im Fenster; <c>null</c> ohne gültige Runde.</param>
public sealed record KennzahlErgebnis(
    int? SchnellsteMs,
    int? SchnellsteRunde,
    int AnzahlGueltig,
    double? DurchschnittBesteMs,
    int DurchschnittBesteAnzahl,
    bool DurchschnittBesteUnvollstaendig,
    double? KonstanzMs,
    int KonstanzAnzahl,
    int AusreisserAnzahl,
    int RundenImFenster,
    double? AnteilImFenster)
{
    /// <summary>Abstand der schnellsten Runde zu einer Referenz (z. B. Feld-Bestzeit); <c>null</c> ohne gültige Runde.</summary>
    public Abstand? AbstandZu(int referenzMs) => SchnellsteMs is { } s ? Abstand.Zwischen(s, referenzMs) : null;
}

/// <summary>Berechnet Kennzahlen (Bestzeit, Ø beste N, Konstanz, Runden im Fenster).</summary>
public static class Kennzahlen
{
    /// <summary>Berechnet die Kennzahlen über die gültigen Runden. Ungültige Runden werden ignoriert.</summary>
    public static KennzahlErgebnis Berechne(IEnumerable<RundenDaten> runden, KennzahlOptionen? optionen = null)
    {
        optionen ??= KennzahlOptionen.Standard;
        if (optionen.BesteN < 1) throw new ArgumentOutOfRangeException(nameof(optionen), "BesteN muss mindestens 1 sein.");

        var gueltig = runden.Where(r => r.Gueltig).ToList();
        if (gueltig.Count == 0)
            return new KennzahlErgebnis(null, null, 0, null, 0, false, null, 0, 0, 0, null);

        var schnellste = gueltig.OrderBy(r => r.ZeitMs).ThenBy(r => r.Nummer).First();
        var best = schnellste.ZeitMs;

        var beste = gueltig.Select(r => r.ZeitMs).OrderBy(z => z).Take(optionen.BesteN).ToList();
        var durchschnitt = beste.Average(z => (double)z);

        // Grenze exakt mit decimal rechnen, damit "genau 7 %" nicht an Rundung scheitert.
        var grenze = best * (1m + (decimal)optionen.AusreisserProzent / 100m);
        var ohneAusreisser = gueltig.Where(r => r.ZeitMs <= grenze).Select(r => (double)r.ZeitMs).ToList();
        double? konstanz = null;
        if (ohneAusreisser.Count >= 2)
        {
            var mittel = ohneAusreisser.Average();
            konstanz = Math.Sqrt(ohneAusreisser.Sum(z => (z - mittel) * (z - mittel)) / ohneAusreisser.Count);
        }

        var imFenster = gueltig.Count(r => (long)r.ZeitMs - best <= optionen.FensterMs);

        return new KennzahlErgebnis(
            best,
            schnellste.Nummer,
            gueltig.Count,
            durchschnitt,
            beste.Count,
            beste.Count < optionen.BesteN,
            konstanz,
            ohneAusreisser.Count,
            gueltig.Count - ohneAusreisser.Count,
            imFenster,
            (double)imFenster / gueltig.Count);
    }
}
