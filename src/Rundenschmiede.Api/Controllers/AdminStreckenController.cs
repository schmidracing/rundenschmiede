using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Plattform-Admin: offizielle Strecken verwalten. Vertrag: Shared/Dtos/StammdatenDtos.cs.</summary>
[Route("api/admin/strecken")]
[Authorize]
public class AdminStreckenController(AppDbContext db, Berechtigungen rechte) : ApiControllerBasis, IAsyncActionFilter
{
    private const int MaxTextLaenge = 100;

    /// <summary>Alle Aktionen: nur Plattform-Admin (sonst 403).</summary>
    [NonAction]
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!await rechte.DarfOffizielleStreckenVerwaltenAsync())
        {
            context.Result = Verboten("Nur für Plattform-Admins.");
            return;
        }
        await next();
    }

    [HttpGet]
    public async Task<List<StreckeDto>> Liste()
    {
        var liste = await db.Strecken.Where(s => s.Offiziell).ToListAsync();
        return liste.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.Variante)
            .Select(s => StreckenDto.Aus(s, rechte.BenutzerId)).ToList();
    }

    [HttpPost]
    public async Task<ActionResult<StreckeDto>> Anlegen(StreckeSpeichernAnfrage anfrage)
    {
        var s = new Strecke { Name = "", Offiziell = true, ErstelltVonId = rechte.BenutzerId };
        if (await UebernehmenAsync(s, anfrage) is { } fehler) return fehler;
        db.Strecken.Add(s);
        await db.SaveChangesAsync();
        return Created($"/api/strecken/{s.Id}", StreckenDto.Aus(s, rechte.BenutzerId));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<StreckeDto>> Aendern(Guid id, StreckeSpeichernAnfrage anfrage)
    {
        var s = await db.Strecken.FirstOrDefaultAsync(s => s.Id == id && s.Offiziell);
        if (s is null) return NichtGefunden("Strecke nicht gefunden.");
        if (await UebernehmenAsync(s, anfrage) is { } fehler) return fehler;
        await db.SaveChangesAsync();
        return StreckenDto.Aus(s, rechte.BenutzerId);
    }

    /// <summary>Soft Delete. Nicht möglich, solange Veranstaltungen oder Fahrzeuge die Strecke verwenden.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Loeschen(Guid id)
    {
        var s = await db.Strecken.FirstOrDefaultAsync(s => s.Id == id && s.Offiziell);
        if (s is null) return NichtGefunden("Strecke nicht gefunden.");
        if (await db.Veranstaltungen.AnyAsync(v => v.StreckeId == id) || await db.Fahrzeuge.AnyAsync(f => f.StreckeId == id))
            return Konflikt("Die Strecke wird von Veranstaltungen oder Leihkarts verwendet und kann nicht gelöscht werden.");
        db.Strecken.Remove(s);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<ObjectResult?> UebernehmenAsync(Strecke s, StreckeSpeichernAnfrage a)
    {
        var name = Text(a.Name);
        var ort = Text(a.Ort);
        var variante = Text(a.Variante);
        if (name is null) return Ungueltig("Bitte einen Namen angeben.");
        if (new[] { name, ort, variante }.Any(t => t?.Length > MaxTextLaenge))
            return Ungueltig($"Texte dürfen höchstens {MaxTextLaenge} Zeichen lang sein.");
        if (a.LaengeMeter is < 1 or > 100_000) return Ungueltig("Die Länge muss zwischen 1 und 100000 Metern liegen.");

        var nameNorm = name.ToUpper();
        var varianteNorm = variante?.ToUpper();
        if (await db.Strecken.AnyAsync(x => x.Offiziell && x.Id != s.Id && x.Name.ToUpper() == nameNorm
                                            && (x.Variante == null ? varianteNorm == null : x.Variante.ToUpper() == varianteNorm)))
            return Konflikt(variante is null
                ? $"Die offizielle Strecke „{name}“ gibt es bereits."
                : $"Die offizielle Strecke „{name}“ ({variante}) gibt es bereits.");

        s.Name = name;
        s.Ort = ort;
        s.Variante = variante;
        s.LaengeMeter = a.LaengeMeter;
        return null;
    }

    private static string? Text(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
