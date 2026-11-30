namespace Rundenschmiede.Shared.Dtos;

// Vertrag zwischen Client und API für Stammdaten: Fahrzeuge, Strecken, Setup-Felder und Setup-Vorlagen.
// Allgemein:
//   401 ohne Login
//   404 wenn man nicht Mitglied der Organisation ist (fremd, gesperrt) oder das Objekt nicht existiert/fremd ist
//   403 wenn man Mitglied ist, aber nicht bearbeiten darf
//   400 bei ungültigen Eingaben, 409 bei Konflikten (doppelter Name, Objekt wird noch verwendet)
// Fehler kommen als ProblemDetails, die deutsche Meldung steht in Title und Detail.
// Löschen ist überall Soft Delete (Datensatz bleibt mit Geloescht = true in der Datenbank).
// Enums werden als Zahl übertragen; in Query-Parametern geht auch der Name (?typ=EigenesKart).
//
// Fahrzeuge der Organisation (Lesen: alle Mitglieder. Anlegen/Ändern/Löschen: Org-Admin.
// Zusätzlich darf ein heute aktiver Teamleiter eines Teams der Organisation Leihkarts anlegen.)
//   GET    /api/organisationen/{orgId}/fahrzeuge?typ=Leihkart&streckeId=..   -> 200 List<FahrzeugDto>
//          (beide Filter optional; sortiert nach Typ, dann Name)
//   GET    /api/organisationen/{orgId}/fahrzeuge/{id}                          -> 200 FahrzeugDto | 404
//   POST   /api/organisationen/{orgId}/fahrzeuge        FahrzeugSpeichernAnfrage
//                                                       -> 201 FahrzeugDto | 400 | 403 | 409 (Leihkart mit Nummer gibt es schon)
//   PUT    /api/organisationen/{orgId}/fahrzeuge/{id}   FahrzeugSpeichernAnfrage
//                                                       -> 200 FahrzeugDto | 400 (u. a. Typ geändert) | 403 | 404 | 409
//   DELETE /api/organisationen/{orgId}/fahrzeuge/{id}  -> 204 | 403 | 404 | 409 (Fahrzeug ist in Sessions eingetragen)
//          (löscht auch die Setup-Vorlagen des Fahrzeugs)
//
// Strecken (alle Angemeldeten)
//   GET    /api/strecken                                -> 200 List<StreckeDto>
//          (offizielle Strecken + eigene private Strecken des Benutzers, sortiert nach Name)
//   GET    /api/strecken/{id}                           -> 200 StreckeDto | 404 (fremde private Strecke)
//
// Offizielle Strecken verwalten (nur Plattform-Admin, sonst 403)
//   GET    /api/admin/strecken                          -> 200 List<StreckeDto> (nur offizielle)
//   POST   /api/admin/strecken          StreckeSpeichernAnfrage -> 201 StreckeDto | 400 | 409 (Name + Variante gibt es schon)
//   PUT    /api/admin/strecken/{id}     StreckeSpeichernAnfrage -> 200 StreckeDto | 400 | 404 | 409
//   DELETE /api/admin/strecken/{id}                     -> 204 | 404 | 409 (Strecke wird von Veranstaltungen/Fahrzeugen verwendet)
//
// Setup-Felder der Organisation pro Fahrzeugtyp (nur EigenesKart und Auto; Leihkart -> 400)
// (Lesen: alle Mitglieder. Bearbeiten: Org-Admin.)
// Hat die Organisation für den Typ noch nie Felder gehabt, wird beim ersten Lesen/Anlegen die Startvorlage
// angelegt (siehe Shared/Setup/SetupStartvorlage.cs).
//   GET    /api/organisationen/{orgId}/setup-felder?typ=EigenesKart        -> 200 List<SetupFeldDto> | 400
//          (sortiert nach Reihenfolge)
//   POST   /api/organisationen/{orgId}/setup-felder               SetupFeldAnlegenAnfrage
//                                                                -> 201 SetupFeldDto | 400 | 403 | 409 (Name gibt es schon)
//   PUT    /api/organisationen/{orgId}/setup-felder/{id}          SetupFeldAendernAnfrage
//                                                                -> 200 SetupFeldDto | 400 | 403 | 404 | 409
//   PUT    /api/organisationen/{orgId}/setup-felder/reihenfolge   SetupFeldReihenfolgeAnfrage
//                                                                -> 200 List<SetupFeldDto> | 400 | 403
//   DELETE /api/organisationen/{orgId}/setup-felder/{id}          -> 204 | 403 | 404
//          (vorhandene Werte in Stints und Vorlagen bleiben in der Datenbank, werden aber nicht mehr angezeigt)
//
// Setup-Vorlagen eines Fahrzeugs (nur EigenesKart und Auto; Leihkart -> 400)
// (Lesen: alle Mitglieder. Bearbeiten: Org-Admin oder heute aktiver Teamleiter/Mechaniker eines Teams der Organisation.)
//   GET    /api/organisationen/{orgId}/fahrzeuge/{fahrzeugId}/setup-vorlagen        -> 200 List<SetupVorlageKurzDto>
//   GET    /api/organisationen/{orgId}/fahrzeuge/{fahrzeugId}/setup-vorlagen/{id}   -> 200 SetupVorlageDto | 404
//   POST   /api/organisationen/{orgId}/fahrzeuge/{fahrzeugId}/setup-vorlagen        SetupVorlageSpeichernAnfrage
//                                                        -> 201 SetupVorlageDto | 400 (Feld passt nicht) | 403 | 404 | 409 (Name)
//   PUT    /api/organisationen/{orgId}/fahrzeuge/{fahrzeugId}/setup-vorlagen/{id}   SetupVorlageSpeichernAnfrage
//                                                        -> 200 SetupVorlageDto | 400 | 403 | 404 | 409
//   DELETE /api/organisationen/{orgId}/fahrzeuge/{fahrzeugId}/setup-vorlagen/{id}   -> 204 | 403 | 404

