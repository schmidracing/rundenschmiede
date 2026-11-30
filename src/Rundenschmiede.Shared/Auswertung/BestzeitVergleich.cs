namespace Rundenschmiede.Shared.Auswertung;

/// <summary>Ergebnis des Vergleichs mit der persönlichen Bestzeit.</summary>
/// <param name="AbstandMs">Differenz zur bisherigen Bestzeit (negativ = schneller); <c>null</c>, wenn es noch keine gibt.</param>
/// <param name="NeueBestzeit">True, wenn die Zeit schneller als die bisherige Bestzeit ist oder es noch keine gab.</param>
/// <param name="Text">Anzeigetext, z. B. <c>−0,3 s zur Bestzeit</c> oder <c>Erste Zeit auf dieser Strecke</c>.</param>
public sealed record BestzeitErgebnis(int? AbstandMs, bool NeueBestzeit, string Text);

/// <summary>Vergleich mit der persönlichen Bestzeit (offline am Handy nutzbar).</summary>
public static class BestzeitVergleich
{
    /// <summary>
    /// Vergleicht <paramref name="zeitMs"/> mit <paramref name="bestzeitMs"/>:
    /// −300 ms ergibt <c>−0,3 s zur Bestzeit</c>.
    /// </summary>
    public static BestzeitErgebnis Vergleiche(int zeitMs, int? bestzeitMs, int nachkommastellen = 1)
    {
        if (bestzeitMs is not { } best)
            return new BestzeitErgebnis(null, true, "Erste Zeit auf dieser Strecke");
        var abstand = zeitMs - best;
        return new BestzeitErgebnis(abstand, abstand < 0, Zeitformat.AbstandDeutsch(abstand, nachkommastellen) + " zur Bestzeit");
    }

    /// <summary>Neue persönliche Bestzeit nach einer gefahrenen Zeit (das Minimum beider Werte).</summary>
    public static int NeueBestzeitMs(int? bisherMs, int zeitMs) => bisherMs is { } b ? Math.Min(b, zeitMs) : zeitMs;
}
