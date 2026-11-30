using Rundenschmiede.Shared.Auswertung;
using Rundenschmiede.Shared.Import;

namespace Rundenschmiede.Shared.Dtos;

// Vertrag zwischen Client und API für die Renndaten eines Teams (Teamrennen, Besitzer = Team).
// Basis: /api/organisationen/{orgId}/veranstaltungen     (im Folgenden {v} = .../veranstaltungen/{vId})
//
// Rechte (Berechtigungsdienst, Konzept Kap. 3):
//   Sehen:      Org-Admin alles; Teamleiter/Mechaniker die Veranstaltungen ihres Teams (heute oder im Zeitraum
//               der Veranstaltung aktiv); Fahrer nur Veranstaltungen, in denen sie einen Stint gefahren sind.
//   Bearbeiten: Org-Admin oder Teamleiter (heute aktiv) des Teams.
//   Setups:     Org-Admin, Teamleiter oder Mechaniker (heute aktiv). Mechaniker dürfen sonst nichts ändern.
//   401 ohne Login
//   404 Organisation fremd/gesperrt, Objekt existiert nicht oder ist für den Benutzer nicht sichtbar
//   403 sichtbar, aber keine Rechte zum Ändern
//   400 Eingabe ungültig (deutsche Meldung), 409 Konflikt (z. B. Fahrzeug schon in der Session)
// Fehler kommen als ProblemDetails, die deutsche Meldung steht in Title und Detail.
// Zeiten immer in Millisekunden. Enums als Zahl.
//
// Veranstaltungen
//   GET    /api/organisationen/{orgId}/veranstaltungen[?teamId=]             -> 200 List<VeranstaltungListeDto> (neueste zuerst)
//   GET    {v}                                                              -> 200 VeranstaltungDto (inkl. Sessions)
//   POST   /api/organisationen/{orgId}/veranstaltungen  VeranstaltungAnlegenAnfrage
//                                                                           -> 201 VeranstaltungDto | 400 (Strecke fehlt/nicht offiziell,
//                                                                              Bis vor Von) | 403 | 404 (Team fremd)
//   PUT    {v}  VeranstaltungAendernAnfrage                                 -> 200 VeranstaltungDto | 400 | 403 | 404
//   DELETE {v}                                                              -> 204 | 403 | 404 (löscht Sessions, Runden, Stints mit)
//
// Sessions
//   POST   {v}/sessions             SessionSpeichernAnfrage                 -> 201 SessionDetailDto | 400 | 403 | 404
//   PUT    {v}/sessions/{sId}       SessionSpeichernAnfrage                 -> 200 SessionDetailDto | 400 | 403 | 404
//   DELETE {v}/sessions/{sId}                                               -> 204 | 403 | 404
//   GET    {v}/sessions/{sId}                                               -> 200 SessionDetailDto (alles für die Session-Seite:
//                                                                              Fahrzeuge, Runden, Stints, Kennzahlen)
//
// Fahrzeuge der Session ({sf} = {v}/sessions/{sId}/fahrzeuge/{sfId})
//   POST   {v}/sessions/{sId}/fahrzeuge   SessionFahrzeugAnlegenAnfrage    -> 201 SessionFahrzeugDto | 400 (Fahrzeug nicht in der
//                                                                              Organisation) | 403 | 404 | 409 (schon in der Session)
//   DELETE {sf}                                                             -> 204 | 403 | 404 (löscht Runden und Stints mit)
//
// Runden (Konzept Kap. 6: alle Import-Wege landen in derselben Vorschau)
//   POST   {sf}/runden/vorschau     RundenVorschauAnfrage                   -> 200 RundenVorschauDto | 403 | 404. Speichert nichts.
//   PUT    {sf}/runden              RundenSpeichernAnfrage                  -> 200 SessionFahrzeugDto | 400 | 403 | 404
//          (ersetzt alle Runden; ohne Stints bleiben die bisherigen Stints und müssen zu den neuen Runden passen)
//   PUT    {sf}/runden/{nummer}     RundeAendernAnfrage                     -> 200 SessionFahrzeugDto | 400 | 403 | 404
//
// Stints
//   PUT    {sf}/stints              StintsSpeichernAnfrage                  -> 200 SessionFahrzeugDto | 400 | 403 | 404
//          (ersetzt die Liste; Einträge mit Id werden geändert, ohne Id neu angelegt, fehlende gelöscht)
//   POST   {sf}/stints              StintSpeichernAnfrage                   -> 201 StintDto | 400 | 403 | 404
//   PUT    {sf}/stints/{stintId}    StintSpeichernAnfrage                   -> 200 StintDto | 400 | 403 | 404
//   DELETE {sf}/stints/{stintId}                                            -> 204 | 403 | 404
//   Regeln: VonRunde <= BisRunde, innerhalb der vorhandenen Runden (kleinste..größte Nummer), keine Überlappung.
//           Fahrer (optional) muss Mitglied der Organisation sein, eine Fahrer-Rolle im Team ist nicht nötig.
//           Neue Stints übernehmen das Setup des vorherigen Stints (siehe StintSetupDto.VorherigerStintId).
//
// Setup pro Stint (nicht bei Leihkart: 400)
//   GET    {sf}/stints/{stintId}/setup                                     -> 200 StintSetupDto
//   PUT    {sf}/stints/{stintId}/setup          StintSetupSpeichernAnfrage -> 200 StintSetupDto | 400 (Feld unbekannt) | 403 | 404
//   POST   {sf}/stints/{stintId}/setup/vorlage/{vorlageId}                -> 200 StintSetupDto | 400 (Vorlage eines anderen
//                                                                              Fahrzeugs) | 403 | 404

