using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Einladungen einer Organisation (nur Org-Admin). Vertrag: Shared/Dtos/OrganisationDtos.cs.</summary>
[Route("api/organisationen/{orgId:guid}/einladungen")]
public class OrgEinladungenController(AppDbContext db, Berechtigungen rechte, TimeProvider zeit) : OrgControllerBasis(rechte)
{
    [HttpGet]
    public async Task<ActionResult<List<EinladungDto>>> Liste(Guid orgId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        var einladungen = await db.Einladungen.Where(e => e.OrganisationId == orgId).ToListAsync();
        var teamNamen = await TeamNamenAsync(orgId);
        var jetzt = zeit.GetUtcNow().UtcDateTime;
        return einladungen
            .OrderByDescending(e => e.GeaendertAm)
            .Select(e => Dto(e, teamNamen, jetzt))
            .ToList();
    }

    [HttpPost]
    public async Task<ActionResult<EinladungDto>> Anlegen(Guid orgId, EinladungAnlegenAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        if (!EinladungsHelfer.IstGueltigeEmail(anfrage.Email)) return Ungueltig("Bitte eine gültige E-Mail-Adresse angeben.");
        if (anfrage.TeamId.HasValue != anfrage.Rolle.HasValue)
            return Ungueltig("Team und Rolle bitte zusammen angeben (oder beide leer lassen).");
        if (anfrage.Rolle is { } r && !Enum.IsDefined(r)) return Ungueltig("Unbekannte Rolle.");
        if (anfrage.TeamId is { } teamId && !await db.Teams.AnyAsync(t => t.Id == teamId && t.OrganisationId == orgId))
            return Ungueltig("Das Team gehört nicht zu dieser Organisation.");

        var jetzt = zeit.GetUtcNow().UtcDateTime;
        var e = EinladungsHelfer.Erzeugen(orgId, anfrage.Email, anfrage.IstOrgAdmin, anfrage.TeamId, anfrage.Rolle, Ich, jetzt);
        db.Einladungen.Add(e);
        await db.SaveChangesAsync();
        return Created((string?)null, Dto(e, await TeamNamenAsync(orgId), jetzt));
    }

    /// <summary>Widerruft die Einladung (der Link funktioniert danach nicht mehr).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Widerrufen(Guid orgId, Guid id)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: true) is { } fehler) return fehler;
        var e = await db.Einladungen.FirstOrDefaultAsync(x => x.Id == id && x.OrganisationId == orgId);
        if (e is null) return NichtGefunden("Einladung nicht gefunden.");
        db.Einladungen.Remove(e);
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>SQLite liefert DateTime ohne Kind zurück, gespeichert wird immer UTC.</summary>
    private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private Task<Dictionary<Guid, string>> TeamNamenAsync(Guid orgId) =>
        db.Teams.IgnoreQueryFilters().Where(t => t.OrganisationId == orgId).ToDictionaryAsync(t => t.Id, t => t.Name);

    private static EinladungDto Dto(Einladung e, Dictionary<Guid, string> teamNamen, DateTime jetzt)
    {
        var status = EinladungsHelfer.Status(e, jetzt);
        return new EinladungDto(e.Id, e.Email, e.IstOrgAdmin, e.TeamId,
            e.TeamId is { } t ? teamNamen.GetValueOrDefault(t) : null, e.Rolle, Utc(e.Ablauf), e.AngenommenAm is { } a ? Utc(a) : null, status,
            status == EinladungStatus.Offen ? EinladungsHelfer.Link(e.Token) : null);
    }
}
