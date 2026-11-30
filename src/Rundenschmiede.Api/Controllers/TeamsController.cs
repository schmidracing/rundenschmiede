using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Teams und Team-Mitglieder (Rollen mit Von/Bis). Vertrag: Shared/Dtos/OrganisationDtos.cs.</summary>
[Route("api/organisationen/{orgId:guid}/teams")]
public partial class TeamsController(AppDbContext db, Berechtigungen rechte) : OrgControllerBasis(rechte)
{
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexFarbe();

    // ------------------------------------------------------------ Teams

    [HttpGet]
    public async Task<ActionResult<List<TeamDto>>> Liste(Guid orgId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        return await db.Teams.Where(t => t.OrganisationId == orgId).OrderBy(t => t.Name)
            .Select(t => new TeamDto(t.Id, t.Name, t.Farbe)).ToListAsync();
    }

    [HttpGet("{teamId:guid}")]
    public async Task<ActionResult<TeamDto>> Lesen(Guid orgId, Guid teamId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var t = await TeamAsync(orgId, teamId);
        return t is null ? NichtGefunden("Team nicht gefunden.") : new TeamDto(t.Id, t.Name, t.Farbe);
    }

    [HttpPost]
    public async Task<ActionResult<TeamDto>> Anlegen(Guid orgId, TeamSpeichernAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        if (Pruefe(anfrage) is { } ungueltig) return ungueltig;

        var t = new Team { OrganisationId = orgId, Name = anfrage.Name.Trim(), Farbe = Farbe(anfrage.Farbe) };
        db.Teams.Add(t);
        await db.SaveChangesAsync();
        return Created($"/api/organisationen/{orgId}/teams/{t.Id}", new TeamDto(t.Id, t.Name, t.Farbe));
    }

    [HttpPut("{teamId:guid}")]
    public async Task<ActionResult<TeamDto>> Aendern(Guid orgId, Guid teamId, TeamSpeichernAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        var t = await TeamAsync(orgId, teamId);
        if (t is null) return NichtGefunden("Team nicht gefunden.");
        if (Pruefe(anfrage) is { } ungueltig) return ungueltig;

        t.Name = anfrage.Name.Trim();
        t.Farbe = Farbe(anfrage.Farbe);
        await db.SaveChangesAsync();
        return new TeamDto(t.Id, t.Name, t.Farbe);
    }