// ------------------------------------------------------------ Veranstaltungen

/// <summary>Eintrag in der Veranstaltungsliste.</summary>
public record VeranstaltungListeDto(
    Guid Id,
    string Name,
    Guid TeamId,
    string TeamName,
    string? TeamFarbe,
    Guid StreckeId,
    string StreckeName,
    DateOnly Von,
    DateOnly Bis,
    int AnzahlSessions);

/// <param name="DarfBearbeiten">Eingeloggter Benutzer darf Veranstaltung, Sessions, Runden und Stints ändern.</param>
/// <param name="DarfSetupsBearbeiten">Eingeloggter Benutzer darf Setups bei Stints ändern.</param>
public record VeranstaltungDto(
    Guid Id,
    string Name,
    Guid TeamId,
    string TeamName,
    string? TeamFarbe,
    Guid StreckeId,
    string StreckeName,
    DateOnly Von,
    DateOnly Bis,
    IReadOnlyList<SessionKurzDto> Sessions,
    bool DarfBearbeiten,
    bool DarfSetupsBearbeiten);

/// <summary>Session in der Übersicht einer Veranstaltung (nach Datum sortiert).</summary>
public record SessionKurzDto(
    Guid Id,
    SessionArt Art,
    string? Name,
    DateTime Datum,
    int? FeldBestzeitMs,
    int AnzahlFahrzeuge,
    int AnzahlRunden);

/// <param name="TeamId">Team der Organisation, für das man Renndaten bearbeiten darf.</param>
/// <param name="StreckeId">Muss eine offizielle Strecke sein.</param>
public record VeranstaltungAnlegenAnfrage(Guid TeamId, string Name, Guid StreckeId, DateOnly Von, DateOnly Bis);

/// <summary>Team kann nachträglich nicht geändert werden.</summary>
public record VeranstaltungAendernAnfrage(string Name, Guid StreckeId, DateOnly Von, DateOnly Bis);

// ------------------------------------------------------------ Sessions

