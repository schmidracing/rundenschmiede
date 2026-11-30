namespace Rundenschmiede.Shared.Setup;

/// <summary>Ein Feld der Startvorlage.</summary>
/// <param name="Gruppe">Gruppe zur Anzeige.</param>
/// <param name="Name">Feldname.</param>
/// <param name="Einheit">Einheit oder null (Freitext).</param>
public sealed record StartvorlageFeld(string Gruppe, string Name, string? Einheit);

/// <summary>
/// Startvorlage der Setup-Felder pro Fahrzeugtyp (Konzept 5.3). Wird angelegt, wenn ein Besitzer
/// (Organisation, später auch Benutzer im privaten Logbuch) für einen Typ noch keine Felder hat.
/// Die Reihenfolge ergibt sich aus der Position in der Liste (Abstand 10, damit man dazwischen einfügen kann).
/// </summary>
public static class SetupStartvorlage
{
    /// <summary>Abstand der Reihenfolge-Werte zwischen zwei Feldern.</summary>
    public const int ReihenfolgeSchritt = 10;

    public static IReadOnlyList<StartvorlageFeld> Kart { get; } =
    [
        new("Reifen", "Reifendruck vorne kalt", "bar"),
        new("Reifen", "Reifendruck hinten kalt", "bar"),
        new("Reifen", "Reifendruck vorne warm", "bar"),
        new("Reifen", "Reifendruck hinten warm", "bar"),
        new("Reifen", "Reifenmarke", null),
        new("Reifen", "Reifenmischung", null),
        new("Reifen", "Reifensatz-Nr.", null),
        new("Übersetzung", "Ritzel", "Zähne"),
        new("Übersetzung", "Kettenrad", "Zähne"),
        new("Motor", "Hauptdüse", null),
        new("Motor", "Vergaser", null),
        new("Fahrwerk", "Spurbreite vorne", "mm"),
        new("Fahrwerk", "Spurbreite hinten", "mm"),
        new("Fahrwerk", "Sturz", "°"),
        new("Fahrwerk", "Nachlauf", "°"),
        new("Fahrwerk", "Spur", "mm"),
        new("Fahrwerk", "Achse (hart/mittel/weich)", null),
        new("Fahrwerk", "Sitzposition", null),
    ];

    public static IReadOnlyList<StartvorlageFeld> Auto { get; } =
    [
        new("Reifen", "Luftdruck vorne links kalt", "bar"),
        new("Reifen", "Luftdruck vorne rechts kalt", "bar"),
        new("Reifen", "Luftdruck hinten links kalt", "bar"),
        new("Reifen", "Luftdruck hinten rechts kalt", "bar"),
        new("Reifen", "Luftdruck vorne links warm", "bar"),
        new("Reifen", "Luftdruck vorne rechts warm", "bar"),
        new("Reifen", "Luftdruck hinten links warm", "bar"),
        new("Reifen", "Luftdruck hinten rechts warm", "bar"),
        new("Reifen", "Reifenmarke", null),
        new("Reifen", "Reifenmischung", null),
        new("Reifen", "Reifensatz-Nr.", null),
        new("Federn und Dämpfer", "Feder vorne", "N/mm"),
        new("Federn und Dämpfer", "Feder hinten", "N/mm"),
        new("Federn und Dämpfer", "Dämpfer Zug vorne", "Klicks"),
        new("Federn und Dämpfer", "Dämpfer Zug hinten", "Klicks"),
        new("Federn und Dämpfer", "Dämpfer Druck vorne", "Klicks"),
        new("Federn und Dämpfer", "Dämpfer Druck hinten", "Klicks"),
        new("Federn und Dämpfer", "Stabilisator vorne", "Stufe"),
        new("Federn und Dämpfer", "Stabilisator hinten", "Stufe"),
        new("Geometrie", "Sturz vorne", "°"),
        new("Geometrie", "Sturz hinten", "°"),
        new("Geometrie", "Spur vorne", "mm"),
        new("Geometrie", "Spur hinten", "mm"),
        new("Geometrie", "Fahrzeughöhe vorne", "mm"),
        new("Geometrie", "Fahrzeughöhe hinten", "mm"),
        new("Bremse und Aero", "Bremsbalance vorne", "%"),
        new("Bremse und Aero", "Flügel", "Stufe"),
    ];

    /// <summary>Startvorlage für den Typ. Leer für Leihkart (kein Setup).</summary>
    public static IReadOnlyList<StartvorlageFeld> Fuer(FahrzeugTyp typ) => typ switch
    {
        FahrzeugTyp.EigenesKart => Kart,
        FahrzeugTyp.Auto => Auto,
        _ => [],
    };

    /// <summary>true, wenn Fahrzeuge dieses Typs ein Setup haben (alle außer Leihkart).</summary>
    public static bool HatSetup(FahrzeugTyp typ) => typ is FahrzeugTyp.EigenesKart or FahrzeugTyp.Auto;
}
