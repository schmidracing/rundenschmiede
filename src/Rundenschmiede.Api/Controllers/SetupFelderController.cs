using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Shared.Setup;

namespace Rundenschmiede.Api.Controllers;

/// <summary>
/// Erweiterbare Setup-Felder einer Organisation pro Fahrzeugtyp (EigenesKart, Auto).
/// Startvorlage beim ersten Zugriff: <see cref="SetupFelderStart"/>. Vertrag: Shared/Dtos/StammdatenDtos.cs.
/// </summary>
[Route("api/organisationen/{orgId:guid}/setup-felder")]
public class SetupFelderController(AppDbContext db, Berechtigungen rechte) : OrgControllerBasis(rechte)
{
    private const int MaxNameLaenge = 100;
    private const int MaxEinheitLaenge = 20;

    [HttpGet]
    public async Task<ActionResult<List<SetupFeldDto>>> Liste(Guid orgId, [FromQuery] FahrzeugTyp? typ)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        if (TypPruefen(typ) is { } ungueltig) return ungueltig;

        await SetupFelderStart.SicherstellenAsync(db, typ!.Value, orgId, null);
        return await ListeAsync(orgId, typ.Value);
    }

    [HttpPost]
    public async Task<ActionResult<SetupFeldDto>> Anlegen(Guid orgId, SetupFeldAnlegenAnfrage anfrage)
    {
        if (await BearbeitenZugriffAsync(orgId) is { } fehler) return fehler;
        if (TypPruefen(anfrage.Fahrzeugtyp) is { } ungueltigTyp) return ungueltigTyp;
        var typ = anfrage.Fahrzeugtyp;

        // Erst die Startvorlage, sonst würde das erste eigene Feld sie für immer verhindern
        await SetupFelderStart.SicherstellenAsync(db, typ, orgId, null);

        var feld = new SetupFeld { OrganisationId = orgId, Fahrzeugtyp = typ, Name = "" };
        if (await UebernehmenAsync(feld, anfrage.Name, anfrage.Einheit, anfrage.Gruppe) is { } ungueltig) return ungueltig;
        feld.Reihenfolge = anfrage.Reihenfolge
            ?? (await db.SetupFelder.Where(f => f.OrganisationId == orgId && f.Fahrzeugtyp == typ)
                .MaxAsync(f => (int?)f.Reihenfolge) ?? 0) + SetupStartvorlage.ReihenfolgeSchritt;
        db.SetupFelder.Add(feld);
        await db.SaveChangesAsync();
        return Created($"/api/organisationen/{orgId}/setup-felder/{feld.Id}", Dto(feld));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SetupFeldDto>> Aendern(Guid orgId, Guid id, SetupFeldAendernAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var feld = await db.SetupFelder.FirstOrDefaultAsync(f => f.Id == id && f.OrganisationId == orgId);
        if (feld is null) return NichtGefunden("Setup-Feld nicht gefunden.");
        if (await BearbeitenZugriffAsync(orgId) is { } verboten) return verboten;

        if (await UebernehmenAsync(feld, anfrage.Name, anfrage.Einheit, anfrage.Gruppe) is { } ungueltig) return ungueltig;
        if (anfrage.Reihenfolge is { } r) feld.Reihenfolge = r;
        await db.SaveChangesAsync();
        return Dto(feld);
    }

    /// <summary>Setzt die Reihenfolge aller Felder eines Typs (10, 20, 30 …).</summary>
    [HttpPut("reihenfolge")]
    public async Task<ActionResult<List<SetupFeldDto>>> Reihenfolge(Guid orgId, SetupFeldReihenfolgeAnfrage anfrage)
    {
        if (await BearbeitenZugriffAsync(orgId) is { } fehler) return fehler;
        if (TypPruefen(anfrage.Fahrzeugtyp) is { } ungueltigTyp) return ungueltigTyp;
        var typ = anfrage.Fahrzeugtyp;
        await SetupFelderStart.SicherstellenAsync(db, typ, orgId, null);

        var felder = await db.SetupFelder.Where(f => f.OrganisationId == orgId && f.Fahrzeugtyp == typ).ToListAsync();
        var ids = anfrage.FeldIds ?? [];
        if (ids.Count != felder.Count || ids.Distinct().Count() != ids.Count || !ids.All(i => felder.Any(f => f.Id == i)))
            return Ungueltig("Die Liste muss alle Setup-Felder des Fahrzeugtyps genau einmal enthalten.");

        for (var i = 0; i < ids.Count; i++)
            felder.Single(f => f.Id == ids[i]).Reihenfolge = (i + 1) * SetupStartvorlage.ReihenfolgeSchritt;
        await db.SaveChangesAsync();
        return await ListeAsync(orgId, typ);
    }

    /// <summary>Soft Delete. Vorhandene Werte in Stints und Vorlagen bleiben in der Datenbank.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Loeschen(Guid orgId, Guid id)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var feld = await db.SetupFelder.FirstOrDefaultAsync(f => f.Id == id && f.OrganisationId == orgId);
        if (feld is null) return NichtGefunden("Setup-Feld nicht gefunden.");
        if (await BearbeitenZugriffAsync(orgId) is { } verboten) return verboten;

        db.SetupFelder.Remove(feld);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ------------------------------------------------------------ Hilfen

    private async Task<ActionResult?> BearbeitenZugriffAsync(Guid orgId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        return await Rechte.DarfSetupFelderBearbeitenAsync(orgId) ? null : Verboten("Setup-Felder bearbeiten dürfen nur Org-Admins.");
    }

    private ObjectResult? TypPruefen(FahrzeugTyp? typ) => typ switch
    {
        null => Ungueltig("Bitte den Fahrzeugtyp angeben (EigenesKart oder Auto)."),
        FahrzeugTyp.Leihkart => Ungueltig("Leihkarts haben kein Setup."),
        _ when !SetupStartvorlage.HatSetup(typ.Value) => Ungueltig("Unbekannter Fahrzeugtyp."),
        _ => null,
    };

    private async Task<ObjectResult?> UebernehmenAsync(SetupFeld feld, string? name, string? einheit, string? gruppe)
    {
        var n = Text(name);
        var e = Text(einheit);
        var g = Text(gruppe);
        if (n is null) return Ungueltig("Bitte einen Namen angeben.");
        if (n.Length > MaxNameLaenge || g?.Length > MaxNameLaenge) return Ungueltig($"Name und Gruppe dürfen höchstens {MaxNameLaenge} Zeichen lang sein.");
        if (e?.Length > MaxEinheitLaenge) return Ungueltig($"Die Einheit darf höchstens {MaxEinheitLaenge} Zeichen lang sein.");

        var norm = n.ToUpper();
        if (await db.SetupFelder.AnyAsync(f => f.OrganisationId == feld.OrganisationId && f.Fahrzeugtyp == feld.Fahrzeugtyp
                                               && f.Id != feld.Id && f.Name.ToUpper() == norm))
            return Konflikt($"Ein Setup-Feld „{n}“ gibt es für diesen Fahrzeugtyp bereits.");

        feld.Name = n;
        feld.Einheit = e;
        feld.Gruppe = g;
        return null;
    }

    private async Task<List<SetupFeldDto>> ListeAsync(Guid orgId, FahrzeugTyp typ)
    {
        var felder = await db.SetupFelder.Where(f => f.OrganisationId == orgId && f.Fahrzeugtyp == typ).ToListAsync();
        return felder.OrderBy(f => f.Reihenfolge).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).Select(Dto).ToList();
    }

    private static string? Text(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static SetupFeldDto Dto(SetupFeld f) => new(f.Id, f.Fahrzeugtyp, f.Name, f.Einheit, f.Gruppe, f.Reihenfolge);
}
