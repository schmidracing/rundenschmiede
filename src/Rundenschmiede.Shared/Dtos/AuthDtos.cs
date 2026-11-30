namespace Rundenschmiede.Shared.Dtos;

// Vertrag zwischen Client und API für Login und Einladungen.
// Endpunkte:
//   POST /api/auth/login                 LoginAnfrage        -> 200 AktuellerBenutzerDto | 401
//   POST /api/auth/logout                                    -> 204
//   GET  /api/auth/ich                                       -> 200 AktuellerBenutzerDto | 401
//   GET  /api/einladungen/{token}                            -> 200 EinladungInfoDto | 404 (unbekannt/abgelaufen/angenommen)
//   POST /api/einladungen/annehmen       EinladungAnnehmenAnfrage -> 200 AktuellerBenutzerDto (eingeloggt) | 400 ProblemDetails
//
// Ergänzt in Teil 1A ("Passwort vergessen" läuft über den Org-Admin, Konzept Kap. 4):
//   POST /api/organisationen/{orgId}/mitglieder/{benutzerId}/passwort-zuruecksetzen
//                                                            -> 200 PasswortResetLinkDto | 401
//                                                               | 403 (kein Org-Admin; oder das Konto ist Plattform-Admin oder
//                                                                      gehört auch zu einer Organisation, in der man nicht Admin ist)
//                                                               | 404 (fremde Organisation oder kein Mitglied)
//   POST /api/auth/passwort-zuruecksetzen PasswortZuruecksetzenAnfrage (anonym)
//                                                            -> 204 | 400 ProblemDetails (Link ungültig/abgelaufen, Passwort zu schwach)
//
// Eigenes Passwort ändern (angemeldet):
//   POST /api/auth/passwort-aendern      PasswortAendernAnfrage
//                                                            -> 204 | 400 ProblemDetails (bisheriges Passwort falsch, neues zu schwach) | 401
//
// Fehler kommen als ProblemDetails, die deutsche Meldung steht in Title und Detail.
// Abgelehnte Einladung beim Annehmen (unbekannt, abgelaufen, schon verwendet, widerrufen): 400.

public record LoginAnfrage(string Email, string Passwort);

public record OrgKurzDto(Guid Id, string Name, bool IstOrgAdmin);

public record TeamRolleDto(Guid TeamId, string TeamName, Guid OrganisationId, TeamRolle Rolle);

public record AktuellerBenutzerDto(
    Guid Id,
    string Benutzername,
    string Email,
    bool IstPlattformAdmin,
    bool ProfilOeffentlich,
    IReadOnlyList<OrgKurzDto> Organisationen,
    IReadOnlyList<TeamRolleDto> TeamRollen);

/// <summary>Info zur Einladung, bevor sie angenommen wird.</summary>
/// <param name="KontoExistiert">true: Konto mit dieser E-Mail gibt es schon, nur Passwort zum Bestätigen nötig, kein Benutzername.</param>
public record EinladungInfoDto(string Email, string OrganisationName, bool KontoExistiert);

/// <param name="Benutzername">Nur nötig, wenn noch kein Konto existiert.</param>
public record EinladungAnnehmenAnfrage(string Token, string? Benutzername, string Passwort);

/// <summary>Link zum Zurücksetzen des Passworts, den der Org-Admin manuell weitergibt.</summary>
/// <param name="Link">Relativer Pfad <c>/passwort-zuruecksetzen?email=...&amp;token=...</c> (Werte URL-kodiert).</param>
/// <param name="GueltigBis">Bis wann der Link gilt (UTC).</param>
public record PasswortResetLinkDto(string Link, DateTime GueltigBis);

/// <summary>Neues Passwort setzen. Email und Token kommen aus dem Link.</summary>
public record PasswortZuruecksetzenAnfrage(string Email, string Token, string NeuesPasswort);

/// <summary>Eigenes Passwort ändern. Das bisherige Passwort muss stimmen.</summary>
public record PasswortAendernAnfrage(string AltesPasswort, string NeuesPasswort);
