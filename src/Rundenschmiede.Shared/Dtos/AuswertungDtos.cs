using Rundenschmiede.Shared.Auswertung;

namespace Rundenschmiede.Shared.Dtos;

// Vertrag zwischen Client und API für die Auswertung (Konzept Kap. 7, Meilenstein 3).
// Alle Kennzahlen kommen aus der Shared-Rechenlogik (Kennzahlen, Rangliste, BestzeitVergleich, SetupLogik).
// Nur gültige Runden zählen für Kennzahlen; ungültige Runden stehen im Rundenverlauf mit Gueltig = false.
// Zeiten immer in Millisekunden, Enums als Zahl (im Query-String auch als Name, z. B. art=Fahrer).
//
// Einstellbare Kennzahlen (optional, überall wo angegeben):
//   ausreisserProzent  0..100 (Standard 7):    Runden mehr als x % über der Bestzeit zählen nicht zur Konstanz
//   fensterMs          0..60000 (Standard 500): „Runden im Fenster“ = höchstens so weit hinter der eigenen Bestzeit
//   Ungültige Werte: 400.
//
// ------------------------------------------------------------ Vergleich in einer Team-Veranstaltung
// Basis: /api/organisationen/{orgId}/auswertung     ({v} = .../auswertung/veranstaltungen/{vId})
//
// Vergleichsregeln:
//   Bezug ist immer eine Team-Veranstaltung {vId}, die der Benutzer sehen darf (Org-Admin, Teamleiter/Mechaniker des Teams,
//   Fahrer nur, wenn er dort einen Stint gefahren ist). Darin darf er sich mit allen Fahrern vergleichen (Kap. 3).
//   Kart (Leihkart, eigenes Kart): zusätzlich die Karts der „gleichen Veranstaltung“ anderer Teams DERSELBEN Organisation.
//     Gleiche Veranstaltung = anderes Team derselben Organisation, gleiche Strecke, Zeitraum Von..Bis überschneidet sich.
//     Mit sessionId: dort nur Sessions gleicher Art am gleichen Tag (UTC-Datum).
//   Auto: nur die eigene Veranstaltung, nie andere Teams. Fahrer und Stints nur im selben Auto (sonst 400, fahrzeugId wählen).
//   Kart und Auto werden nie gemischt (400). Nie über Organisationsgrenzen hinweg.
//   Feld-Bestzeit: mit sessionId die der Session, sonst die beste Feld-Bestzeit aller Sessions der Veranstaltung.
//   Einträge (AuswertungArt): Fahrer = Runden aus seinen Stints; Fahrzeug = alle Runden des Fahrzeugs; Stint = Runden des Stints.
//
//   GET  {v}/kandidaten[?sessionId=&andereTeams=true]                        -> 200 VergleichsKandidatenDto | 404
//        Fahrer, Fahrzeuge und Stints, mit denen man sich vergleichen darf (Auswahlliste für den Fahrer).
//   GET  {v}/rangliste[?art=Fahrer&sessionId=&fahrzeugId=&andereTeams=false&ausreisserProzent=&fensterMs=]
//                                                                           -> 200 RanglisteDto | 400 (Auto: mehrere Autos ohne
//                                                                              fahrzeugId, Optionen ungültig) | 404
//        Rangliste aller Einträge der Veranstaltung bzw. Session.
//   POST {v}/vergleich           VergleichAnfrage                           -> 200 VergleichDto | 400 (leer, Auto-Regel) | 404 (Id nicht
//                                                                              vergleichbar/sichtbar)
//        Nur die ausgewählten Einträge: Rangliste + Rundenverläufe (für das Liniendiagramm).
//   POST /api/organisationen/{orgId}/auswertung/stint-vergleich   StintVergleichAnfrage
//                                                                           -> 200 StintVergleichDto | 400 (weniger als 2, mehr als 20)
//                                                                              | 404 (Stint fremd/nicht sichtbar)
//        Zwei oder mehr Stints (auch über Sessions/Veranstaltungen, z. B. dasselbe Fahrzeug): Kennzahlen je Stint und
//        Setup-Unterschiede. Alle Stints müssen in Veranstaltungen liegen, die der Benutzer direkt sehen darf.
//
// ------------------------------------------------------------ Fahreransicht (eigene Daten, über alle Organisationen)
// Basis: /api/ich. Quelle: Teamrennen in (nicht gesperrten) Organisationen, in denen ich Mitglied bin und einen Stint
// gefahren bin (nur Runden meiner Stints), plus mein privates Logbuch (Veranstaltung.BenutzerId = ich; alle Runden außer
// Stints mit anderem Fahrer). Beides läuft in derselben Abfrage zusammen (Quelle im Feld DatenQuelle).
//
//   GET  /api/ich/veranstaltungen[?orgId=]                                 -> 200 List<MeineVeranstaltungDto> (neueste zuerst)
//                                                                              | 404 (orgId fremd). Mit orgId nur Teamrennen dieser Org.
//        Meine Bestzeit und mein Platz in der Fahrer-Rangliste der Veranstaltung (Kart: alle Karts der Veranstaltung,
//        Auto: Fahrer im Auto meiner Bestzeit).
//   GET  /api/ich/strecken[?jahr=&von=&bis=]                               -> 200 List<MeineStreckeDto> (nach Streckenname)
//        Persönliche Streckenübersicht: beste gültige Runde je Strecke und Fahrzeugklasse (Typ + Klasse).
//   GET  /api/ich/fortschritt[?streckeId=&jahr=&von=&bis=&je=Veranstaltung&ausreisserProzent=&fensterMs=]
//                                                                           -> 200 List<FortschrittReiheDto> | 400
//        Saison-Fortschritt: je Strecke und Fahrzeugklasse eine Reihe, je Veranstaltung (oder je=Session) ein Punkt.
//   Filter jahr hat Vorrang vor von/bis (Datum der Session). 401 ohne Login.

