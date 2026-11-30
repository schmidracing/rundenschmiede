namespace Rundenschmiede.Shared.Dtos;

// Vertrag zwischen Client und API für die Verwaltung einer Organisation.
// Rechte: Lesen dürfen alle Mitglieder, Bearbeiten nur Org-Admins.
//   401 ohne Login
//   404 wenn man nicht Mitglied ist (fremde Organisation, Organisation gesperrt) oder das Objekt nicht existiert
//   403 wenn man Mitglied, aber kein Org-Admin ist und etwas ändern will
//   409 bei Konflikten (letzter Org-Admin, Team hat noch Veranstaltungen)
// Fehler kommen als ProblemDetails, die deutsche Meldung steht in Title und Detail.
//
// Organisation
//   GET    /api/organisationen/{orgId}                                   -> 200 OrganisationDto
//
// Teams
//   GET    /api/organisationen/{orgId}/teams                             -> 200 List<TeamDto>
//   GET    /api/organisationen/{orgId}/teams/{teamId}                    -> 200 TeamDto | 404
//   POST   /api/organisationen/{orgId}/teams          TeamSpeichernAnfrage -> 201 TeamDto | 400 | 403
//   PUT    /api/organisationen/{orgId}/teams/{teamId} TeamSpeichernAnfrage -> 200 TeamDto | 400 | 403 | 404
//   DELETE /api/organisationen/{orgId}/teams/{teamId}                    -> 204 | 403 | 404 | 409 (Team hat Veranstaltungen)
//
// Team-Mitglieder (Rollen mit Von/Bis; eine Person kann mehrere Teams und Rollen haben)
//   GET    /api/organisationen/{orgId}/teams/{teamId}/mitglieder                         -> 200 List<TeamMitgliedDto>
//   POST   /api/organisationen/{orgId}/teams/{teamId}/mitglieder     TeamMitgliedAnlegenAnfrage
//                                                                     -> 201 TeamMitgliedDto | 400 (kein Org-Mitglied, Bis vor Von) | 403 | 404
//   PUT    /api/organisationen/{orgId}/teams/{teamId}/mitglieder/{id} TeamMitgliedAendernAnfrage
//                                                                     -> 200 TeamMitgliedDto | 400 | 403 | 404
//   DELETE /api/organisationen/{orgId}/teams/{teamId}/mitglieder/{id}                    -> 204 | 403 | 404
//
// Mitglieder der Organisation
//   GET    /api/organisationen/{orgId}/mitglieder                                        -> 200 List<MitgliedDto>
//   PUT    /api/organisationen/{orgId}/mitglieder/{benutzerId}/orgadmin  OrgAdminSetzenAnfrage
//                                                                     -> 200 MitgliedDto | 403 | 404 | 409 (letzter Org-Admin)
//   DELETE /api/organisationen/{orgId}/mitglieder/{benutzerId}                           -> 204 | 403 | 404 | 409 (letzter Org-Admin)
//          (entfernt auch alle Team-Rollen der Person in dieser Organisation)
//   POST   /api/organisationen/{orgId}/mitglieder/{benutzerId}/passwort-zuruecksetzen   -> siehe AuthDtos.cs
//
// Einladungen
//   GET    /api/organisationen/{orgId}/einladungen                                       -> 200 List<EinladungDto> (nur Org-Admin, sonst 403)
//   POST   /api/organisationen/{orgId}/einladungen   EinladungAnlegenAnfrage
//                                                                     -> 201 EinladungDto | 400 (E-Mail ungültig, Team fremd,
//                                                                        Team ohne Rolle oder umgekehrt) | 403
//   DELETE /api/organisationen/{orgId}/einladungen/{id}                                  -> 204 | 403 | 404 (widerrufen)
//
// Der Einladungslink ist ein relativer Pfad /einladung/{token} (es gibt noch keinen E-Mail-Dienst).
// Einladungen laufen nach 14 Tagen ab und sind nur einmal verwendbar.

/// <param name="IchBinOrgAdmin">true, wenn der eingeloggte Benutzer Org-Admin dieser Organisation ist.</param>
public record OrganisationDto(Guid Id, string Name, bool IchBinOrgAdmin);

/// <param name="Farbe">Hex-Farbe "#RRGGBB" oder null.</param>
public record TeamDto(Guid Id, string Name, string? Farbe);

/// <param name="Name">Pflicht, nicht leer.</param>
/// <param name="Farbe">Optional, Format "#RRGGBB".</param>
public record TeamSpeichernAnfrage(string Name, string? Farbe);

/// <param name="Aktiv">Rolle gilt heute (Von &lt;= heute und Bis leer oder &gt;= heute).</param>
public record TeamMitgliedDto(
    Guid Id,
    Guid TeamId,
    Guid BenutzerId,
    string Benutzername,
    TeamRolle Rolle,
    DateOnly Von,
    DateOnly? Bis,
    bool Aktiv);

/// <param name="BenutzerId">Muss Mitglied der Organisation sein.</param>
/// <param name="Bis">Optional, letzter Tag der Rolle (inklusive).</param>
public record TeamMitgliedAnlegenAnfrage(Guid BenutzerId, TeamRolle Rolle, DateOnly Von, DateOnly? Bis);

public record TeamMitgliedAendernAnfrage(TeamRolle Rolle, DateOnly Von, DateOnly? Bis);

/// <summary>Team-Rolle eines Mitglieds (für die Mitgliederliste).</summary>
public record MitgliedTeamRolleDto(
    Guid TeamMitgliedId,
    Guid TeamId,
    string TeamName,
    TeamRolle Rolle,
    DateOnly Von,
    DateOnly? Bis,
    bool Aktiv);

/// <param name="Email">Nur für Org-Admins und für das eigene Konto sichtbar, sonst null.</param>
public record MitgliedDto(
    Guid BenutzerId,
    string Benutzername,
    string? Email,
    bool IstOrgAdmin,
    IReadOnlyList<MitgliedTeamRolleDto> TeamRollen);

public record OrgAdminSetzenAnfrage(bool IstOrgAdmin);

public enum EinladungStatus
{
    Offen = 0,
    Angenommen = 1,
    Abgelaufen = 2
}

/// <param name="Link">Relativer Pfad /einladung/{token}, nur bei Status Offen, sonst null.</param>
public record EinladungDto(
    Guid Id,
    string Email,
    bool IstOrgAdmin,
    Guid? TeamId,
    string? TeamName,
    TeamRolle? Rolle,
    DateTime Ablauf,
    DateTime? AngenommenAm,
    EinladungStatus Status,
    string? Link);

/// <param name="TeamId">Optional. Wenn gesetzt, muss auch Rolle gesetzt sein (und umgekehrt).</param>
public record EinladungAnlegenAnfrage(string Email, bool IstOrgAdmin, Guid? TeamId, TeamRolle? Rolle);
