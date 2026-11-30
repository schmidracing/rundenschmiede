using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>
/// Plattform-Admin: Organisationen anlegen, sperren, entsperren. Zeigt keine Inhalte der Organisationen.
/// Vertrag: Shared/Dtos/AdminDtos.cs.
/// </summary>
[Route("api/admin/organisationen")]
[Authorize]
public class AdminOrganisationenController(AppDbContext db, Berechtigungen rechte, TimeProvider zeit)
    : ApiControllerBasis, IAsyncActionFilter
{
    /// <summary>Alle Aktionen: nur Plattform-Admin (sonst 403).</summary>
    [NonAction]
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!await rechte.IstPlattformAdminAsync())
        {
            context.Result = Verboten("Nur für Plattform-Admins.");
            return;
        }
        await next();
    }

    [HttpGet]
    public async Task<List<AdminOrganisationDto>> Liste() =>
        await db.Organisationen
            .OrderBy(o => o.Name)
            .Select(o => new AdminOrganisationDto(o.Id, o.Name, o.Gesperrt,
                db.OrgMitgliedschaften.Where(m => m.OrganisationId == o.Id).Select(m => m.BenutzerId).Distinct().Count()))
            .ToListAsync();

    [HttpPost]
    public async Task<ActionResult<OrganisationAngelegtDto>> Anlegen(OrganisationAnlegenAnfrage anfrage)
    {
        var name = anfrage.Name?.Trim();
        if (string.IsNullOrEmpty(name)) return Ungueltig("Bitte einen Namen angeben.");
        if (!EinladungsHelfer.IstGueltigeEmail(anfrage.AdminEmail)) return Ungueltig("Bitte eine gültige E-Mail-Adresse angeben.");
        var nameNorm = name.ToUpper();
        if (await db.Organisationen.AnyAsync(o => o.Name.ToUpper() == nameNorm))
            return Konflikt($"Eine Organisation „{name}“ gibt es bereits.");

        var org = new Organisation { Name = name };
        db.Organisationen.Add(org);
        var einladung = EinladungsHelfer.Erzeugen(org.Id, anfrage.AdminEmail, istOrgAdmin: true, null, null,
            rechte.BenutzerId!.Value, zeit.GetUtcNow().UtcDateTime);
        db.Einladungen.Add(einladung);
        await db.SaveChangesAsync();

        var dto = new OrganisationAngelegtDto(new AdminOrganisationDto(org.Id, org.Name, false, 0), EinladungDto(einladung));
        return Created($"/api/admin/organisationen/{org.Id}", dto);
    }

    [HttpPost("{id:guid}/sperren")]
    public Task<ActionResult<AdminOrganisationDto>> Sperren(Guid id) => SperreSetzen(id, true);

    [HttpPost("{id:guid}/entsperren")]
    public Task<ActionResult<AdminOrganisationDto>> Entsperren(Guid id) => SperreSetzen(id, false);

    /// <summary>Neue Org-Admin-Einladung, z. B. wenn der erste Link verloren ging.</summary>
    [HttpPost("{id:guid}/admin-einladung")]
    public async Task<ActionResult<AdminEinladungDto>> AdminEinladen(Guid id, AdminEinladungAnfrage anfrage)
    {
        if (!await db.Organisationen.AnyAsync(o => o.Id == id)) return NichtGefunden("Organisation nicht gefunden.");
        if (!EinladungsHelfer.IstGueltigeEmail(anfrage.Email)) return Ungueltig("Bitte eine gültige E-Mail-Adresse angeben.");
        var einladung = EinladungsHelfer.Erzeugen(id, anfrage.Email, istOrgAdmin: true, null, null,
            rechte.BenutzerId!.Value, zeit.GetUtcNow().UtcDateTime);
        db.Einladungen.Add(einladung);
        await db.SaveChangesAsync();
        return Created((string?)null, EinladungDto(einladung));
    }

    private async Task<ActionResult<AdminOrganisationDto>> SperreSetzen(Guid id, bool gesperrt)
    {
        var org = await db.Organisationen.FirstOrDefaultAsync(o => o.Id == id);
        if (org is null) return NichtGefunden("Organisation nicht gefunden.");
        if (org.Gesperrt != gesperrt)
        {
            org.Gesperrt = gesperrt;
            await db.SaveChangesAsync();
        }
        var anzahl = await db.OrgMitgliedschaften.Where(m => m.OrganisationId == id).Select(m => m.BenutzerId).Distinct().CountAsync();
        return new AdminOrganisationDto(org.Id, org.Name, org.Gesperrt, anzahl);
    }

    private static AdminEinladungDto EinladungDto(Einladung e) =>
        new(e.Email, EinladungsHelfer.Link(e.Token), DateTime.SpecifyKind(e.Ablauf, DateTimeKind.Utc));
}
