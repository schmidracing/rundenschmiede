using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Api.Renndaten;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>
/// Fahrzeuge einer Session mit Runden, Stints und Setups. Vertrag: Shared/Dtos/RenndatenDtos.cs.
/// Die Fachlogik steckt im <see cref="RenndatenDienst"/> (später auch für das private Logbuch).
/// </summary>
[Route("api/organisationen/{orgId:guid}/veranstaltungen/{vId:guid}/sessions/{sId:guid}/fahrzeuge")]
public class SessionDatenController(AppDbContext db, Berechtigungen rechte, RenndatenDienst dienst)
    : RenndatenControllerBasis(db, rechte, dienst)
{
    // ------------------------------------------------------------ Fahrzeuge der Session

    [HttpPost]
    public async Task<ActionResult<SessionFahrzeugDto>> FahrzeugHinzufuegen(Guid orgId, Guid vId, Guid sId, SessionFahrzeugAnlegenAnfrage a)
    {
        await SessionAsync(orgId, vId, sId, RenndatenZugriff.Bearbeiten);
        if (!await Db.Fahrzeuge.AnyAsync(f => f.Id == a.FahrzeugId && f.OrganisationId == orgId))
            throw RenndatenFehler.Ungueltig("Fahrzeug nicht gefunden. Es muss zur Organisation gehören.");
        if (await Db.SessionFahrzeuge.AnyAsync(x => x.SessionId == sId && x.FahrzeugId == a.FahrzeugId))
            throw RenndatenFehler.Konflikt("Das Fahrzeug ist schon in dieser Session.");

        var sf = new SessionFahrzeug { SessionId = sId, FahrzeugId = a.FahrzeugId };
        Db.SessionFahrzeuge.Add(sf);
        await Db.SaveChangesAsync();
        return Created($"/api/organisationen/{orgId}/veranstaltungen/{vId}/sessions/{sId}/fahrzeuge/{sf.Id}",
            await Dienst.SessionFahrzeugDtoAsync(sf.Id));
    }

    /// <summary>Entfernt das Fahrzeug aus der Session samt Runden, Stints und Setups.</summary>
    [HttpDelete("{sfId:guid}")]
    public async Task<IActionResult> FahrzeugEntfernen(Guid orgId, Guid vId, Guid sId, Guid sfId)
    {
        var sf = await SessionFahrzeugAsync(orgId, vId, sId, sfId, RenndatenZugriff.Bearbeiten);
        await Dienst.SessionFahrzeugLoeschenAsync(sf.Id);
        await Db.SaveChangesAsync();
        return NoContent();
    }

    // ------------------------------------------------------------ Runden

    /// <summary>
    /// Vorschau (Konzept Kap. 6): Text oder Rundenliste lesen, ungültige Runden und Stints vorschlagen. Speichert nichts.
    /// </summary>
    [HttpPost("{sfId:guid}/runden/vorschau")]
    public async Task<ActionResult<RundenVorschauDto>> RundenVorschau(Guid orgId, Guid vId, Guid sId, Guid sfId, RundenVorschauAnfrage a)
    {
        await SessionFahrzeugAsync(orgId, vId, sId, sfId, RenndatenZugriff.Bearbeiten);
        return a.Text is not null || a.Runden is null
            ? RenndatenDienst.VorschauAusText(a.Text)
            : RenndatenDienst.VorschauAusListe(a.Runden);
    }

    /// <summary>Ersetzt alle Runden (alte per Soft Delete), optional gleich mit Stints.</summary>
    [HttpPut("{sfId:guid}/runden")]
    public async Task<ActionResult<SessionFahrzeugDto>> RundenSpeichern(Guid orgId, Guid vId, Guid sId, Guid sfId, RundenSpeichernAnfrage a)
    {
        var sf = await SessionFahrzeugAsync(orgId, vId, sId, sfId, RenndatenZugriff.Bearbeiten);
        await Dienst.RundenErsetzenAsync(sf, Besitzer(orgId), a.Runden ?? [], a.Stints);
        return await Dienst.SessionFahrzeugDtoAsync(sf.Id);
    }

    [HttpPut("{sfId:guid}/runden/{nummer:int}")]
    public async Task<ActionResult<SessionFahrzeugDto>> RundeAendern(Guid orgId, Guid vId, Guid sId, Guid sfId, int nummer, RundeAendernAnfrage a)
    {
        var sf = await SessionFahrzeugAsync(orgId, vId, sId, sfId, RenndatenZugriff.Bearbeiten);
        await Dienst.RundeAendernAsync(sf, nummer, a);
        return await Dienst.SessionFahrzeugDtoAsync(sf.Id);
    }

    // ------------------------------------------------------------ Stints

    [HttpPut("{sfId:guid}/stints")]
    public async Task<ActionResult<SessionFahrzeugDto>> StintsSpeichern(Guid orgId, Guid vId, Guid sId, Guid sfId, StintsSpeichernAnfrage a)
    {
        var sf = await SessionFahrzeugAsync(orgId, vId, sId, sfId, RenndatenZugriff.Bearbeiten);
        await Dienst.StintsErsetzenAsync(sf, Besitzer(orgId), a.Stints ?? []);
        return await Dienst.SessionFahrzeugDtoAsync(sf.Id);
    }

    [HttpPost("{sfId:guid}/stints")]
    public async Task<ActionResult<StintDto>> StintAnlegen(Guid orgId, Guid vId, Guid sId, Guid sfId, StintSpeichernAnfrage a)
    {
        var sf = await SessionFahrzeugAsync(orgId, vId, sId, sfId, RenndatenZugriff.Bearbeiten);
        var liste = await Dienst.StintEingabenAsync(sf.Id);
        liste.Add(new StintEingabeDto(null, a.VonRunde, a.BisRunde, a.FahrerBenutzerId, a.Notizen));
        var neu = (await Dienst.StintsErsetzenAsync(sf, Besitzer(orgId), liste))[^1];
        return Created($"/api/organisationen/{orgId}/veranstaltungen/{vId}/sessions/{sId}/fahrzeuge/{sfId}/stints/{neu.Id}",
            await Dienst.StintDtoAsync(neu.Id));
    }

    [HttpPut("{sfId:guid}/stints/{stintId:guid}")]
    public async Task<ActionResult<StintDto>> StintAendern(Guid orgId, Guid vId, Guid sId, Guid sfId, Guid stintId, StintSpeichernAnfrage a)
    {
        var sf = await SessionFahrzeugAsync(orgId, vId, sId, sfId, RenndatenZugriff.Bearbeiten);
        await StintAsync(sf.Id, stintId);
        var liste = (await Dienst.StintEingabenAsync(sf.Id))
            .Select(e => e.Id == stintId ? new StintEingabeDto(stintId, a.VonRunde, a.BisRunde, a.FahrerBenutzerId, a.Notizen) : e)
            .ToList();
        await Dienst.StintsErsetzenAsync(sf, Besitzer(orgId), liste);
        return await Dienst.StintDtoAsync(stintId);
    }

    [HttpDelete("{sfId:guid}/stints/{stintId:guid}")]
    public async Task<IActionResult> StintLoeschen(Guid orgId, Guid vId, Guid sId, Guid sfId, Guid stintId)
    {
        var sf = await SessionFahrzeugAsync(orgId, vId, sId, sfId, RenndatenZugriff.Bearbeiten);
        await StintAsync(sf.Id, stintId);
        var liste = (await Dienst.StintEingabenAsync(sf.Id)).Where(e => e.Id != stintId).ToList();
        await Dienst.StintsErsetzenAsync(sf, Besitzer(orgId), liste);
        return NoContent();
    }

    // ------------------------------------------------------------ Setup pro Stint

    [HttpGet("{sfId:guid}/stints/{stintId:guid}/setup")]
    public async Task<ActionResult<StintSetupDto>> SetupLesen(Guid orgId, Guid vId, Guid sId, Guid sfId, Guid stintId)
    {
        var (_, st) = await SetupStintAsync(orgId, vId, sId, sfId, stintId, RenndatenZugriff.Lesen);
        return await Dienst.SetupAsync(st);
    }

    [HttpPut("{sfId:guid}/stints/{stintId:guid}/setup")]
    public async Task<ActionResult<StintSetupDto>> SetupSpeichern(Guid orgId, Guid vId, Guid sId, Guid sfId, Guid stintId, StintSetupSpeichernAnfrage a)
    {
        var (sf, st) = await SetupStintAsync(orgId, vId, sId, sfId, stintId, RenndatenZugriff.Setups);
        await Dienst.SetupSetzenAsync(st, sf, Besitzer(orgId), a.Werte ?? new Dictionary<Guid, string?>());
        return await Dienst.SetupAsync(st);
    }

    [HttpPost("{sfId:guid}/stints/{stintId:guid}/setup/vorlage/{vorlageId:guid}")]
    public async Task<ActionResult<StintSetupDto>> VorlageLaden(Guid orgId, Guid vId, Guid sId, Guid sfId, Guid stintId, Guid vorlageId)
    {
        var (sf, st) = await SetupStintAsync(orgId, vId, sId, sfId, stintId, RenndatenZugriff.Setups);
        await Dienst.VorlageLadenAsync(st, sf, vorlageId);
        return await Dienst.SetupAsync(st);
    }

    private async Task<(SessionFahrzeug Sf, Stint St)> SetupStintAsync(Guid orgId, Guid vId, Guid sId, Guid sfId, Guid stintId, RenndatenZugriff zugriff)
    {
        var sf = await SessionFahrzeugAsync(orgId, vId, sId, sfId, zugriff);
        var st = await StintAsync(sf.Id, stintId);
        await Dienst.SetupMoeglichAsync(sf);
        return (sf, st);
    }
}
