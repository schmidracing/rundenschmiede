using Rundenschmiede.Shared;

namespace Rundenschmiede.Client.Services;

// VORSCHAU: Beispieldaten für die Skizzen der Hauptseiten (Schritt 0).
// Werden ersetzt, sobald die echten Dienste (VeranstaltungApi, AuswertungApi, ...) da sind.
// Kennzahlen sind hier fest eingetragen und NICHT berechnet (Rechenlogik kommt aus Shared).

public sealed record BeispielVeranstaltung(
    Guid Id, string Name, string Strecke, DateOnly Von, DateOnly Bis, string Team,
    FahrzeugTyp Fahrzeugtyp, int AnzahlSessions, int? MeineBestzeitMs);

public sealed record BeispielBestzeit(string Strecke, string Variante, string Fahrzeug, int ZeitMs, DateOnly Datum, string Quelle);

public sealed record BeispielRunde(int Nummer, int ZeitMs, bool Gueltig, UngueltigGrund? Grund = null);

public sealed record BeispielStint(int Nummer, int VonRunde, int BisRunde, string Fahrer, string SetupHinweis);

public sealed record BeispielSessionFahrzeug(
    Guid Id, string Fahrzeug, string Klasse, IReadOnlyList<BeispielRunde> Runden, IReadOnlyList<BeispielStint> Stints);

public sealed record BeispielSession(
    Guid Id, Guid VeranstaltungId, string Veranstaltung, string Strecke, SessionArt Art, DateTime Beginn,
    string Wetter, int LuftTemperatur, int AsphaltTemperatur, int FeldBestzeitMs, string Notizen,
    IReadOnlyList<BeispielSessionFahrzeug> Fahrzeuge);

public sealed record BeispielRanglistenEintrag(
    int Platz, string Fahrer, string Fahrzeug, string Team, int BestzeitMs, int AbstandMs, double AbstandProzent,
    int SchnittBeste5Ms, int KonstanzMs, double AnteilImFenster, int GueltigeRunden);

public static class Beispieldaten
{
    public static readonly Guid WachauringId = Guid.Parse("0b1a7e00-0000-4000-8000-000000000001");
    public static readonly Guid RennenWachauringId = Guid.Parse("0b1a7e00-0000-4000-8000-000000000011");

    public static IReadOnlyList<BeispielVeranstaltung> Veranstaltungen { get; } =
    [
        new(WachauringId, "Rennwochenende Wachauring", "Wachauring Melk", new(2026, 11, 21), new(2026, 11, 22),
            "Team Blau", FahrzeugTyp.EigenesKart, 3, 47_812),
        new(Guid.Parse("0b1a7e00-0000-4000-8000-000000000002"), "Leihkart-Cup Lauf 4", "Kartbahn Wien", new(2026, 11, 8), new(2026, 11, 8),
            "Team Rot", FahrzeugTyp.Leihkart, 2, 39_455),
        new(Guid.Parse("0b1a7e00-0000-4000-8000-000000000003"), "Trackday Pannoniaring", "Pannoniaring", new(2026, 10, 18), new(2026, 10, 18),
            "Team Blau", FahrzeugTyp.Auto, 4, 132_904),
        new(Guid.Parse("0b1a7e00-0000-4000-8000-000000000004"), "Training Wachauring", "Wachauring Melk", new(2026, 10, 4), new(2026, 10, 4),
            "Team Blau", FahrzeugTyp.EigenesKart, 2, 48_301),
        new(Guid.Parse("0b1a7e00-0000-4000-8000-000000000005"), "Leihkart-Cup Lauf 3", "Kartbahn Wien", new(2026, 9, 20), new(2026, 9, 20),
            "Team Rot", FahrzeugTyp.Leihkart, 2, null),
    ];

    public static IReadOnlyList<BeispielBestzeit> MeineBestzeiten { get; } =
    [
        new("Wachauring Melk", "Gesamt", "Rotax Max Junior #17", 47_812, new(2026, 11, 22), "Teamrennen"),
        new("Kartbahn Wien", "Langstrecke", "Leihkart #8", 39_455, new(2026, 11, 8), "Teamrennen"),
        new("Pannoniaring", "GP", "Golf GTI TCR", 132_904, new(2026, 10, 18), "Teamrennen"),
        new("Kartbahn Steinsee", "Gesamt", "Leihkart #3", 52_118, new(2026, 8, 30), "Logbuch"),
    ];

    public static BeispielSession Session { get; } = new(
        RennenWachauringId, WachauringId, "Rennwochenende Wachauring", "Wachauring Melk", SessionArt.Rennen,
        new(2026, 11, 22, 14, 30, 0), "Sonnig, trocken", 9, 14, 47_655,
        "Ab Runde 8 Wind von vorne auf der Gegengeraden.",
        [
            new(Guid.Parse("0b1a7e00-0000-4000-8000-000000000101"), "Kart #17", "Rotax Max Junior",
            [
                new(1, 55_430, false, UngueltigGrund.Outlap),
                new(2, 48_402, true), new(3, 48_115, true), new(4, 47_998, true), new(5, 48_250, true),
                new(6, 49_870, false, UngueltigGrund.Gelb),
                new(7, 48_033, true), new(8, 47_812, true), new(9, 48_140, true),
                new(10, 62_310, false, UngueltigGrund.Box),
                new(11, 48_655, true), new(12, 48_212, true), new(13, 47_905, true), new(14, 51_840, false, UngueltigGrund.Dreher),
                new(15, 48_090, true), new(16, 48_177, true),
            ],
            [
                new(1, 1, 10, "Lena", "Reifendruck 0,75 bar vorne / 0,80 bar hinten"),
                new(2, 11, 16, "Florian", "Ritzel 12 → 11, Reifendruck +0,05 bar"),
            ]),
            new(Guid.Parse("0b1a7e00-0000-4000-8000-000000000102"), "Kart #23", "Rotax Max Junior",
            [
                new(1, 56_010, false, UngueltigGrund.Outlap),
                new(2, 48_780, true), new(3, 48_455, true), new(4, 48_390, true), new(5, 48_512, true),
                new(6, 48_301, true), new(7, 48_640, true), new(8, 63_020, false, UngueltigGrund.Box),
                new(9, 48_870, true), new(10, 48_422, true), new(11, 48_398, true), new(12, 48_615, true),
            ],
            [
                new(1, 1, 8, "Jonas", "Standard Trocken"),
                new(2, 9, 12, "Jonas", "Spur hinten 1 cm breiter"),
            ]),
        ]);

    public static IReadOnlyList<BeispielRanglistenEintrag> Rangliste { get; } =
    [
        new(1, "Max", "Kart #5", "Team Rot", 47_655, 0, 0, 47_820, 182, 0.82, 15),
        new(2, "Lena", "Kart #17", "Team Blau", 47_812, 157, 0.0033, 47_990, 166, 0.86, 7),
        new(3, "Florian", "Kart #17", "Team Blau", 47_905, 250, 0.0052, 48_130, 215, 0.80, 5),
        new(4, "Jonas", "Kart #23", "Team Blau", 48_301, 646, 0.0136, 48_390, 141, 0.90, 10),
        new(5, "Sophie", "Kart #9", "Team Grün", 48_744, 1_089, 0.0229, 48_980, 390, 0.54, 13),
    ];
}