    /// <summary>Löscht das Team samt Rollen. Nicht möglich, solange es Veranstaltungen hat (409).</summary>
    [HttpDelete("{teamId:guid}")]
    public async Task<IActionResult> Loeschen(Guid orgId, Guid teamId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        var t = await TeamAsync(orgId, teamId);
        if (t is null) return NichtGefunden("Team nicht gefunden.");
        if (await db.Veranstaltungen.AnyAsync(v => v.TeamId == teamId))
            return Konflikt("Das Team hat noch Veranstaltungen und kann nicht gelöscht werden.");

        db.TeamMitglieder.RemoveRange(await db.TeamMitglieder.Where(m => m.TeamId == teamId).ToListAsync());
        db.Teams.Remove(t);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ------------------------------------------------------------ Team-Mitglieder

    [HttpGet("{teamId:guid}/mitglieder")]
    public async Task<ActionResult<List<TeamMitgliedDto>>> Mitglieder(Guid orgId, Guid teamId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        if (await TeamAsync(orgId, teamId) is null) return NichtGefunden("Team nicht gefunden.");

        var heute = Rechte.Heute;
        var liste = await db.TeamMitglieder.Where(m => m.TeamId == teamId)
            .Select(m => new { m.Id, m.BenutzerId, m.Benutzer!.UserName, m.Rolle, m.Von, m.Bis })
            .ToListAsync();
        return liste
            .OrderBy(m => m.Rolle).ThenBy(m => m.UserName, StringComparer.CurrentCultureIgnoreCase).ThenBy(m => m.Von)
            .Select(m => new TeamMitgliedDto(m.Id, teamId, m.BenutzerId, m.UserName ?? "", m.Rolle, m.Von, m.Bis, Aktiv(m.Von, m.Bis, heute)))
            .ToList();
    }

    [HttpPost("{teamId:guid}/mitglieder")]
    public async Task<ActionResult<TeamMitgliedDto>> MitgliedHinzufuegen(Guid orgId, Guid teamId, TeamMitgliedAnlegenAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        if (await TeamAsync(orgId, teamId) is null) return NichtGefunden("Team nicht gefunden.");
        if (PruefeRolle(anfrage.Rolle, anfrage.Von, anfrage.Bis) is { } ungueltig) return ungueltig;
        if (!await db.OrgMitgliedschaften.AnyAsync(m => m.OrganisationId == orgId && m.BenutzerId == anfrage.BenutzerId))
            return Ungueltig("Die Person ist kein Mitglied der Organisation. Lade sie zuerst ein.");

        var m = new TeamMitglied
        {
            TeamId = teamId, BenutzerId = anfrage.BenutzerId, Rolle = anfrage.Rolle, Von = anfrage.Von, Bis = anfrage.Bis,
        };
        db.TeamMitglieder.Add(m);
        await db.SaveChangesAsync();
        return Created($"/api/organisationen/{orgId}/teams/{teamId}/mitglieder/{m.Id}", await DtoAsync(m));
    }

    [HttpPut("{teamId:guid}/mitglieder/{id:guid}")]
    public async Task<ActionResult<TeamMitgliedDto>> MitgliedAendern(Guid orgId, Guid teamId, Guid id, TeamMitgliedAendernAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        var m = await TeamMitgliedAsync(orgId, teamId, id);
        if (m is null) return NichtGefunden("Team-Mitglied nicht gefunden.");
        if (PruefeRolle(anfrage.Rolle, anfrage.Von, anfrage.Bis) is { } ungueltig) return ungueltig;

        m.Rolle = anfrage.Rolle;
        m.Von = anfrage.Von;
        m.Bis = anfrage.Bis;
        await db.SaveChangesAsync();
        return await DtoAsync(m);
    }

    [HttpDelete("{teamId:guid}/mitglieder/{id:guid}")]
    public async Task<IActionResult> MitgliedEntfernen(Guid orgId, Guid teamId, Guid id)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        var m = await TeamMitgliedAsync(orgId, teamId, id);
        if (m is null) return NichtGefunden("Team-Mitglied nicht gefunden.");
        db.TeamMitglieder.Remove(m);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ------------------------------------------------------------ Hilfen

    private Task<Team?> TeamAsync(Guid orgId, Guid teamId) =>
        db.Teams.FirstOrDefaultAsync(t => t.Id == teamId && t.OrganisationId == orgId);

    private async Task<TeamMitglied?> TeamMitgliedAsync(Guid orgId, Guid teamId, Guid id) =>
        await TeamAsync(orgId, teamId) is null ? null
            : await db.TeamMitglieder.FirstOrDefaultAsync(m => m.Id == id && m.TeamId == teamId);

    private async Task<TeamMitgliedDto> DtoAsync(TeamMitglied m)
    {
        var name = await db.Users.Where(u => u.Id == m.BenutzerId).Select(u => u.UserName).FirstOrDefaultAsync();
        return new TeamMitgliedDto(m.Id, m.TeamId, m.BenutzerId, name ?? "", m.Rolle, m.Von, m.Bis, Aktiv(m.Von, m.Bis, Rechte.Heute));
    }

    private static bool Aktiv(DateOnly von, DateOnly? bis, DateOnly heute) => von <= heute && (bis == null || bis >= heute);

    private static string? Farbe(string? farbe) => string.IsNullOrWhiteSpace(farbe) ? null : farbe.Trim().ToUpperInvariant();

    private ActionResult? Pruefe(TeamSpeichernAnfrage anfrage)
    {
        if (string.IsNullOrWhiteSpace(anfrage.Name)) return Ungueltig("Bitte einen Teamnamen angeben.");
        if (anfrage.Name.Trim().Length > 100) return Ungueltig("Der Teamname darf höchstens 100 Zeichen lang sein.");
        if (!string.IsNullOrWhiteSpace(anfrage.Farbe) && !HexFarbe().IsMatch(anfrage.Farbe.Trim()))
            return Ungueltig("Die Farbe muss im Format #RRGGBB angegeben werden, z. B. #E53935.");
        return null;
    }

    private ActionResult? PruefeRolle(TeamRolle rolle, DateOnly von, DateOnly? bis)
    {
        if (!Enum.IsDefined(rolle)) return Ungueltig("Unbekannte Rolle.");
        if (von == default) return Ungueltig("Bitte ein Von-Datum angeben.");
        if (bis is { } b && b < von) return Ungueltig("Das Bis-Datum darf nicht vor dem Von-Datum liegen.");
        return null;
    }
}
