namespace Rundenschmiede.Client.Services;

// VORSCHAU: Beispieldaten für die Skizzen der Hauptseiten (Schritt 0).
// Werden ersetzt, sobald die echten Dienste (AuswertungApi, ...) da sind.
// Veranstaltungen und Sessions laden inzwischen echte Daten (RenndatenApi).
// Kennzahlen sind hier fest eingetragen und NICHT berechnet (Rechenlogik kommt aus Shared).

public sealed record BeispielBestzeit(string Strecke, string Variante, string Fahrzeug, int ZeitMs, DateOnly Datum, string Quelle);

public sealed record BeispielRanglistenEintrag(
    int Platz, string Fahrer, string Fahrzeug, string Team, int BestzeitMs, int AbstandMs, double AbstandProzent,
    int SchnittBeste5Ms, int KonstanzMs, double AnteilImFenster, int GueltigeRunden);

public static class Beispieldaten
{
    public static IReadOnlyList<BeispielBestzeit> MeineBestzeiten { get; } =
    [
        new("Wachauring Melk", "Gesamt", "Rotax Max Junior #17", 47_812, new(2026, 11, 22), "Teamrennen"),
        new("Kartbahn Wien", "Langstrecke", "Leihkart #8", 39_455, new(2026, 11, 8), "Teamrennen"),
        new("Pannoniaring", "GP", "Golf GTI TCR", 132_904, new(2026, 10, 18), "Teamrennen"),
        new("Kartbahn Steinsee", "Gesamt", "Leihkart #3", 52_118, new(2026, 8, 30), "Logbuch"),
    ];

    public static IReadOnlyList<BeispielRanglistenEintrag> Rangliste { get; } =
    [
        new(1, "Max", "Kart #5", "Team Rot", 47_655, 0, 0, 47_820, 182, 0.82, 15),
        new(2, "Lena", "Kart #17", "Team Blau", 47_812, 157, 0.0033, 47_990, 166, 0.86, 7),
        new(3, "Florian", "Kart #17", "Team Blau", 47_905, 250, 0.0052, 48_130, 215, 0.80, 5),
        new(4, "Jonas", "Kart #23", "Team Blau", 48_301, 646, 0.0136, 48_390, 141, 0.90, 10),
        new(5, "Sophie", "Kart #9", "Team Grün", 48_744, 1_089, 0.0229, 48_980, 390, 0.54, 13),
    ];
}