/// <summary>Wonach die Einträge einer Rangliste gebildet werden.</summary>
public enum AuswertungArt
{
    /// <summary>Runden aus den Stints des Fahrers.</summary>
    Fahrer = 0,
    /// <summary>Alle Runden des Fahrzeugs.</summary>
    Fahrzeug = 1,
    /// <summary>Runden eines Stints.</summary>
    Stint = 2
}

/// <summary>Woher die Daten stammen.</summary>
public enum DatenQuelle
{
    Teamrennen = 0,
    Logbuch = 1
}

/// <summary>Ein Punkt im Saison-Fortschritt fasst die Runden einer Veranstaltung oder einer Session zusammen.</summary>
public enum FortschrittJe
{
    Veranstaltung = 0,
    Session = 1
}

// ------------------------------------------------------------ Vergleich

/// <summary>Veranstaltung, deren Daten in den Vergleich einfließen.</summary>
/// <param name="IstBezug">true = die angefragte Veranstaltung; false = gleiche Veranstaltung eines anderen Teams (nur Kart).</param>
public record AuswertungVeranstaltungDto(
    Guid Id,
    string Name,
    Guid? TeamId,
    string? TeamName,
    string? TeamFarbe,
    Guid StreckeId,
    string StreckeName,
    DateOnly Von,
    DateOnly Bis,
    bool IstBezug);

/// <summary>Auswahlliste für den Vergleich.</summary>
/// <param name="HatKart">In der Bezugs-Veranstaltung (bzw. Session) fahren Karts: andere Teams sind vergleichbar.</param>
/// <param name="HatAuto">In der Bezugs-Veranstaltung fahren Autos: Fahrer nur im selben Auto vergleichen.</param>
/// <param name="Veranstaltungen">Bezug zuerst, danach gleiche Veranstaltungen anderer Teams.</param>
public record VergleichsKandidatenDto(
    Guid VeranstaltungId,
    Guid? SessionId,
    bool HatKart,
    bool HatAuto,
    IReadOnlyList<AuswertungVeranstaltungDto> Veranstaltungen,
    IReadOnlyList<FahrerKandidatDto> Fahrer,
    IReadOnlyList<FahrzeugKandidatDto> Fahrzeuge,
    IReadOnlyList<StintKandidatDto> Stints);

/// <param name="IchSelbst">Der eingeloggte Benutzer.</param>
/// <param name="AnderesTeam">Fährt nur in einer gleichen Veranstaltung eines anderen Teams.</param>
/// <param name="FahrzeugIds">Fahrzeuge, in denen der Fahrer Stints hat (beim Auto für die Wahl des Autos).</param>
/// <param name="BestzeitMs">Schnellste gültige Runde im Vergleichsraum (null ohne gültige Runde).</param>
public record FahrerKandidatDto(
    Guid Id,
    string Name,
    bool IchSelbst,
    bool AnderesTeam,
    IReadOnlyList<string> TeamNamen,
    IReadOnlyList<Guid> FahrzeugIds,
    int? BestzeitMs,
    int AnzahlGueltig);

public record FahrzeugKandidatDto(
    Guid Id,
    string Name,
    FahrzeugTyp Typ,
    string? Klasse,
    string? Kartnummer,
    bool IchSelbst,
    bool AnderesTeam,
    IReadOnlyList<string> TeamNamen,
    int? BestzeitMs,
    int AnzahlGueltig);

