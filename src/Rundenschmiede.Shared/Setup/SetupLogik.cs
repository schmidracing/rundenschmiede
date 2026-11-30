namespace Rundenschmiede.Shared.Setup;

/// <summary>Ein geänderter Setup-Wert.</summary>
/// <param name="FeldId">Setup-Feld.</param>
/// <param name="Alt">Bisheriger Wert (<c>null</c> = nicht gesetzt).</param>
/// <param name="Neu">Neuer Wert (<c>null</c> = nicht gesetzt).</param>
public sealed record SetupUnterschied(Guid FeldId, string? Alt, string? Neu);

/// <summary>
/// Setup-Logik auf Werten der Form FeldId → Wert. Leere oder nur aus Leerzeichen bestehende Werte
/// gelten als „nicht gesetzt“ (wie <c>null</c>).
/// </summary>
public static class SetupLogik
{
    /// <summary>Werte für einen neuen Stint: Kopie der Werte des vorherigen Stints (leer, wenn es keinen gibt).</summary>
    public static Dictionary<Guid, string?> Uebernehmen(IReadOnlyDictionary<Guid, string?>? vorherigerStint)
        => vorherigerStint is null ? [] : vorherigerStint.ToDictionary(kv => kv.Key, kv => kv.Value);

    /// <summary>
    /// Lädt eine Vorlage: Felder, für die die Vorlage einen Wert hat, werden überschrieben,
    /// alle anderen Werte bleiben. Leere Vorlagenwerte überschreiben nichts.
    /// </summary>
    public static Dictionary<Guid, string?> VorlageLaden(
        IReadOnlyDictionary<Guid, string?>? aktuell,
        IReadOnlyDictionary<Guid, string?> vorlage)
    {
        var ergebnis = Uebernehmen(aktuell);
        foreach (var (feld, wert) in vorlage)
            if (!string.IsNullOrWhiteSpace(wert))
                ergebnis[feld] = wert;
        return ergebnis;
    }

    /// <summary>
    /// Unterschiede zwischen zwei Setups (z. B. Stint 1 → Stint 2). Fehlende Felder gelten als <c>null</c>.
    /// Vergleich nach Trimmen, Groß-/Kleinschreibung zählt. Sortiert nach <paramref name="reihenfolge"/>
    /// (Felder darin zuerst, in dieser Reihenfolge), sonst nach FeldId.
    /// </summary>
    public static IReadOnlyList<SetupUnterschied> Unterschiede(
        IReadOnlyDictionary<Guid, string?>? alt,
        IReadOnlyDictionary<Guid, string?>? neu,
        IEnumerable<Guid>? reihenfolge = null)
    {
        alt ??= new Dictionary<Guid, string?>();
        neu ??= new Dictionary<Guid, string?>();
        var rang = new Dictionary<Guid, int>();
        if (reihenfolge is not null)
            foreach (var id in reihenfolge) rang.TryAdd(id, rang.Count);

        return alt.Keys.Union(neu.Keys)
            .Select(id => new SetupUnterschied(id, Normalisiere(alt.GetValueOrDefault(id)), Normalisiere(neu.GetValueOrDefault(id))))
            .Where(u => !string.Equals(u.Alt, u.Neu, StringComparison.Ordinal))
            .OrderBy(u => rang.TryGetValue(u.FeldId, out var r) ? r : int.MaxValue)
            .ThenBy(u => u.FeldId)
            .ToList();
    }

    private static string? Normalisiere(string? wert) => string.IsNullOrWhiteSpace(wert) ? null : wert.Trim();
}
