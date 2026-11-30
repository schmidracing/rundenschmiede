namespace Rundenschmiede.Shared.Dtos;

// Vertrag zwischen Client und API für den Plattform-Admin.
// Alle Endpunkte: 401 ohne Login, 403 wenn man kein Plattform-Admin ist.
// Der Plattform-Admin sieht keine Inhalte der Organisationen (keine Teams, Mitglieder, Renndaten),
// nur Name, Sperre und Anzahl Mitglieder. Ist er selbst Mitglied einer Organisation, sieht er sie
// über /api/organisationen/{orgId}/* wie jedes andere Mitglied.
//
// Endpunkte:
//   GET  /api/admin/organisationen                                  -> 200 List<AdminOrganisationDto>
//   POST /api/admin/organisationen        OrganisationAnlegenAnfrage
//                                                                   -> 201 OrganisationAngelegtDto
//                                                                      | 400 ProblemDetails (Name oder E-Mail fehlt/ungültig)
//                                                                      | 409 ProblemDetails (Name schon vergeben)
//   POST /api/admin/organisationen/{id}/sperren                     -> 200 AdminOrganisationDto | 404
//   POST /api/admin/organisationen/{id}/entsperren                  -> 200 AdminOrganisationDto | 404
//   POST /api/admin/organisationen/{id}/admin-einladung  AdminEinladungAnfrage
//                                                                   -> 201 AdminEinladungDto | 400 | 404
//        (neue Einladung als Org-Admin, z. B. wenn der erste Link verloren ging)
//
// Der Einladungslink ist ein relativer Pfad /einladung/{token} (es gibt noch keinen E-Mail-Dienst).
// Fehler kommen als ProblemDetails, die deutsche Meldung steht in Title und Detail.

/// <summary>Organisation aus Sicht des Plattform-Admins (ohne Inhalte).</summary>
public record AdminOrganisationDto(Guid Id, string Name, bool Gesperrt, int AnzahlMitglieder);

/// <param name="Name">Name der Organisation, eindeutig (ohne Groß-/Kleinschreibung).</param>
/// <param name="AdminEmail">E-Mail des ersten Org-Admins. Er bekommt eine Einladung als Org-Admin.</param>
public record OrganisationAnlegenAnfrage(string Name, string AdminEmail);

/// <param name="Link">Relativer Pfad /einladung/{token}.</param>
/// <param name="Ablauf">Ablauf der Einladung (UTC).</param>
public record AdminEinladungDto(string Email, string Link, DateTime Ablauf);

public record OrganisationAngelegtDto(AdminOrganisationDto Organisation, AdminEinladungDto Einladung);

public record AdminEinladungAnfrage(string Email);
