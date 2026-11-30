namespace Rundenschmiede.Shared.Auswertung;

/// <summary>Ein Eintrag für die Rangliste (Fahrer, Fahrzeug, Stint …).</summary>
/// <param name="Id">Frei wählbare Kennung (z. B. Guid als Text).</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Runden">Runden des Eintrags; nur gültige zählen.</param>
public sealed record RanglistenEingabe(string Id, string Name, IReadOnlyList<RundenDaten> Runden);

/// <summary>Eine Zeile der Rangliste.</summary>
/// <param name="Platz">Platz ab 1 (gleiche Bestzeit = gleicher Platz); <c>null</c> ohne gültige Runde.</param>
/// <param name="Id">Kennung aus der Eingabe.</param>
/// <param name="Name">Anzeigename aus der Eingabe.</param>
/// <param name="Kennzahlen">Alle Kennzahlen des Eintrags.</param>
/// <param name="AbstandZumSchnellsten">Abstand zur schnellsten Runde der Auswahl; <c>null</c> ohne gültige Runde.</param>
/// <param name="AbstandZurFeldBestzeit">Abstand zur Feld-Bestzeit, falls angegeben.</param>
public sealed record RanglistenZeile(
    int? Platz,
    string Id,
    string Name,
    KennzahlErgebnis Kennzahlen,
    Abstand? AbstandZumSchnellsten,
    Abstand? AbstandZurFeldBestzeit);

/// <summary>Erstellt Ranglisten nach Bestzeit.</summary>
public static class Rangliste
{
    /// <summary>
    /// Sortiert nach schnellster gültiger Runde (bei Gleichstand nach Ø beste N, dann Name).
    /// Einträge ohne gültige Runde stehen am Ende (nach Name sortiert, ohne Platz).
    /// </summary>
    /// <param name="eintraege">Die zu vergleichenden Einträge.</param>
    /// <param name="feldBestzeitMs">Optionale Feld-Bestzeit der Session als zweite Referenz.</param>
    /// <param name="optionen">Optionen für die Kennzahlen.</param>
    public static IReadOnlyList<RanglistenZeile> Erstelle(
        IEnumerable<RanglistenEingabe> eintraege,
        int? feldBestzeitMs = null,
        KennzahlOptionen? optionen = null)
    {
        var mitKennzahlen = eintraege
            .Select(e => (Eingabe: e, Kz: Kennzahlen.Berechne(e.Runden, optionen)))
            .ToList();

        var mitZeit = mitKennzahlen
            .Where(x => x.Kz.SchnellsteMs is not null)
            .OrderBy(x => x.Kz.SchnellsteMs)
            .ThenBy(x => x.Kz.DurchschnittBesteMs)
            .ThenBy(x => x.Eingabe.Name, StringComparer.InvariantCultureIgnoreCase)
            .ToList();
        var ohneZeit = mitKennzahlen
            .Where(x => x.Kz.SchnellsteMs is null)
            .OrderBy(x => x.Eingabe.Name, StringComparer.InvariantCultureIgnoreCase);

        var schnellste = mitZeit.Count > 0 ? mitZeit[0].Kz.SchnellsteMs : null;
        var feld = feldBestzeitMs is > 0 ? feldBestzeitMs : null;

        var ergebnis = new List<RanglistenZeile>();
        int? vorherigeZeit = null;
        var platz = 0;
        for (var i = 0; i < mitZeit.Count; i++)
        {
            var (e, kz) = mitZeit[i];
            if (kz.SchnellsteMs != vorherigeZeit) platz = i + 1;
            vorherigeZeit = kz.SchnellsteMs;
            ergebnis.Add(new RanglistenZeile(
                platz, e.Id, e.Name, kz,
                kz.AbstandZu(schnellste!.Value),
                feld is { } f ? kz.AbstandZu(f) : null));
        }
        foreach (var (e, kz) in ohneZeit)
            ergebnis.Add(new RanglistenZeile(null, e.Id, e.Name, kz, null, null));

        return ergebnis;
    }
}
