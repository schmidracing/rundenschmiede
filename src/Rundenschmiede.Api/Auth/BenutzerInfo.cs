using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Auth;

/// <summary>Baut das <see cref="AktuellerBenutzerDto"/> (Antwort von Login, Ich und Einladung annehmen).</summary>
public static class BenutzerInfo
{
    /// <summary>
    /// Konto mit Organisationen (nur nicht gesperrte) und heute gültigen Team-Rollen.
    /// null, wenn es das Konto nicht gibt.
    /// </summary>
    public static async Task<AktuellerBenutzerDto?> LadenAsync(AppDbContext db, Guid benutzerId, DateOnly heute)
    {
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == benutzerId);
        if (u is null) return null;

        var orgs = await db.OrgMitgliedschaften
            .Where(m => m.BenutzerId == benutzerId && !m.Organisation!.Gesperrt && !m.Organisation.Geloescht)
            .Select(m => new { m.OrganisationId, m.Organisation!.Name, m.IstOrgAdmin })
            .ToListAsync();
        var orgDtos = orgs
            .GroupBy(o => o.OrganisationId)
            .Select(g => new OrgKurzDto(g.Key, g.First().Name, g.Any(x => x.IstOrgAdmin)))
            .OrderBy(o => o.Name)
            .ToList();
        var orgIds = orgDtos.Select(o => o.Id).ToList();

        var rollen = await db.TeamMitglieder
            .Where(t => t.BenutzerId == benutzerId && orgIds.Contains(t.Team!.OrganisationId) && !t.Team.Geloescht
                        && t.Von <= heute && (t.Bis == null || t.Bis >= heute))
            .Select(t => new { t.TeamId, t.Team!.Name, t.Team.OrganisationId, t.Rolle })
            .ToListAsync();
        var rollenDtos = rollen
            .Distinct()
            .OrderBy(r => r.Name).ThenBy(r => r.Rolle)
            .Select(r => new TeamRolleDto(r.TeamId, r.Name, r.OrganisationId, r.Rolle))
            .ToList();

        return new AktuellerBenutzerDto(u.Id, u.UserName ?? "", u.Email ?? "", u.IstPlattformAdmin,
            u.ProfilOeffentlich, orgDtos, rollenDtos);
    }
}