/// <param name="FeldBestzeitMs">Bestzeit des Feldes in ms (optional).</param>
/// <param name="FeldBestzeit">Alternativ als Text, z. B. "1:02.345" oder "62,345". Hat Vorrang vor <paramref name="FeldBestzeitMs"/>.</param>
public record SessionSpeichernAnfrage(
    SessionArt Art,
    string? Name,
    DateTime Datum,
    string? Wetter,
    decimal? LuftTemperatur,
    decimal? AsphaltTemperatur,
    string? Notizen,
    int? FeldBestzeitMs = null,
    string? FeldBestzeit = null);

/// <summary>Alles für die Session-Seite in einem Aufruf.</summary>
public record SessionDetailDto(
    Guid Id,
    Guid VeranstaltungId,
    SessionArt Art,
    string? Name,
    DateTime Datum,
    string? Wetter,
    decimal? LuftTemperatur,
    decimal? AsphaltTemperatur,
    string? Notizen,
    int? FeldBestzeitMs,
    IReadOnlyList<SessionFahrzeugDto> Fahrzeuge,
    bool DarfBearbeiten,
    bool DarfSetupsBearbeiten);

/// <summary>Ein Fahrzeug in der Session mit Runden, Stints und Kennzahlen.</summary>
/// <param name="Id">Id des Session-Fahrzeugs (für die Routen {sf}).</param>
/// <param name="FahrzeugId">Id des Fahrzeugs (Stammdaten).</param>
/// <param name="Kennzahlen">Kennzahlen über alle gültigen Runden des Fahrzeugs (Konzept Kap. 7).</param>
/// <param name="AbstandZurFeldBestzeit">Abstand der schnellsten Runde zur Feld-Bestzeit der Session, falls beides vorhanden.</param>
public record SessionFahrzeugDto(
    Guid Id,
    Guid FahrzeugId,
    string FahrzeugName,
    FahrzeugTyp FahrzeugTyp,
    string? Kartnummer,
    IReadOnlyList<RundeDto> Runden,
    IReadOnlyList<StintDto> Stints,
    KennzahlErgebnis Kennzahlen,
    Abstand? AbstandZurFeldBestzeit);

/// <param name="Grund">Nur bei ungültigen Runden gesetzt.</param>
public record RundeDto(Guid Id, int Nummer, int ZeitMs, bool Gueltig, UngueltigGrund? Grund);

/// <param name="FahrerName">Benutzername des Fahrers oder null, wenn noch keiner zugeordnet ist.</param>
/// <param name="Kennzahlen">Kennzahlen über die gültigen Runden VonRunde..BisRunde.</param>
public record StintDto(
    Guid Id,
    int VonRunde,
    int BisRunde,
    Guid? FahrerBenutzerId,
    string? FahrerName,
    string? Notizen,
    KennzahlErgebnis Kennzahlen);

public record SessionFahrzeugAnlegenAnfrage(Guid FahrzeugId);

// ------------------------------------------------------------ Runden

/// <summary>Eine Runde zum Speichern oder für die Vorschau.</summary>
/// <param name="Nummer">Ab 1, eindeutig pro Fahrzeug in der Session.</param>
/// <param name="ZeitMs">Rundenzeit in ms (10 s bis 60 min).</param>
/// <param name="Grund">Nur bei Gueltig = false, Standard dann Sonstiges.</param>
public record RundeEingabeDto(int Nummer, int ZeitMs, bool Gueltig = true, UngueltigGrund? Grund = null);

/// <summary>
/// Eingabe für die Vorschau: entweder <paramref name="Text"/> (eingefügte Zeiten oder CSV-Inhalt, siehe RundenParser)
/// oder eine fertige Rundenliste (für spätere Import-Wege wie Speedhive oder OCR). Ist Text gesetzt, wird er verwendet.
/// </summary>
public record RundenVorschauAnfrage(string? Text, IReadOnlyList<RundeEingabeDto>? Runden = null);

