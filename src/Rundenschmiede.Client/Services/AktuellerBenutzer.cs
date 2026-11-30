using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Der angemeldete Benutzer mit Organisationen und Teamrollen.
/// Wird vom <see cref="AuthZustand"/> gesetzt. Seiten lesen hier Rollen und Organisationen.
/// </summary>
public sealed class AktuellerBenutzer
{
    public AktuellerBenutzerDto? Daten { get; private set; }

    public bool IstAngemeldet => Daten is not null;
    public bool IstPlattformAdmin => Daten?.IstPlattformAdmin ?? false;
    public IReadOnlyList<OrgKurzDto> Organisationen => Daten?.Organisationen ?? [];
    public IReadOnlyList<TeamRolleDto> TeamRollen => Daten?.TeamRollen ?? [];

    /// <summary>Wird ausgelöst, wenn sich der Benutzer ändert (Anmelden, Abmelden, neu geladen).</summary>
    public event Action? Geaendert;

    public bool IstOrgAdmin(Guid organisationId) =>
        Organisationen.Any(o => o.Id == organisationId && o.IstOrgAdmin);

    public IEnumerable<TeamRolleDto> RollenIn(Guid organisationId) =>
        TeamRollen.Where(r => r.OrganisationId == organisationId);

    public bool HatRolle(Guid teamId, TeamRolle rolle) =>
        TeamRollen.Any(r => r.TeamId == teamId && r.Rolle == rolle);

    internal void Setzen(AktuellerBenutzerDto? daten)
    {
        Daten = daten;
        Geaendert?.Invoke();
    }
}
