using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;

namespace Rundenschmiede.Api.Auth;

/// <summary>
/// Zentraler Berechtigungsdienst (scoped, ein Objekt pro Anfrage) für den eingeloggten Benutzer.
/// Alle Rechte-Prüfungen der Controller laufen hierüber, nie verstreut im Controller.
/// </summary>
/// <remarks>
/// Regeln (Konzept Kap. 3):
/// <list type="bullet">
/// <item>Organisationen sehen sich gegenseitig nicht. Zugriff auf eine Organisation hat nur, wer Mitglied ist.
///       Ist die Organisation gesperrt, hat niemand mehr Zugriff (auch Org-Admins nicht).</item>
/// <item>Der Plattform-Admin hat dadurch <b>keine</b> Sonderrechte auf Organisationsdaten. Ist er selbst Mitglied,
///       gelten für ihn die normalen Regeln als Mitglied.</item>
/// <item>Org-Admin: alles in der Organisation lesen und bearbeiten.</item>
/// <item>Teamleiter: Renndaten und Setups seines Teams bearbeiten.</item>
/// <item>Mechaniker: sieht alles in seinem Team, bearbeitet nur Setups.</item>
/// <item>Fahrer: sieht Veranstaltungen, in denen er einen Stint gefahren ist (<see cref="Stint.FahrerBenutzerId"/>).</item>
/// <item>Team-Rollen gelten von <see cref="TeamMitglied.Von"/> bis einschließlich <see cref="TeamMitglied.Bis"/> (leer = offen).</item>
/// </list>
/// Rückgabe-Konvention für Controller: Liefert <see cref="IstMitgliedAsync"/> false, antwortet der Controller mit 404
/// (Objekt ist fremd). Ist man Mitglied, darf aber nicht bearbeiten, antwortet er mit 403.
/// Alle Ergebnisse werden pro Anfrage zwischengespeichert, mehrfaches Fragen ist billig.
/// </remarks>
public partial class Berechtigungen
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _zeit;

    private bool? _istPlattformAdmin;
    private readonly Dictionary<Guid, OrgMitgliedschaft?> _mitgliedschaften = new();
    private readonly Dictionary<Guid, Guid?> _orgVonTeam = new();
    private readonly Dictionary<Guid, List<TeamMitglied>> _rollenInTeam = new();

    /// <param name="db">Datenbank der aktuellen Anfrage.</param>
    /// <param name="benutzerId">Eingeloggter Benutzer oder null (anonym, dann sind alle Prüfungen false).</param>
    /// <param name="zeit">Für "heute" (lokales Datum). Standard: Systemzeit. In Tests austauschbar.</param>
    public Berechtigungen(AppDbContext db, Guid? benutzerId, TimeProvider? zeit = null)
    {
        _db = db;
        BenutzerId = benutzerId;
        _zeit = zeit ?? TimeProvider.System;
    }

    /// <summary>Erzeugt den Dienst für den Benutzer der aktuellen HTTP-Anfrage (für die DI-Registrierung).</summary>
    public static Berechtigungen AusAnfrage(IServiceProvider sp)
    {
        var user = sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.User;
        return new Berechtigungen(
            sp.GetRequiredService<AppDbContext>(),
            BenutzerIdAus(user),
            sp.GetService<TimeProvider>());
    }

    /// <summary>Liest die Benutzer-Id aus dem Login-Cookie (Claim NameIdentifier), null wenn nicht eingeloggt.</summary>
    public static Guid? BenutzerIdAus(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true) return null;
        return Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    }

    /// <summary>Id des eingeloggten Benutzers, null wenn anonym.</summary>
    public Guid? BenutzerId { get; }

    /// <summary>true, wenn ein Benutzer eingeloggt ist.</summary>
    public bool IstAngemeldet => BenutzerId is not null;

    /// <summary>Heutiges Datum (lokale Zeit des Servers). Standard-Stichtag für Rollenprüfungen.</summary>
    public DateOnly Heute => DateOnly.FromDateTime(_zeit.GetLocalNow().DateTime);

    // ---------------------------------------------------------------- Plattform

    /// <summary>
    /// true, wenn der Benutzer Plattform-Admin ist. Gibt nur Zugriff auf die Verwaltungsfunktionen unter
    /// /api/admin (Organisationen anlegen/sperren usw.), <b>nicht</b> auf Daten von Organisationen.
    /// </summary>
    public async Task<bool> IstPlattformAdminAsync()
    {
        if (BenutzerId is not { } id) return false;
        _istPlattformAdmin ??= await _db.Users.AnyAsync(u => u.Id == id && u.IstPlattformAdmin);
        return _istPlattformAdmin.Value;
    }

    // ---------------------------------------------------------------- Organisation

    /// <summary>
    /// true, wenn der Benutzer Mitglied der Organisation ist und die Organisation nicht gesperrt ist.
    /// false bei fremder, unbekannter, gelöschter oder gesperrter Organisation (Controller: 404).
    /// Plattform-Admin zählt nicht als Mitglied.
    /// </summary>
    public async Task<bool> IstMitgliedAsync(Guid organisationId) =>
        await MitgliedschaftAsync(organisationId) is not null;

    /// <summary>true, wenn der Benutzer Org-Admin der (nicht gesperrten) Organisation ist.</summary>
    public async Task<bool> IstOrgAdminAsync(Guid organisationId) =>
        await MitgliedschaftAsync(organisationId) is { IstOrgAdmin: true };

    /// <summary>Ids aller nicht gesperrten Organisationen, in denen der Benutzer Mitglied ist.</summary>
    public async Task<IReadOnlyList<Guid>> MeineOrganisationIdsAsync()
    {
        if (BenutzerId is not { } id) return [];
        return await _db.OrgMitgliedschaften
            .Where(m => m.BenutzerId == id && !m.Organisation!.Gesperrt && !m.Organisation.Geloescht)
            .Select(m => m.OrganisationId)
            .Distinct()
            .ToListAsync();
    }

    private async Task<OrgMitgliedschaft?> MitgliedschaftAsync(Guid organisationId)
    {
        if (BenutzerId is not { } id) return null;
        if (_mitgliedschaften.TryGetValue(organisationId, out var gemerkt)) return gemerkt;

        var m = await _db.OrgMitgliedschaften
            .Where(m => m.BenutzerId == id && m.OrganisationId == organisationId
                        && !m.Organisation!.Gesperrt && !m.Organisation.Geloescht)
            .OrderByDescending(m => m.IstOrgAdmin)
            .FirstOrDefaultAsync();
        _mitgliedschaften[organisationId] = m;
        return m;
    }

    // ---------------------------------------------------------------- Team

    /// <summary>Organisation, zu der das Team gehört. null, wenn das Team nicht existiert oder gelöscht ist.</summary>
    public async Task<Guid?> OrganisationVonTeamAsync(Guid teamId)
    {
        if (_orgVonTeam.TryGetValue(teamId, out var gemerkt)) return gemerkt;
        var org = await _db.Teams.Where(t => t.Id == teamId).Select(t => (Guid?)t.OrganisationId).FirstOrDefaultAsync();
        _orgVonTeam[teamId] = org;
        return org;
    }

    /// <summary>
    /// Rollen des Benutzers im Team, die am Datum gelten (Von &lt;= datum &lt;= Bis, Bis leer = offen).
    /// Leer, wenn der Benutzer kein Mitglied der (nicht gesperrten) Organisation des Teams ist.
    /// </summary>
    /// <param name="datum">Stichtag, Standard: heute.</param>
    public async Task<IReadOnlyList<TeamRolle>> AktiveRollenAsync(Guid teamId, DateOnly? datum = null)
    {
        var tag = datum ?? Heute;
        return (await RollenEintraegeAsync(teamId))
            .Where(r => r.Von <= tag && (r.Bis == null || r.Bis >= tag))
            .Select(r => r.Rolle)
            .Distinct()
            .ToList();
    }

    /// <summary>true, wenn der Benutzer am Datum (Standard: heute) die Rolle im Team hat.</summary>
    public async Task<bool> HatRolleAsync(Guid teamId, TeamRolle rolle, DateOnly? datum = null) =>
        (await AktiveRollenAsync(teamId, datum)).Contains(rolle);

    /// <summary>
    /// Team in Listen sehen (Name, Farbe, Mitglieder): jedes Mitglied der Organisation.
    /// Sagt nichts über Renndaten, dafür <see cref="DarfTeamRenndatenSehenAsync"/> bzw.
    /// <see cref="SichtbareVeranstaltungenAsync"/> verwenden.
    /// </summary>
    public async Task<bool> DarfTeamSehenAsync(Guid teamId) =>
        await OrganisationVonTeamAsync(teamId) is { } org && await IstMitgliedAsync(org);

    /// <summary>
    /// Alle Renndaten des Teams sehen (alle Veranstaltungen): Org-Admin, oder Teamleiter/Mechaniker am Datum
    /// (Standard: heute). Fahrer sehen nur einzelne Veranstaltungen, siehe <see cref="DarfVeranstaltungSehenAsync"/>.
    /// </summary>
    public async Task<bool> DarfTeamRenndatenSehenAsync(Guid teamId, DateOnly? datum = null)
    {
        if (await OrganisationVonTeamAsync(teamId) is not { } org) return false;
        if (await IstOrgAdminAsync(org)) return true;
        var rollen = await AktiveRollenAsync(teamId, datum);
        return rollen.Contains(TeamRolle.Teamleiter) || rollen.Contains(TeamRolle.Mechaniker);
    }

    /// <summary>
    /// Renndaten des Teams anlegen und bearbeiten (Veranstaltungen, Sessions, Runden, Stints, Setups):
    /// Org-Admin oder Teamleiter am Datum (Standard: heute).
    /// </summary>
    public async Task<bool> DarfTeamRenndatenBearbeitenAsync(Guid teamId, DateOnly? datum = null)
    {
        if (await OrganisationVonTeamAsync(teamId) is not { } org) return false;
        if (await IstOrgAdminAsync(org)) return true;
        return await HatRolleAsync(teamId, TeamRolle.Teamleiter, datum);
    }

    /// <summary>
    /// Setup-Werte bei Stints des Teams bearbeiten: Org-Admin, Teamleiter oder Mechaniker am Datum (Standard: heute).
    /// </summary>
    public async Task<bool> DarfSetupsBearbeitenAsync(Guid teamId, DateOnly? datum = null)
    {
        if (await OrganisationVonTeamAsync(teamId) is not { } org) return false;
        if (await IstOrgAdminAsync(org)) return true;
        var rollen = await AktiveRollenAsync(teamId, datum);
        return rollen.Contains(TeamRolle.Teamleiter) || rollen.Contains(TeamRolle.Mechaniker);
    }

    private async Task<List<TeamMitglied>> RollenEintraegeAsync(Guid teamId)
    {
        if (BenutzerId is not { } id) return [];
        if (_rollenInTeam.TryGetValue(teamId, out var gemerkt)) return gemerkt;

        List<TeamMitglied> rollen = [];
        if (await OrganisationVonTeamAsync(teamId) is { } org && await IstMitgliedAsync(org))
            rollen = await _db.TeamMitglieder.Where(t => t.TeamId == teamId && t.BenutzerId == id).ToListAsync();
        _rollenInTeam[teamId] = rollen;
        return rollen;
    }

    // ---------------------------------------------------------------- Veranstaltungen

    /// <summary>
    /// Abfrage aller Team-Veranstaltungen der Organisation, die der Benutzer sehen darf. Für Listen in Controllern,
    /// weiter filterbar (z. B. <c>.Where(v =&gt; v.TeamId == teamId)</c>). Sichtbar ist eine Veranstaltung für:
    /// <list type="bullet">
    /// <item>Org-Admins: alle Veranstaltungen der Organisation</item>
    /// <item>Teamleiter/Mechaniker, deren Rolle im Team heute gilt: alle Veranstaltungen des Teams</item>
    /// <item>Teamleiter/Mechaniker, deren Rolle sich mit dem Zeitraum der Veranstaltung (Von..Bis) überschneidet
    ///       (frühere Mitglieder sehen die Veranstaltungen aus ihrer Zeit)</item>
    /// <item>Fahrer: Veranstaltungen, in denen sie einen Stint gefahren sind (<see cref="Stint.FahrerBenutzerId"/>)</item>
    /// </list>
    /// Kein Mitglied bzw. Organisation gesperrt: leere Abfrage. Private Logbuch-Veranstaltungen sind nie enthalten.
    /// </summary>
    public async Task<IQueryable<Veranstaltung>> SichtbareVeranstaltungenAsync(Guid organisationId)
    {
        var basis = _db.Veranstaltungen.Where(v => v.TeamId != null && v.Team!.OrganisationId == organisationId);
        if (BenutzerId is not { } ich || !await IstMitgliedAsync(organisationId))
            return basis.Where(v => false);
        if (await IstOrgAdminAsync(organisationId))
            return basis;

        var heute = Heute;
        return basis.Where(v =>
            _db.TeamMitglieder.Any(tm => tm.TeamId == v.TeamId && tm.BenutzerId == ich && (tm.Rolle == TeamRolle.Teamleiter || tm.Rolle == TeamRolle.Mechaniker)
                                         && tm.Von <= heute && (tm.Bis == null || tm.Bis >= heute))
            || _db.TeamMitglieder.Any(tm => tm.TeamId == v.TeamId && tm.BenutzerId == ich && (tm.Rolle == TeamRolle.Teamleiter || tm.Rolle == TeamRolle.Mechaniker)
                                            && tm.Von <= v.Bis && (tm.Bis == null || tm.Bis >= v.Von))
            || v.Sessions.Any(s => s.Fahrzeuge.Any(f => f.Stints.Any(st => st.FahrerBenutzerId == ich))));
    }

    /// <summary>
    /// true, wenn der Benutzer in der Veranstaltung mindestens einen Stint gefahren ist
    /// (unabhängig von Rollen, aber nur als Mitglied der nicht gesperrten Organisation).
    /// </summary>
    public async Task<bool> IstFahrerInVeranstaltungAsync(Guid veranstaltungId)
    {
        if (BenutzerId is not { } ich) return false;
        var teamId = await _db.Veranstaltungen.Where(v => v.Id == veranstaltungId).Select(v => v.TeamId).FirstOrDefaultAsync();
        if (teamId is null || await OrganisationVonTeamAsync(teamId.Value) is not { } org || !await IstMitgliedAsync(org))
            return false;
        return await _db.Stints.AnyAsync(s => s.FahrerBenutzerId == ich
            && _db.SessionFahrzeuge.Any(sf => sf.Id == s.SessionFahrzeugId
                && _db.Sessions.Any(se => se.Id == sf.SessionId && se.VeranstaltungId == veranstaltungId)));
    }

    /// <summary>
    /// Einzelne Veranstaltung sehen. Team-Veranstaltung: Regeln wie <see cref="SichtbareVeranstaltungenAsync"/>.
    /// Private Logbuch-Veranstaltung: nur der Besitzer. false auch, wenn sie nicht existiert (Controller: 404).
    /// </summary>
    public async Task<bool> DarfVeranstaltungSehenAsync(Guid veranstaltungId)
    {
        if (BenutzerId is not { } ich) return false;
        var v = await _db.Veranstaltungen.Where(v => v.Id == veranstaltungId)
            .Select(v => new { v.TeamId, v.BenutzerId }).FirstOrDefaultAsync();
        if (v is null) return false;
        if (v.TeamId is null) return v.BenutzerId == ich;
        if (await OrganisationVonTeamAsync(v.TeamId.Value) is not { } org) return false;
        return await (await SichtbareVeranstaltungenAsync(org)).AnyAsync(x => x.Id == veranstaltungId);
    }

    /// <summary>
    /// Veranstaltung samt Sessions, Runden und Stints bearbeiten. Team: <see cref="DarfTeamRenndatenBearbeitenAsync"/>
    /// (Rolle heute). Privates Logbuch: nur der Besitzer.
    /// </summary>
    public async Task<bool> DarfVeranstaltungBearbeitenAsync(Guid veranstaltungId)
    {
        if (BenutzerId is not { } ich) return false;
        var v = await _db.Veranstaltungen.Where(v => v.Id == veranstaltungId)
            .Select(v => new { v.TeamId, v.BenutzerId }).FirstOrDefaultAsync();
        if (v is null) return false;
        return v.TeamId is null ? v.BenutzerId == ich : await DarfTeamRenndatenBearbeitenAsync(v.TeamId.Value);
    }

    /// <summary>
    /// Setups bei Stints der Veranstaltung bearbeiten. Team: <see cref="DarfSetupsBearbeitenAsync"/> (Rolle heute).
    /// Privates Logbuch: nur der Besitzer.
    /// </summary>
    public async Task<bool> DarfVeranstaltungSetupsBearbeitenAsync(Guid veranstaltungId)
    {
        if (BenutzerId is not { } ich) return false;
        var v = await _db.Veranstaltungen.Where(v => v.Id == veranstaltungId)
            .Select(v => new { v.TeamId, v.BenutzerId }).FirstOrDefaultAsync();
        if (v is null) return false;
        return v.TeamId is null ? v.BenutzerId == ich : await DarfSetupsBearbeitenAsync(v.TeamId.Value);
    }
}