/// <summary>Ergebnis der Vorschau. Wird nicht gespeichert; zum Speichern Runden (ggf. korrigiert) per PUT .../runden schicken.</summary>
/// <param name="Runden">Gelesene Runden, vorgeschlagene ungültige Runden schon markiert.</param>
/// <param name="Fehler">Zeilen, die nicht gelesen werden konnten (bei einer Rundenliste: Zeile = Position ab 1).</param>
/// <param name="Stints">Vorgeschlagene Stint-Grenzen (anhand langsamer Boxenrunden).</param>
/// <param name="BoxenRunden">Als Boxen-Einfahrt erkannte Rundennummern.</param>
/// <param name="Hinweise">Deutsche Hinweise, z. B. bei mehrdeutigen langsamen Blöcken.</param>
/// <param name="Kennzahlen">Kennzahlen mit den vorgeschlagenen Markierungen.</param>
public record RundenVorschauDto(
    IReadOnlyList<VorschauRundeDto> Runden,
    IReadOnlyList<ImportFehler> Fehler,
    IReadOnlyList<StintGrenze> Stints,
    IReadOnlyList<int> BoxenRunden,
    IReadOnlyList<string> Hinweise,
    KennzahlErgebnis Kennzahlen);

/// <param name="Zeile">Zeile in der Eingabe (ab 1), bei einer Rundenliste die Position.</param>
/// <param name="Vorgeschlagen">true, wenn die Markierung als ungültig aus dem Vorschlag stammt.</param>
public record VorschauRundeDto(int Nummer, int ZeitMs, int Zeile, bool Gueltig, UngueltigGrund? Grund, bool Vorgeschlagen);

/// <param name="Runden">Komplette neue Rundenliste, ersetzt die bisherige.</param>
/// <param name="Stints">Optional: Stints gleich mitspeichern (wie PUT .../stints). null = bisherige Stints behalten.</param>
public record RundenSpeichernAnfrage(IReadOnlyList<RundeEingabeDto> Runden, IReadOnlyList<StintEingabeDto>? Stints = null);

/// <summary>Einzelne Runde ändern. null-Felder bleiben unverändert.</summary>
/// <param name="Zeit">Neue Zeit als Text ("1:02.345"), hat Vorrang vor <paramref name="ZeitMs"/>.</param>
/// <param name="Grund">Bei Gueltig = false; ohne Angabe bleibt der bisherige Grund bzw. Sonstiges.</param>
public record RundeAendernAnfrage(bool? Gueltig = null, UngueltigGrund? Grund = null, int? ZeitMs = null, string? Zeit = null);

// ------------------------------------------------------------ Stints

/// <param name="Id">Bestehender Stint (ändern) oder null (neu anlegen).</param>
public record StintEingabeDto(Guid? Id, int VonRunde, int BisRunde, Guid? FahrerBenutzerId, string? Notizen = null);

public record StintsSpeichernAnfrage(IReadOnlyList<StintEingabeDto> Stints);

public record StintSpeichernAnfrage(int VonRunde, int BisRunde, Guid? FahrerBenutzerId, string? Notizen = null);

// ------------------------------------------------------------ Setup

/// <param name="Werte">FeldId → Wert. Nur gesetzte Werte.</param>
/// <param name="VorherigerStintId">
/// Vorheriger Stint: der Stint davor im selben Fahrzeug dieser Session, sonst der letzte Stint dieses Fahrzeugs
/// in einer früheren Session (nach Datum). null, wenn es keinen gibt.
/// </param>
/// <param name="Unterschiede">Unterschiede zum vorherigen Stint (Reihenfolge der Setup-Felder).</param>
public record StintSetupDto(
    Guid StintId,
    IReadOnlyDictionary<Guid, string?> Werte,
    Guid? VorherigerStintId,
    IReadOnlyList<SetupUnterschiedDto> Unterschiede);

public record SetupUnterschiedDto(Guid FeldId, string FeldName, string? Alt, string? Neu);

/// <summary>Setzt alle Werte des Stints. Fehlende oder leere Felder werden entfernt.</summary>
/// <param name="Werte">FeldId → Wert. Felder müssen zur Organisation und zum Fahrzeugtyp passen.</param>
public record StintSetupSpeichernAnfrage(IReadOnlyDictionary<Guid, string?> Werte);
