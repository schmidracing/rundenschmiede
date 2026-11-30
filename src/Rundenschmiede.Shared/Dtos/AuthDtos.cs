namespace Rundenschmiede.Shared.Dtos;

// Vertrag zwischen Client und API für Login und Einladungen.
// Endpunkte:
//   POST /api/auth/login                 LoginAnfrage        -> 200 AktuellerBenutzerDto | 401
//   POST /api/auth/logout                                    -> 204
//   GET  /api/auth/ich                                       -> 200 AktuellerBenutzerDto | 401
//   GET  /api/einladungen/{token}                            -> 200 EinladungInfoDto | 404 (unbekannt/abgelaufen/angenommen)
//   POST /api/einladungen/annehmen       EinladungAnnehmenAnfrage -> 200 AktuellerBenutzerDto (eingeloggt) | 400 ProblemDetails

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
