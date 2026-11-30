using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Shared.Setup;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Fahrzeuge einer Organisation (Leihkart, eigenes Kart, Auto). Vertrag: Shared/Dtos/StammdatenDtos.cs.</summary>
[Route("api/organisationen/{orgId:guid}/fahrzeuge")]
public class FahrzeugeController(AppDbContext db, Berechtigungen rechte) : OrgControllerBasis(rechte)
{
    private const int MaxTextLaenge = 100;

    [HttpGet]
    public async Task<ActionResult<List<FahrzeugDto>>> Liste(Guid orgId, [FromQuery] FahrzeugTyp? typ, [FromQuery] Guid? streckeId)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var abfrage = db.Fahrzeuge.Where(f => f.OrganisationId == orgId);
        if (typ is not null) abfrage = abfrage.Where(f => f.Typ == typ);
        if (streckeId is not null) abfrage = abfrage.Where(f => f.StreckeId == streckeId);
        var liste = await abfrage.Include(f => f.Strecke).ToListAsync();
        return liste
            .OrderBy(f => f.Typ)
            .ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(Dto)
            .ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FahrzeugDto>> Lesen(Guid orgId, Guid id)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var f = await FahrzeugAsync(orgId, id);
        return f is null ? NichtGefunden("Fahrzeug nicht gefunden.") : Dto(f);
    }

    [HttpPost]
    public async Task<ActionResult<FahrzeugDto>> Anlegen(Guid orgId, FahrzeugSpeichernAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        if (!await Rechte.DarfFahrzeugAnlegenAsync(orgId, anfrage.Typ))
            return Verboten("Fahrzeuge dürfen nur Org-Admins anlegen, Leihkarts auch Teamleiter.");

        var f = new Fahrzeug { OrganisationId = orgId, Typ = anfrage.Typ };
        if (await UebernehmenAsync(f, anfrage, orgId) is { } ungueltig) return ungueltig;
        db.Fahrzeuge.Add(f);
        await db.SaveChangesAsync();
        return Created($"/api/organisationen/{orgId}/fahrzeuge/{f.Id}", Dto(f));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FahrzeugDto>> Aendern(Guid orgId, Guid id, FahrzeugSpeichernAnfrage anfrage)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var f = await FahrzeugAsync(orgId, id);
        if (f is null) return NichtGefunden("Fahrzeug nicht gefunden.");
        if (!await Rechte.DarfFahrzeugeBearbeitenAsync(orgId)) return Verboten("Fahrzeuge ändern dürfen nur Org-Admins.");
        if (anfrage.Typ != f.Typ) return Ungueltig("Der Fahrzeugtyp kann nicht geändert werden. Lege ein neues Fahrzeug an.");

        if (await UebernehmenAsync(f, anfrage, orgId) is { } ungueltig) return ungueltig;
        await db.SaveChangesAsync();
        return Dto(f);
    }

    /// <summary>Soft Delete samt Setup-Vorlagen. Nicht möglich, solange das Fahrzeug in Sessions eingetragen ist.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Loeschen(Guid orgId, Guid id)
    {
        if (await OrgZugriffAsync(orgId, bearbeiten: false) is { } fehler) return fehler;
        var f = await FahrzeugAsync(orgId, id);
        if (f is null) return NichtGefunden("Fahrzeug nicht gefunden.");
        if (!await Rechte.DarfFahrzeugeBearbeitenAsync(orgId)) return Verboten("Fahrzeuge löschen dürfen nur Org-Admins.");
        if (await db.SessionFahrzeuge.AnyAsync(sf => sf.FahrzeugId == id))
            return Konflikt("Das Fahrzeug ist in Sessions eingetragen und kann nicht gelöscht werden.");

        var vorlagen = await db.SetupVorlagen.Include(v => v.Werte).Where(v => v.FahrzeugId == id).ToListAsync();
        foreach (var v in vorlagen) db.SetupVorlageWerte.RemoveRange(v.Werte);
        db.SetupVorlagen.RemoveRange(vorlagen);
        db.Fahrzeuge.Remove(f);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ------------------------------------------------------------ Hilfen

    private Task<Fahrzeug?> FahrzeugAsync(Guid orgId, Guid id) =>
        db.Fahrzeuge.Include(f => f.Strecke).FirstOrDefaultAsync(f => f.Id == id && f.OrganisationId == orgId);

    /// <summary>Prüft die Anfrage je Typ und überträgt die Felder. null = gültig, sonst die Fehlerantwort.</summary>
    private async Task<ObjectResult?> UebernehmenAsync(Fahrzeug f, FahrzeugSpeichernAnfrage a, Guid orgId)
    {
        var name = Text(a.Name);
        var klasse = Text(a.Klasse);
        var chassis = Text(a.Chassis);
        var modell = Text(a.Modell);
        var kartnummer = Text(a.Kartnummer);
        if (new[] { name, klasse, chassis, modell, kartnummer }.Any(t => t?.Length > MaxTextLaenge))
            return Ungueltig($"Texte dürfen höchstens {MaxTextLaenge} Zeichen lang sein.");

        switch (a.Typ)
        {
            case FahrzeugTyp.Leihkart:
                if (a.StreckeId is not { } streckeId) return Ungueltig("Bitte die Bahn (Strecke) des Leihkarts angeben.");
                // Fahrzeuge der Organisation sehen alle Mitglieder, daher nur offizielle Strecken (keine privaten)
                var strecke = await Rechte.SichtbareStrecken().FirstOrDefaultAsync(s => s.Id == streckeId && s.Offiziell);
                if (strecke is null) return Ungueltig("Die Strecke gibt es nicht oder sie ist nicht offiziell.");
                if (kartnummer is null) return Ungueltig("Bitte die Kartnummer angeben.");
                if (await db.Fahrzeuge.AnyAsync(x => x.OrganisationId == orgId && x.Id != f.Id && x.Typ == FahrzeugTyp.Leihkart
                                                     && x.StreckeId == streckeId && x.Kartnummer == kartnummer))
                    return Konflikt($"Das Leihkart {kartnummer} auf {strecke.Name} gibt es bereits.");
                f.StreckeId = strecke.Id;
                f.Strecke = strecke;
                f.Kartnummer = kartnummer;
                f.Name = name ?? $"Kart {kartnummer} ({strecke.Name})";
                f.Klasse = f.Chassis = f.Modell = null;
                break;

            case FahrzeugTyp.EigenesKart:
            case FahrzeugTyp.Auto:
                if (name is null) return Ungueltig("Bitte einen Namen angeben.");
                f.Name = name;
                f.Klasse = klasse;
                f.Chassis = a.Typ == FahrzeugTyp.EigenesKart ? chassis : null;
                f.Modell = a.Typ == FahrzeugTyp.Auto ? modell : null;
                f.StreckeId = null;
                f.Strecke = null;
                f.Kartnummer = null;
                break;

            default:
                return Ungueltig("Unbekannter Fahrzeugtyp.");
        }
        return null;
    }

    private static string? Text(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    internal static FahrzeugDto Dto(Fahrzeug f) =>
        new(f.Id, f.Typ, f.Name, f.StreckeId, f.Strecke?.Name, f.Kartnummer, f.Klasse, f.Chassis, f.Modell,
            SetupStartvorlage.HatSetup(f.Typ));
}
