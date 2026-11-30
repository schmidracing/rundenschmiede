using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Shared.Setup;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Setup-Vorlagen eines Fahrzeugs (z. B. „Standard Regen“). Vertrag: Shared/Dtos/StammdatenDtos.cs.</summary>
[Route("api/organisationen/{orgId:guid}/fahrzeuge/{fahrzeugId:guid}/setup-vorlagen")]
public class SetupVorlagenController(AppDbContext db, Berechtigungen rechte) : OrgControllerBasis(rechte)
{
    private const int MaxNameLaenge = 100;
    private const int MaxWertLaenge = 200;

    [HttpGet]
    public async Task<ActionResult<List<SetupVorlageKurzDto>>> Liste(Guid orgId, Guid fahrzeugId)
    {
        if (await FahrzeugZugriffAsync(orgId, fahrzeugId, bearbeiten: false) is { Fehler: { } fehler }) return fehler;
        var liste = await db.SetupVorlagen.Where(v => v.FahrzeugId == fahrzeugId)
            .Select(v => new SetupVorlageKurzDto(v.Id, v.FahrzeugId, v.Name)).ToListAsync();
        return liste.OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SetupVorlageDto>> Lesen(Guid orgId, Guid fahrzeugId, Guid id)
    {
        if (await FahrzeugZugriffAsync(orgId, fahrzeugId, bearbeiten: false) is { Fehler: { } fehler }) return fehler;
        var v = await VorlageAsync(fahrzeugId, id);
        return v is null ? NichtGefunden("Setup-Vorlage nicht gefunden.") : await DtoAsync(v);
    }

    [HttpPost]
    public async Task<ActionResult<SetupVorlageDto>> Anlegen(Guid orgId, Guid fahrzeugId, SetupVorlageSpeichernAnfrage anfrage)
    {
        var zugriff = await FahrzeugZugriffAsync(orgId, fahrzeugId, bearbeiten: true);
        if (zugriff.Fehler is { } fehler) return fehler;

        var v = new SetupVorlage { FahrzeugId = fahrzeugId, Name = "" };
        if (await UebernehmenAsync(v, zugriff.Fahrzeug!, anfrage) is { } ungueltig) return ungueltig;
        db.SetupVorlagen.Add(v);
        await db.SaveChangesAsync();
        return Created($"/api/organisationen/{orgId}/fahrzeuge/{fahrzeugId}/setup-vorlagen/{v.Id}", await DtoAsync(v));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SetupVorlageDto>> Aendern(Guid orgId, Guid fahrzeugId, Guid id, SetupVorlageSpeichernAnfrage anfrage)
    {
        var zugriff = await FahrzeugZugriffAsync(orgId, fahrzeugId, bearbeiten: true);
        if (zugriff.Fehler is { } fehler) return fehler;
        var v = await VorlageAsync(fahrzeugId, id);
        if (v is null) return NichtGefunden("Setup-Vorlage nicht gefunden.");

        if (await UebernehmenAsync(v, zugriff.Fahrzeug!, anfrage) is { } ungueltig) return ungueltig;
        await db.SaveChangesAsync();
        return await DtoAsync(v);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Loeschen(Guid orgId, Guid fahrzeugId, Guid id)
    {
        if (await FahrzeugZugriffAsync(orgId, fahrzeugId, bearbeiten: true) is { Fehler: { } fehler }) return fehler;
        var v = await VorlageAsync(fahrzeugId, id);
        if (v is null) return NichtGefunden("Setup-Vorlage nicht gefunden.");
        db.SetupVorlageWerte.RemoveRange(v.Werte);
        db.SetupVorlagen.Remove(v);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ------------------------------------------------------------ Hilfen

    private sealed record Zugriff(ActionResult? Fehler, Fahrzeug? Fahrzeug);

    /// <summary>Org-Mitglied (sonst 404), Fahrzeug der Organisation (404), mit Setup (400), beim Bearbeiten Recht (403).</summary>
    private async Task<Zugriff> FahrzeugZugriffAsync(Guid orgId, Guid fahrzeugId, bool bearbeiten)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return new(fehler, null);
        var f = await db.Fahrzeuge.FirstOrDefaultAsync(f => f.Id == fahrzeugId && f.OrganisationId == orgId);
        if (f is null) return new(NichtGefunden("Fahrzeug nicht gefunden."), null);
        if (!SetupStartvorlage.HatSetup(f.Typ)) return new(Ungueltig("Leihkarts haben kein Setup und keine Setup-Vorlagen."), null);
        if (bearbeiten && !await Rechte.DarfSetupVorlagenBearbeitenAsync(orgId))
            return new(Verboten("Setup-Vorlagen bearbeiten dürfen nur Org-Admins, Teamleiter und Mechaniker."), null);
        return new(null, f);
    }

    /// <summary>Lädt die Vorlage samt aller (nicht gelöschten) Wert-Zeilen, auch zu inzwischen gelöschten Feldern.</summary>
    private Task<SetupVorlage?> VorlageAsync(Guid fahrzeugId, Guid id) =>
        db.SetupVorlagen.Include(v => v.Werte).FirstOrDefaultAsync(v => v.Id == id && v.FahrzeugId == fahrzeugId);

    /// <summary>
    /// Name und Werte übernehmen. Werte nur für (nicht gelöschte) Felder der Organisation und des Fahrzeugtyps.
    /// Leere Werte = nicht gesetzt. Werte zu gelöschten Feldern bleiben unverändert in der Datenbank.
    /// </summary>
    private async Task<ObjectResult?> UebernehmenAsync(SetupVorlage v, Fahrzeug fahrzeug, SetupVorlageSpeichernAnfrage a)
    {
        var name = string.IsNullOrWhiteSpace(a.Name) ? null : a.Name.Trim();
        if (name is null) return Ungueltig("Bitte einen Namen angeben.");
        if (name.Length > MaxNameLaenge) return Ungueltig($"Der Name darf höchstens {MaxNameLaenge} Zeichen lang sein.");
        var norm = name.ToUpper();
        if (await db.SetupVorlagen.AnyAsync(x => x.FahrzeugId == v.FahrzeugId && x.Id != v.Id && x.Name.ToUpper() == norm))
            return Konflikt($"Eine Setup-Vorlage „{name}“ gibt es für dieses Fahrzeug bereits.");

        var gueltigeFelder = (await db.SetupFelder
            .Where(f => f.OrganisationId == fahrzeug.OrganisationId && f.Fahrzeugtyp == fahrzeug.Typ)
            .Select(f => f.Id).ToListAsync()).ToHashSet();

        var neu = new Dictionary<Guid, string>();
        foreach (var (feldId, wert) in a.Werte ?? new Dictionary<Guid, string?>())
        {
            if (!gueltigeFelder.Contains(feldId))
                return Ungueltig("Ein Wert gehört zu keinem Setup-Feld dieses Fahrzeugtyps in der Organisation.");
            if (string.IsNullOrWhiteSpace(wert)) continue;
            var w = wert.Trim();
            if (w.Length > MaxWertLaenge) return Ungueltig($"Setup-Werte dürfen höchstens {MaxWertLaenge} Zeichen lang sein.");
            neu[feldId] = w;
        }

        v.Name = name;
        foreach (var alt in v.Werte.Where(w => gueltigeFelder.Contains(w.SetupFeldId)).ToList())
        {
            if (neu.Remove(alt.SetupFeldId, out var w))
            {
                if (alt.Wert != w) alt.Wert = w;
            }
            else
            {
                db.SetupVorlageWerte.Remove(alt);
                v.Werte.Remove(alt);
            }
        }
        // Explizit hinzufügen: Ids sind schon gesetzt, über die Navigation allein hielte EF sie für vorhanden
        foreach (var (feldId, w) in neu)
        {
            var wert = new SetupVorlageWert { SetupVorlageId = v.Id, SetupFeldId = feldId, Wert = w };
            db.SetupVorlageWerte.Add(wert);
            if (!v.Werte.Contains(wert)) v.Werte.Add(wert); // EF ergänzt die Liste bei bereits verfolgter Vorlage selbst
        }
        return null;
    }

    private async Task<SetupVorlageDto> DtoAsync(SetupVorlage v)
    {
        var fahrzeug = await db.Fahrzeuge.Where(f => f.Id == v.FahrzeugId).Select(f => new { f.OrganisationId, f.Typ }).FirstAsync();
        var aktiveFelder = (await db.SetupFelder
            .Where(f => f.OrganisationId == fahrzeug.OrganisationId && f.Fahrzeugtyp == fahrzeug.Typ)
            .Select(f => f.Id).ToListAsync()).ToHashSet();
        var werte = v.Werte
            .Where(w => !w.Geloescht && aktiveFelder.Contains(w.SetupFeldId) && !string.IsNullOrWhiteSpace(w.Wert))
            .ToDictionary(w => w.SetupFeldId, w => w.Wert);
        return new SetupVorlageDto(v.Id, v.FahrzeugId, v.Name, werte);
    }
}
