using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Shared.Setup;

namespace Rundenschmiede.Client.Components;

/// <summary>Gruppe von Setup-Feldern zur Anzeige (Felder in Reihenfolge).</summary>
public sealed record SetupFeldGruppe(string Name, List<SetupFeldDto> Felder);

/// <summary>
/// Gemeinsame Hilfen für Setup-Werte (FeldId → Wert) im <see cref="SetupWerteEditor"/> und <see cref="StintSetupEditor"/>.
/// Leer bzw. nur Leerzeichen gilt als „nicht gesetzt“, die Unterschieds-Regel kommt aus <see cref="SetupLogik"/>.
/// </summary>
public static class SetupWerte
{
    /// <summary>Wert normalisiert: getrimmt, leer = null.</summary>
    public static string? Normal(string? wert) => string.IsNullOrWhiteSpace(wert) ? null : wert.Trim();

    /// <summary>Normalisierter Wert eines Felds, null wenn nicht gesetzt.</summary>
    public static string? Wert(IReadOnlyDictionary<Guid, string?>? werte, Guid feldId) =>
        werte is not null && werte.TryGetValue(feldId, out var w) ? Normal(w) : null;

    /// <summary>
    /// Felder, deren Wert in <paramref name="werte"/> von <paramref name="basis"/> abweicht (nach <see cref="SetupLogik.Unterschiede"/>).
    /// Leer, wenn es keine Basis gibt. Mit <paramref name="felder"/> nur diese Felder.
    /// </summary>
    public static HashSet<Guid> Abweichend(
        IReadOnlyDictionary<Guid, string?>? basis,
        IReadOnlyDictionary<Guid, string?> werte,
        IEnumerable<SetupFeldDto>? felder = null)
    {
        if (basis is null)
            return [];
        var ids = SetupLogik.Unterschiede(basis, werte).Select(u => u.FeldId).ToHashSet();
        if (felder is not null)
            ids.IntersectWith(felder.Select(f => f.Id));
        return ids;
    }

    /// <summary>Werte genau dieser Felder, normalisiert (z. B. zum Speichern, Werte gelöschter Felder bleiben außen vor).</summary>
    public static Dictionary<Guid, string?> FuerFelder(IReadOnlyDictionary<Guid, string?> werte, IEnumerable<SetupFeldDto> felder) =>
        felder.ToDictionary(f => f.Id, f => Wert(werte, f.Id));

    /// <summary>Felder nach Reihenfolge, gruppiert nach Gruppe (ohne Gruppe: „Sonstiges“). Gruppen in Reihenfolge ihres ersten Felds.</summary>
    public static List<SetupFeldGruppe> Gruppiert(IEnumerable<SetupFeldDto> felder) =>
        felder
            .OrderBy(f => f.Reihenfolge)
            .GroupBy(f => string.IsNullOrWhiteSpace(f.Gruppe) ? "Sonstiges" : f.Gruppe.Trim())
            .Select(g => new SetupFeldGruppe(g.Key, g.ToList()))
            .ToList();
}