public record StintKandidatDto(
    Guid Id,
    Guid VeranstaltungId,
    string? TeamName,
    bool AnderesTeam,
    Guid SessionId,
    SessionArt SessionArt,
    string? SessionName,
    DateTime SessionDatum,
    Guid FahrzeugId,
    string FahrzeugName,
    FahrzeugTyp FahrzeugTyp,
    Guid? FahrerId,
    string? FahrerName,
    bool IchSelbst,
    int VonRunde,
    int BisRunde,
    int? BestzeitMs,
    int AnzahlGueltig);

/// <summary>Rangliste nach schnellster gültiger Runde (Shared <c>Rangliste</c>).</summary>
/// <param name="FeldBestzeitMs">Referenz für <see cref="RanglistenZeileDto.AbstandZurFeldBestzeit"/>.</param>
/// <param name="Optionen">Tatsächlich verwendete Kennzahl-Optionen.</param>
public record RanglisteDto(
    AuswertungArt Art,
    Guid VeranstaltungId,
    Guid? SessionId,
    Guid? FahrzeugId,
    int? FeldBestzeitMs,
    KennzahlOptionen Optionen,
    IReadOnlyList<RanglistenZeileDto> Zeilen);

/// <param name="Platz">Ab 1, gleiche Bestzeit = gleicher Platz; null ohne gültige Runde (steht am Ende).</param>
/// <param name="Id">BenutzerId (Fahrer), FahrzeugId (Fahrzeug) oder StintId (Stint).</param>
/// <param name="Kennzahlen">Schnellste, Ø beste 5, Konstanz, Runden im Fenster.</param>
/// <param name="AbstandZumSchnellsten">Zum Schnellsten der Auswahl, in ms und %.</param>
/// <param name="AbstandZurFeldBestzeit">Zur Feld-Bestzeit, in ms und % (null ohne Feld-Bestzeit).</param>
public record RanglistenZeileDto(
    int? Platz,
    Guid Id,
    string Name,
    IReadOnlyList<string> TeamNamen,
    bool IchSelbst,
    bool AnderesTeam,
    KennzahlErgebnis Kennzahlen,
    Abstand? AbstandZumSchnellsten,
    Abstand? AbstandZurFeldBestzeit);

/// <summary>Auswahl für den Vergleich.</summary>
/// <param name="Ids">Ids passend zu <paramref name="Art"/> (aus <see cref="VergleichsKandidatenDto"/>), 1 bis 50.</param>
/// <param name="SessionId">Nur diese Session der Bezugs-Veranstaltung (null = ganze Veranstaltung).</param>
/// <param name="FahrzeugId">Nur Runden in diesem Fahrzeug (beim Auto zur Wahl des Autos).</param>
public record VergleichAnfrage(
    AuswertungArt Art,
    IReadOnlyList<Guid> Ids,
    Guid? SessionId = null,
    Guid? FahrzeugId = null,
    double? AusreisserProzent = null,
    int? FensterMs = null);

/// <param name="Verlaeufe">Je Eintrag die Rundenliste, in derselben Reihenfolge wie die Auswahl.</param>
public record VergleichDto(RanglisteDto Rangliste, IReadOnlyList<RundenVerlaufDto> Verlaeufe);

public record RundenVerlaufDto(Guid Id, string Name, IReadOnlyList<RundenPunktDto> Runden);

/// <summary>Eine Runde im Verlauf (x-Achse: <paramref name="Index"/>).</summary>
/// <param name="Index">Laufende Nummer ab 1 über alle Sessions des Eintrags (nach Session-Datum, dann Rundennummer).</param>
/// <param name="Nummer">Rundennummer im Fahrzeug der Session.</param>
public record RundenPunktDto(int Index, int Nummer, int ZeitMs, bool Gueltig, Guid SessionId);

// ------------------------------------------------------------ Stint-Vergleich

/// <param name="StintIds">2 bis 20 Stints; die Reihenfolge bestimmt die Spalten.</param>
/// <param name="AlleFelder">false = nur Setup-Felder mit Unterschied; true = alle Felder, die in einem Stint gesetzt sind.</param>
public record StintVergleichAnfrage(
    IReadOnlyList<Guid> StintIds,
    bool AlleFelder = false,
    double? AusreisserProzent = null,
    int? FensterMs = null);

/// <param name="Stints">In der Reihenfolge der Anfrage.</param>
/// <param name="Setup">Setup-Felder (Reihenfolge der Felder); Werte je Stint in derselben Reihenfolge wie <paramref name="Stints"/>.</param>
public record StintVergleichDto(
    IReadOnlyList<StintVergleichEintragDto> Stints,
    IReadOnlyList<SetupVergleichZeileDto> Setup,
    KennzahlOptionen Optionen);

