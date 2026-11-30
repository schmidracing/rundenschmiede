using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Organisation lesen und Mitglieder verwalten. Vertrag: Shared/Dtos/OrganisationDtos.cs.</summary>
[Route("api/organisationen/{orgId:guid}")]
public class OrganisationenController(
    AppDbContext db,
    Berechtigungen rechte,
    UserManager<Benutzer> users,
    IOptions<DataProtectionTokenProviderOptions> tokenOptionen,
    TimeProvider zeit) : OrgControllerBasis(rechte)
{
    [HttpGet]
    public async Task<ActionResult<OrganisationDto>> Lesen(Guid orgId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var org = await db.Organisationen.FirstAsync(o => o.Id == orgId);
        return new OrganisationDto(org.Id, org.Name, await Rechte.IstOrgAdminAsync(orgId));
    }

    // ------------------------------------------------------------ Mitglieder

    [HttpGet("mitglieder")]
    public async Task<ActionResult<List<MitgliedDto>>> Mitglieder(Guid orgId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var binAdmin = await Rechte.IstOrgAdminAsync(orgId);

        var mitglieder = await db.OrgMitgliedschaften
            .Where(m => m.OrganisationId == orgId)
            .Select(m => new { m.BenutzerId, m.Benutzer!.UserName, m.Benutzer.Email, m.IstOrgAdmin })
            .ToListAsync();
        var rollen = await TeamRollenAsync(orgId, null);

        return mitglieder
            .GroupBy(m => m.BenutzerId)
            .Select(g => new MitgliedDto(
                g.Key,
                g.First().UserName ?? "",
                binAdmin || g.Key == Ich ? g.First().Email : null,
                g.Any(x => x.IstOrgAdmin),
                rollen.Where(r => r.BenutzerId == g.Key).Select(r => r.Dto).ToList()))
            .OrderBy(m => m.Benutzername, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    [HttpPut("mitglieder/{benutzerId:guid}/orgadmin")]
    public async Task<ActionResult<MitgliedDto>> OrgAdminSetzen(Guid orgId, Guid benutzerId, OrgAdminSetzenAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        var eintraege = await db.OrgMitgliedschaften.Where(m => m.OrganisationId == orgId && m.BenutzerId == benutzerId).ToListAsync();
        if (eintraege.Count == 0) return NichtGefunden("Mitglied nicht gefunden.");

        if (!anfrage.IstOrgAdmin && eintraege.Any(e => e.IstOrgAdmin) && await AnzahlAdminsAsync(orgId) <= 1)
            return Konflikt("Der letzte Org-Admin kann nicht entfernt werden. Ernenne zuerst einen anderen Org-Admin.");

        foreach (var e in eintraege) e.IstOrgAdmin = anfrage.IstOrgAdmin;
        await db.SaveChangesAsync();

        var u = await db.Users.FirstAsync(x => x.Id == benutzerId);
        var rollen = await TeamRollenAsync(orgId, benutzerId);
        return new MitgliedDto(u.Id, u.UserName ?? "", u.Email, anfrage.IstOrgAdmin, rollen.Select(r => r.Dto).ToList());
    }

    /// <summary>Entfernt das Mitglied aus der Organisation samt allen Team-Rollen darin.</summary>
    [HttpDelete("mitglieder/{benutzerId:guid}")]
    public async Task<IActionResult> MitgliedEntfernen(Guid orgId, Guid benutzerId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        var eintraege = await db.OrgMitgliedschaften.Where(m => m.OrganisationId == orgId && m.BenutzerId == benutzerId).ToListAsync();
        if (eintraege.Count == 0) return NichtGefunden("Mitglied nicht gefunden.");

        if (eintraege.Any(e => e.IstOrgAdmin) && await AnzahlAdminsAsync(orgId) <= 1)
            return Konflikt("Der letzte Org-Admin kann nicht entfernt werden. Ernenne zuerst einen anderen Org-Admin.");

        db.OrgMitgliedschaften.RemoveRange(eintraege);
        db.TeamMitglieder.RemoveRange(await db.TeamMitglieder
            .Where(t => t.BenutzerId == benutzerId && t.Team!.OrganisationId == orgId).ToListAsync());
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>
    /// "Passwort vergessen" über den Org-Admin (Konzept Kap. 4): erzeugt einen Link zum Zurücksetzen.
    /// Zum Schutz vor Kontoübernahme nur, wenn das Konto kein Plattform-Admin ist und in keiner Organisation
    /// Mitglied ist, in der der Aufrufer nicht Org-Admin ist (eigenes Konto geht immer).
    /// </summary>
    [HttpPost("mitglieder/{benutzerId:guid}/passwort-zuruecksetzen")]
    public async Task<ActionResult<PasswortResetLinkDto>> PasswortResetLink(Guid orgId, Guid benutzerId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        if (!await db.OrgMitgliedschaften.AnyAsync(m => m.OrganisationId == orgId && m.BenutzerId == benutzerId))
            return NichtGefunden("Mitglied nicht gefunden.");
        var user = await users.FindByIdAsync(benutzerId.ToString());
        if (user is null) return NichtGefunden("Mitglied nicht gefunden.");

        if (benutzerId != Ich)
        {
            if (user.IstPlattformAdmin)
                return Verboten("Das Passwort eines Plattform-Admins kann so nicht zurückgesetzt werden.");
            var andereOrgs = await db.OrgMitgliedschaften
                .Where(m => m.BenutzerId == benutzerId && m.OrganisationId != orgId)
                .Select(m => m.OrganisationId).Distinct().ToListAsync();
            foreach (var andere in andereOrgs)
                if (!await Rechte.IstOrgAdminAsync(andere))
                    return Verboten("Das Konto gehört auch zu einer anderen Organisation. Dort muss ein Org-Admin das Passwort zurücksetzen.");
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var link = $"/passwort-zuruecksetzen?email={Uri.EscapeDataString(user.Email ?? "")}&token={Uri.EscapeDataString(token)}";
        return new PasswortResetLinkDto(link, zeit.GetUtcNow().UtcDateTime + tokenOptionen.Value.TokenLifespan);
    }

    private async Task<int> AnzahlAdminsAsync(Guid orgId) =>
        await db.OrgMitgliedschaften.Where(m => m.OrganisationId == orgId && m.IstOrgAdmin)
            .Select(m => m.BenutzerId).Distinct().CountAsync();

    private async Task<List<(Guid BenutzerId, MitgliedTeamRolleDto Dto)>> TeamRollenAsync(Guid orgId, Guid? benutzerId)
    {
        var heute = Rechte.Heute;
        var liste = await db.TeamMitglieder
            .Where(t => t.Team!.OrganisationId == orgId && (benutzerId == null || t.BenutzerId == benutzerId))
            .Select(t => new { t.Id, t.BenutzerId, t.TeamId, TeamName = t.Team!.Name, t.Rolle, t.Von, t.Bis })
            .ToListAsync();
        return liste
            .OrderBy(t => t.TeamName).ThenBy(t => t.Rolle).ThenBy(t => t.Von)
            .Select(t => (t.BenutzerId, new MitgliedTeamRolleDto(t.Id, t.TeamId, t.TeamName, t.Rolle, t.Von, t.Bis,
                t.Von <= heute && (t.Bis == null || t.Bis >= heute))))
            .ToList();
    }
}
