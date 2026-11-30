using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Api.Renndaten;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Veranstaltungen und Sessions eines Teams. Vertrag: Shared/Dtos/RenndatenDtos.cs.</summary>
[Route("api/organisationen/{orgId:guid}/veranstaltungen")]
public class VeranstaltungenController(AppDbContext db, Berechtigungen rechte, RenndatenDienst dienst)
    : RenndatenControllerBasis(db, rechte, dienst)
{
    // ------------------------------------------------------------ Veranstaltungen

    [HttpGet]
    public async Task<ActionResult<List<VeranstaltungListeDto>>> Liste(Guid orgId, [FromQuery] Guid? teamId)
    {
        await MitgliedPruefenAsync(orgId);
        var abfrage = await Rechte.SichtbareVeranstaltungenAsync(orgId);
        if (teamId is { } t) abfrage = abfrage.Where(v => v.TeamId == t);

        var liste = await abfrage
            .OrderByDescending(v => v.Von).ThenBy(v => v.Name)
            .Select(v => new
            {
                v.Id, v.Name, TeamId = v.TeamId!.Value, TeamName = v.Team!.Name, v.Team.Farbe,
                v.StreckeId, v.Von, v.Bis, Anzahl = v.Sessions.Count()
            })
            .ToListAsync();
        var strecken = await StreckenNamenAsync(liste.Select(v => v.StreckeId));
        return liste.Select(v => new VeranstaltungListeDto(v.Id, v.Name, v.TeamId, v.TeamName, v.Farbe, v.StreckeId,
            strecken.GetValueOrDefault(v.StreckeId, ""), v.Von, v.Bis, v.Anzahl)).ToList();
    }

    [HttpGet("{vId:guid}")]
    public async Task<ActionResult<VeranstaltungDto>> Lesen(Guid orgId, Guid vId)
    {
        var v = await VeranstaltungAsync(orgId, vId, RenndatenZugriff.Lesen);
        return await DtoAsync(v);
    }

    [HttpPost]
    public async Task<ActionResult<VeranstaltungDto>> Anlegen(Guid orgId, VeranstaltungAnlegenAnfrage a)
    {
        await MitgliedPruefenAsync(orgId);
        if (await Rechte.OrganisationVonTeamAsync(a.TeamId) != orgId) throw RenndatenFehler.NichtGefunden("Team nicht gefunden.");
        if (!await Rechte.DarfTeamRenndatenBearbeitenAsync(a.TeamId))
            throw RenndatenFehler.Verboten("Veranstaltungen dürfen nur Teamleiter des Teams und Org-Admins anlegen.");

        var v = new Veranstaltung { TeamId = a.TeamId, Name = "" };
        await UebernehmenAsync(v, a.Name, a.StreckeId, a.Von, a.Bis);
        Db.Veranstaltungen.Add(v);
        await Db.SaveChangesAsync();
        return Created($"/api/organisationen/{orgId}/veranstaltungen/{v.Id}", await DtoAsync(v));
    }

    [HttpPut("{vId:guid}")]
    public async Task<ActionResult<VeranstaltungDto>> Aendern(Guid orgId, Guid vId, VeranstaltungAendernAnfrage a)
    {
        var v = await VeranstaltungAsync(orgId, vId, RenndatenZugriff.Bearbeiten);
        await UebernehmenAsync(v, a.Name, a.StreckeId, a.Von, a.Bis);
        await Db.SaveChangesAsync();
        return await DtoAsync(v);
    }

    /// <summary>Löscht die Veranstaltung samt Sessions, Runden, Stints und Setups (Soft Delete).</summary>
    [HttpDelete("{vId:guid}")]
    public async Task<IActionResult> Loeschen(Guid orgId, Guid vId)
    {
        var v = await VeranstaltungAsync(orgId, vId, RenndatenZugriff.Bearbeiten);
        await Dienst.VeranstaltungLoeschenAsync(v);
        await Db.SaveChangesAsync();
        return NoContent();
    }

    private async Task UebernehmenAsync(Veranstaltung v, string? name, Guid streckeId, DateOnly von, DateOnly bis)
    {
        if (string.IsNullOrWhiteSpace(name)) throw RenndatenFehler.Ungueltig("Bitte einen Namen angeben.");
        if (name.Trim().Length > 200) throw RenndatenFehler.Ungueltig("Der Name ist zu lang (höchstens 200 Zeichen).");
        if (bis < von) throw RenndatenFehler.Ungueltig("„Bis“ darf nicht vor „Von“ liegen.");
        // Teamrennen nur auf offiziellen Strecken (private Strecken gehören ins Logbuch). Die bisherige Strecke bleibt erlaubt.
        if (streckeId != v.StreckeId && !await Db.Strecken.AnyAsync(s => s.Id == streckeId && s.Offiziell))
            throw RenndatenFehler.Ungueltig("Strecke nicht gefunden oder nicht offiziell.");
        v.Name = name.Trim();
        v.StreckeId = streckeId;
        v.Von = von;
        v.Bis = bis;
    }

    private async Task<VeranstaltungDto> DtoAsync(Veranstaltung v)
    {
        var team = await Db.Teams.IgnoreQueryFilters().FirstAsync(t => t.Id == v.TeamId);
        var strecken = await StreckenNamenAsync([v.StreckeId]);
        var sessions = await Db.Sessions.Where(s => s.VeranstaltungId == v.Id)
            .OrderBy(s => s.Datum).ThenBy(s => s.Art)
            .Select(s => new SessionKurzDto(s.Id, s.Art, s.Name, s.Datum, s.FeldBestzeitMs,
                s.Fahrzeuge.Count(), s.Fahrzeuge.SelectMany(f => f.Runden).Count()))
            .ToListAsync();
        return new VeranstaltungDto(v.Id, v.Name, team.Id, team.Name, team.Farbe, v.StreckeId,
            strecken.GetValueOrDefault(v.StreckeId, ""), v.Von, v.Bis, sessions,
            await Rechte.DarfVeranstaltungBearbeitenAsync(v.Id),
            await Rechte.DarfVeranstaltungSetupsBearbeitenAsync(v.Id));
    }

    /// <summary>Streckennamen (auch gelöschter Strecken, damit alte Veranstaltungen lesbar bleiben).</summary>
    private async Task<Dictionary<Guid, string>> StreckenNamenAsync(IEnumerable<Guid> ids)
    {
        var liste = ids.Distinct().ToList();
        return await Db.Strecken.IgnoreQueryFilters().Where(s => liste.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Variante is { Length: > 0 } variante ? $"{s.Name} ({variante})" : s.Name);
    }

    // ------------------------------------------------------------ Sessions

    [HttpGet("{vId:guid}/sessions/{sId:guid}")]
    public async Task<ActionResult<SessionDetailDto>> SessionLesen(Guid orgId, Guid vId, Guid sId)
    {
        var s = await SessionAsync(orgId, vId, sId, RenndatenZugriff.Lesen);
        return await SessionDetailAsync(s);
    }

    [HttpPost("{vId:guid}/sessions")]
    public async Task<ActionResult<SessionDetailDto>> SessionAnlegen(Guid orgId, Guid vId, SessionSpeichernAnfrage a)
    {
        await VeranstaltungAsync(orgId, vId, RenndatenZugriff.Bearbeiten);
        // Teamrennen sind nie öffentlich (öffentlich nur im privaten Logbuch, Konzept Kap. 9)
        var s = new Session { VeranstaltungId = vId, Oeffentlich = false, SetupsOeffentlich = false };
        RenndatenDienst.SessionUebernehmen(s, a);
        Db.Sessions.Add(s);
        await Db.SaveChangesAsync();
        return Created($"/api/organisationen/{orgId}/veranstaltungen/{vId}/sessions/{s.Id}", await SessionDetailAsync(s));
    }

    [HttpPut("{vId:guid}/sessions/{sId:guid}")]
    public async Task<ActionResult<SessionDetailDto>> SessionAendern(Guid orgId, Guid vId, Guid sId, SessionSpeichernAnfrage a)
    {
        var s = await SessionAsync(orgId, vId, sId, RenndatenZugriff.Bearbeiten);
        RenndatenDienst.SessionUebernehmen(s, a);
        s.Oeffentlich = false;
        s.SetupsOeffentlich = false;
        await Db.SaveChangesAsync();
        return await SessionDetailAsync(s);
    }

    [HttpDelete("{vId:guid}/sessions/{sId:guid}")]
    public async Task<IActionResult> SessionLoeschen(Guid orgId, Guid vId, Guid sId)
    {
        var s = await SessionAsync(orgId, vId, sId, RenndatenZugriff.Bearbeiten);
        await Dienst.SessionLoeschenAsync(s.Id);
        await Db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<SessionDetailDto> SessionDetailAsync(Session s) =>
        await Dienst.SessionDetailAsync(s.Id,
            await Rechte.DarfVeranstaltungBearbeitenAsync(s.VeranstaltungId),
            await Rechte.DarfVeranstaltungSetupsBearbeitenAsync(s.VeranstaltungId));
}
