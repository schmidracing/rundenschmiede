using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;

namespace Rundenschmiede.Api.Auth;

/// <summary>
/// Rechte für Stammdaten (Fahrzeuge, Strecken, Setup-Felder, Setup-Vorlagen). Teil des zentralen
/// Berechtigungsdienstes <see cref="Berechtigungen"/>; gleiche Konvention: kein Mitglied = 404, kein Recht = 403.
/// </summary>
public partial class Berechtigungen
{
    private readonly Dictionary<(Guid Org, TeamRolle Rolle), bool> _rolleInOrg = new();

    // ---------------------------------------------------------------- Rollen in der Organisation

    /// <summary>
    /// true, wenn der Benutzer heute in irgendeinem (nicht gelöschten) Team der (nicht gesperrten) Organisation
    /// die Rolle hat (Von &lt;= heute &lt;= Bis, Bis leer = offen).
    /// </summary>
    public async Task<bool> HatAktiveRolleInOrgAsync(Guid organisationId, TeamRolle rolle)
    {
        if (BenutzerId is not { } ich) return false;
        if (_rolleInOrg.TryGetValue((organisationId, rolle), out var gemerkt)) return gemerkt;

        var ergebnis = false;
        if (await IstMitgliedAsync(organisationId))
        {
            var heute = Heute;
            ergebnis = await _db.TeamMitglieder.AnyAsync(tm => tm.BenutzerId == ich && tm.Rolle == rolle
                && tm.Von <= heute && (tm.Bis == null || tm.Bis >= heute)
                && _db.Teams.Any(t => t.Id == tm.TeamId && t.OrganisationId == organisationId));
        }
        _rolleInOrg[(organisationId, rolle)] = ergebnis;
        return ergebnis;
    }

    /// <summary>true, wenn der Benutzer heute in irgendeinem Team der Organisation aktiver Teamleiter ist.</summary>
    public Task<bool> IstAktiverTeamleiterInOrgAsync(Guid organisationId) =>
        HatAktiveRolleInOrgAsync(organisationId, TeamRolle.Teamleiter);

    /// <summary>true, wenn der Benutzer heute in irgendeinem Team der Organisation aktiver Mechaniker ist.</summary>
    public Task<bool> IstAktiverMechanikerInOrgAsync(Guid organisationId) =>
        HatAktiveRolleInOrgAsync(organisationId, TeamRolle.Mechaniker);

    // ---------------------------------------------------------------- Fahrzeuge

    /// <summary>
    /// Fahrzeug dieses Typs in der Organisation anlegen: Org-Admin. Leihkarts zusätzlich ein heute aktiver
    /// Teamleiter (Leihkarts kommen an der Strecke spontan dazu).
    /// </summary>
    public async Task<bool> DarfFahrzeugAnlegenAsync(Guid organisationId, FahrzeugTyp typ)
    {
        if (await IstOrgAdminAsync(organisationId)) return true;
        return typ == FahrzeugTyp.Leihkart && await IstAktiverTeamleiterInOrgAsync(organisationId);
    }

    /// <summary>Fahrzeuge der Organisation ändern und löschen: nur Org-Admin.</summary>
    public Task<bool> DarfFahrzeugeBearbeitenAsync(Guid organisationId) => IstOrgAdminAsync(organisationId);

    // ---------------------------------------------------------------- Setup-Felder und Vorlagen

    /// <summary>Setup-Felder (Vorlage pro Fahrzeugtyp) der Organisation bearbeiten: nur Org-Admin.</summary>
    public Task<bool> DarfSetupFelderBearbeitenAsync(Guid organisationId) => IstOrgAdminAsync(organisationId);

    /// <summary>
    /// Setup-Vorlagen (z. B. „Standard Regen“) der Fahrzeuge der Organisation bearbeiten:
    /// Org-Admin oder heute aktiver Teamleiter/Mechaniker in irgendeinem Team der Organisation.
    /// </summary>
    public async Task<bool> DarfSetupVorlagenBearbeitenAsync(Guid organisationId) =>
        await IstOrgAdminAsync(organisationId)
        || await IstAktiverTeamleiterInOrgAsync(organisationId)
        || await IstAktiverMechanikerInOrgAsync(organisationId);

    // ---------------------------------------------------------------- Strecken

    /// <summary>
    /// Alle Strecken, die der Benutzer sehen und auswählen darf: offizielle Strecken und eigene private Strecken
    /// (<see cref="Strecke.ErstelltVonId"/> = Benutzer). Anonym: leer. Weiter filterbar.
    /// </summary>
    public IQueryable<Strecke> SichtbareStrecken()
    {
        if (BenutzerId is not { } ich) return _db.Strecken.Where(s => false);
        return _db.Strecken.Where(s => s.Offiziell || s.ErstelltVonId == ich);
    }

    /// <summary>true, wenn die Strecke existiert und für den Benutzer sichtbar ist (sonst 404).</summary>
    public Task<bool> DarfStreckeSehenAsync(Guid streckeId) => SichtbareStrecken().AnyAsync(s => s.Id == streckeId);

    /// <summary>Offizielle Strecken anlegen, ändern, löschen: nur Plattform-Admin.</summary>
    public Task<bool> DarfOffizielleStreckenVerwaltenAsync() => IstPlattformAdminAsync();
}