// ---------------------------------------------------------------- Fahrzeuge

/// <param name="Name">Anzeigename. Leihkart ohne eigenen Namen: automatisch „Kart 12 (Wachauring)“.</param>
/// <param name="StreckeId">Nur Leihkart: Bahn.</param>
/// <param name="StreckeName">Nur Leihkart: Name der Bahn.</param>
/// <param name="Kartnummer">Nur Leihkart.</param>
/// <param name="Klasse">EigenesKart/Auto, z. B. „Rotax Max Junior“.</param>
/// <param name="Chassis">Nur EigenesKart.</param>
/// <param name="Modell">Nur Auto.</param>
/// <param name="HatSetup">false bei Leihkart (keine Setup-Felder, keine Vorlagen).</param>
public record FahrzeugDto(
    Guid Id,
    FahrzeugTyp Typ,
    string Name,
    Guid? StreckeId,
    string? StreckeName,
    string? Kartnummer,
    string? Klasse,
    string? Chassis,
    string? Modell,
    bool HatSetup);

/// <summary>
/// Pflichtfelder je Typ:
/// <list type="bullet">
/// <item>Leihkart: StreckeId (offizielle Strecke) und Kartnummer. Name optional (leer = automatisch).
///       Klasse, Chassis, Modell werden ignoriert.</item>
/// <item>EigenesKart: Name. Klasse und Chassis optional. StreckeId, Kartnummer, Modell werden ignoriert.</item>
/// <item>Auto: Name. Klasse und Modell optional. StreckeId, Kartnummer, Chassis werden ignoriert.</item>
/// </list>
/// Texte werden getrimmt, leere Texte als null gespeichert. Der Typ kann beim Ändern nicht gewechselt werden.
/// </summary>
public record FahrzeugSpeichernAnfrage(
    FahrzeugTyp Typ,
    string? Name,
    Guid? StreckeId = null,
    string? Kartnummer = null,
    string? Klasse = null,
    string? Chassis = null,
    string? Modell = null);

