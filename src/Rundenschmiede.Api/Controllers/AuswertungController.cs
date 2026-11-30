using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auswertung;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Renndaten;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>
/// Auswertung einer Team-Veranstaltung: Vergleichskandidaten, Rangliste, Vergleich mit Rundenverlauf, Stint-Vergleich.
/// Vertrag und Vergleichsregeln: Shared/Dtos/AuswertungDtos.cs. Rechte: Bezugs-Veranstaltung über
/// <see cref="RenndatenControllerBasis.VeranstaltungAsync"/> (nicht sichtbar = 404), gleiche Veranstaltungen anderer Teams
/// über <see cref="Berechtigungen.GleicheVeranstaltungenAndererTeamsAsync"/>.
/// </summary>
[Route("api/organisationen/{orgId:guid}/auswertung")]
public class AuswertungController(AppDbContext db, Berechtigungen rechte, RenndatenDienst renndaten, AuswertungDienst auswertung)
    : RenndatenControllerBasis(db, rechte, renndaten)
{
    [HttpGet("veranstaltungen/{vId:guid}/kandidaten")]
    public async Task<ActionResult<VergleichsKandidatenDto>> Kandidaten(Guid orgId, Guid vId, [FromQuery] Guid? sessionId,
        [FromQuery] bool andereTeams = true)
    {
        var raum = await RaumAsync(orgId, vId, sessionId, andereTeams);
        return auswertung.Kandidaten(raum);
    }

    [HttpGet("veranstaltungen/{vId:guid}/rangliste")]
    public async Task<ActionResult<RanglisteDto>> Rangliste(Guid orgId, Guid vId, [FromQuery] AuswertungArt art = AuswertungArt.Fahrer,
        [FromQuery] Guid? sessionId = null, [FromQuery] Guid? fahrzeugId = null, [FromQuery] bool andereTeams = false,
        [FromQuery] double? ausreisserProzent = null, [FromQuery] int? fensterMs = null)
    {
        var optionen = AuswertungDienst.Optionen(ausreisserProzent, fensterMs);
        var raum = await RaumAsync(orgId, vId, sessionId, andereTeams);
        return auswertung.Vergleichen(raum, art, null, fahrzeugId, optionen).Rangliste;
    }

    [HttpPost("veranstaltungen/{vId:guid}/vergleich")]
    public async Task<ActionResult<VergleichDto>> Vergleich(Guid orgId, Guid vId, VergleichAnfrage a)
    {
        var optionen = AuswertungDienst.Optionen(a.AusreisserProzent, a.FensterMs);
        var raum = await RaumAsync(orgId, vId, a.SessionId, andereTeams: true);
        return auswertung.Vergleichen(raum, a.Art, a.Ids ?? [], a.FahrzeugId, optionen);
    }

    /// <summary>Stints müssen in Team-Veranstaltungen der Organisation liegen, die der Benutzer sehen darf (sonst 404).</summary>
    [HttpPost("stint-vergleich")]
    public async Task<ActionResult<StintVergleichDto>> StintVergleich(Guid orgId, StintVergleichAnfrage a)
    {
        await MitgliedPruefenAsync(orgId);
        var optionen = AuswertungDienst.Optionen(a.AusreisserProzent, a.FensterMs);
        var ids = (a.StintIds ?? []).Distinct().ToList();
        if (ids.Count < 2) throw RenndatenFehler.Ungueltig("Bitte mindestens zwei Stints auswählen.");
        if (ids.Count > AuswertungDienst.MaxStints) throw RenndatenFehler.Ungueltig($"Höchstens {AuswertungDienst.MaxStints} Stints vergleichen.");

        var zuordnung = await (
                from st in Db.Stints
                join sf in Db.SessionFahrzeuge on st.SessionFahrzeugId equals sf.Id
                join s in Db.Sessions on sf.SessionId equals s.Id
                where ids.Contains(st.Id)
                select new { st.Id, s.VeranstaltungId })
            .ToListAsync();
        var vIds = zuordnung.Select(z => z.VeranstaltungId).Distinct().ToList();
        var sichtbar = await (await Rechte.SichtbareVeranstaltungenAsync(orgId)).CountAsync(v => vIds.Contains(v.Id));
        if (zuordnung.Count != ids.Count || sichtbar != vIds.Count)
            throw RenndatenFehler.NichtGefunden("Mindestens ein Stint wurde nicht gefunden.");

        var daten = await auswertung.LadenAsync(vIds);
        return await auswertung.StintVergleichAsync(daten, ids, a.AlleFelder, optionen);
    }

    private async Task<Vergleichsraum> RaumAsync(Guid orgId, Guid vId, Guid? sessionId, bool andereTeams)
    {
        await VeranstaltungAsync(orgId, vId, RenndatenZugriff.Lesen);
        var gleiche = andereTeams ? await Rechte.GleicheVeranstaltungenAndererTeamsAsync(vId) : [];
        return await auswertung.VergleichsraumAsync(vId, sessionId, gleiche, Ich);
    }
}