/// <param name="Platz">Platz unter den verglichenen Stints (nach schnellster gültiger Runde).</param>
public record StintVergleichEintragDto(
    Guid StintId,
    Guid VeranstaltungId,
    string VeranstaltungName,
    Guid SessionId,
    SessionArt SessionArt,
    string? SessionName,
    DateTime SessionDatum,
    Guid FahrzeugId,
    string FahrzeugName,
    FahrzeugTyp FahrzeugTyp,
    Guid? FahrerId,
    string? FahrerName,
    int VonRunde,
    int BisRunde,
    int? Platz,
    KennzahlErgebnis Kennzahlen,
    Abstand? AbstandZumSchnellsten,
    IReadOnlyList<RundenPunktDto> Runden);

/// <param name="Werte">Wert je Stint (null = nicht gesetzt), Reihenfolge wie <see cref="StintVergleichDto.Stints"/>.</param>
/// <param name="Unterschiedlich">true, wenn sich mindestens ein Stint unterscheidet (Shared <c>SetupLogik.Unterschiede</c>).</param>
public record SetupVergleichZeileDto(
    Guid FeldId,
    string FeldName,
    string? Einheit,
    string? Gruppe,
    IReadOnlyList<string?> Werte,
    bool Unterschiedlich);

// ------------------------------------------------------------ Fahreransicht

/// <summary>Eine Veranstaltung, in der ich gefahren bin.</summary>
/// <param name="MeineBestzeitMs">Meine schnellste gültige Runde (null ohne gültige Runde).</param>
/// <param name="Platz">Mein Platz in der Fahrer-Rangliste (null im Logbuch oder ohne gültige Runde).</param>
/// <param name="AnzahlFahrer">Anzahl Fahrer mit gültiger Runde in dieser Rangliste.</param>
public record MeineVeranstaltungDto(
    Guid Id,
    string Name,
    DatenQuelle Quelle,
    Guid? OrganisationId,
    string? OrganisationName,
    Guid? TeamId,
    string? TeamName,
    Guid StreckeId,
    string StreckeName,
    DateOnly Von,
    DateOnly Bis,
    int? MeineBestzeitMs,
    double? MeinDurchschnittBesteMs,
    int MeineRundenGueltig,
    int? Platz,
    int AnzahlFahrer);

/// <summary>Eine Strecke der persönlichen Übersicht.</summary>
/// <param name="BestzeitMs">Beste gültige Runde über alle Klassen.</param>
/// <param name="Klassen">Je Fahrzeugtyp und Klasse die Bestzeit (schnellste zuerst).</param>
public record MeineStreckeDto(
    Guid StreckeId,
    string StreckeName,
    string? Ort,
    string? Variante,
    bool Offiziell,
    int BestzeitMs,
    IReadOnlyList<StreckenKlasseDto> Klassen);

/// <param name="Klasse">Fahrzeugklasse, z. B. „Rotax Max Junior“; null z. B. bei Leihkarts.</param>
/// <param name="Datum">Datum der Session mit der Bestzeit.</param>
/// <param name="AnzahlVeranstaltungen">In wie vielen Veranstaltungen ich hier in dieser Klasse gültige Runden habe.</param>
public record StreckenKlasseDto(
    FahrzeugTyp FahrzeugTyp,
    string? Klasse,
    int BestzeitMs,
    DateTime Datum,
    DatenQuelle Quelle,
    Guid VeranstaltungId,
    string VeranstaltungName,
    Guid SessionId,
    Guid FahrzeugId,
    string FahrzeugName,
    int AnzahlVeranstaltungen,
    int AnzahlRundenGueltig);

/// <summary>Eine Linie im Fortschritts-Diagramm.</summary>
public record FortschrittReiheDto(
    Guid StreckeId,
    string StreckeName,
    FahrzeugTyp FahrzeugTyp,
    string? Klasse,
    IReadOnlyList<FortschrittPunktDto> Punkte);

/// <param name="Datum">Erste Session mit gültiger Runde (je Veranstaltung) bzw. Datum der Session.</param>
/// <param name="SessionId">Nur bei je=Session.</param>
/// <param name="BisherBesteMs">Persönliche Bestzeit bis einschließlich dieses Punkts (laufendes Minimum).</param>
/// <param name="NeueBestzeit">true, wenn dieser Punkt die bisherige Bestzeit unterbietet (oder der erste ist).</param>
public record FortschrittPunktDto(
    DateTime Datum,
    Guid VeranstaltungId,
    string VeranstaltungName,
    Guid? SessionId,
    SessionArt? SessionArt,
    DatenQuelle Quelle,
    int BestzeitMs,
    double? DurchschnittBesteMs,
    bool DurchschnittBesteUnvollstaendig,
    double? KonstanzMs,
    int AnzahlGueltig,
    int BisherBesteMs,
    bool NeueBestzeit);
