namespace Rundenschmiede.Client.Components.Design;

/// <summary>Farblogik bei Zeiten (docs/design/DESIGN.md).</summary>
public enum ZeitArt
{
    /// <summary>Normale Farbe.</summary>
    Normal,
    /// <summary>Lila: schnellste Runde im Feld.</summary>
    Bestzeit,
    /// <summary>Grün: persönliche Bestzeit oder schneller.</summary>
    PersoenlicheBestzeit,
    /// <summary>Gelb: langsamer bzw. ausstehend.</summary>
    Langsamer,
}