// ---------------------------------------------------------------- Strecken

/// <param name="Ort">z. B. „Melk“.</param>
/// <param name="Variante">z. B. „Grand Prix“, null wenn es nur eine gibt oder unbekannt.</param>
/// <param name="LaengeMeter">Länge in Metern, null wenn unbekannt.</param>
/// <param name="Offiziell">Offizielle Strecke (vom Plattform-Admin), für alle sichtbar.</param>
/// <param name="Eigene">Private Strecke des eingeloggten Benutzers (kommt mit dem privaten Logbuch).</param>
/// <param name="Vorgeschlagen">Private Strecke wurde als offiziell vorgeschlagen.</param>
public record StreckeDto(
    Guid Id,
    string Name,
    string? Ort,
    string? Variante,
    int? LaengeMeter,
    bool Offiziell,
    bool Eigene,
    bool Vorgeschlagen);

/// <param name="Name">Pflicht. Name + Variante sind unter den offiziellen Strecken eindeutig.</param>
/// <param name="LaengeMeter">Optional, 1 bis 100000.</param>
public record StreckeSpeichernAnfrage(string Name, string? Ort, string? Variante, int? LaengeMeter);

// ---------------------------------------------------------------- Setup-Felder

/// <param name="Einheit">z. B. „bar“, „mm“, „Zähne“, „Klicks“, null = Freitext ohne Einheit.</param>
/// <param name="Gruppe">Gruppe zur Anzeige, z. B. „Reifen“, „Fahrwerk“.</param>
/// <param name="Reihenfolge">Aufsteigend sortieren (Abstände sind erlaubt).</param>
public record SetupFeldDto(
    Guid Id,
    FahrzeugTyp Fahrzeugtyp,
    string Name,
    string? Einheit,
    string? Gruppe,
    int Reihenfolge);

/// <param name="Fahrzeugtyp">EigenesKart oder Auto.</param>
/// <param name="Name">Pflicht, pro Organisation und Typ eindeutig.</param>
/// <param name="Reihenfolge">Optional, leer = ans Ende.</param>
public record SetupFeldAnlegenAnfrage(FahrzeugTyp Fahrzeugtyp, string Name, string? Einheit, string? Gruppe, int? Reihenfolge = null);

/// <summary>Umbenennen, Einheit/Gruppe ändern. Reihenfolge optional (leer = unverändert). Der Typ bleibt.</summary>
public record SetupFeldAendernAnfrage(string Name, string? Einheit, string? Gruppe, int? Reihenfolge = null);

/// <summary>Neue Reihenfolge aller Felder eines Typs.</summary>
/// <param name="FeldIds">Alle (nicht gelöschten) Felder des Typs genau einmal, in der neuen Reihenfolge.</param>
public record SetupFeldReihenfolgeAnfrage(FahrzeugTyp Fahrzeugtyp, IReadOnlyList<Guid> FeldIds);

// ---------------------------------------------------------------- Setup-Vorlagen

public record SetupVorlageKurzDto(Guid Id, Guid FahrzeugId, string Name);

/// <param name="Werte">FeldId → Wert. Nur gesetzte Werte von nicht gelöschten Feldern.</param>
public record SetupVorlageDto(Guid Id, Guid FahrzeugId, string Name, IReadOnlyDictionary<Guid, string?> Werte);

/// <param name="Name">Pflicht, pro Fahrzeug eindeutig, z. B. „Standard Regen“.</param>
/// <param name="Werte">
/// FeldId → Wert. Nur Setup-Felder derselben Organisation und des Fahrzeugtyps (sonst 400).
/// Leere Werte werden nicht gespeichert. Beim Ändern ersetzt die Liste alle bisherigen Werte.
/// </param>
public record SetupVorlageSpeichernAnfrage(string Name, IReadOnlyDictionary<Guid, string?>? Werte);
