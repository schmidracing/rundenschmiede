using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auswertung;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Renndaten;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>
/// Persönliche Auswertung des eingeloggten Fahrers über alle Organisationen und das private Logbuch:
/// meine Veranstaltungen, Streckenübersicht, Saison-Fortschritt. Vertrag: Shared/Dtos/AuswertungDtos.cs.
/// Quelle: <see cref="Berechtigungen.MeineGefahrenenVeranstaltungenAsync"/>.
/// </summary>
[Authorize]
[RenndatenFehlerFilter]
[Route("api/ich")]
public class MeineAuswertungController(AppDbContext db, Berechtigungen rechte, AuswertungDienst dienst) : ApiControllerBasis
{
    private Guid Ich => rechte.BenutzerId!.Value;

    [HttpGet("veranstaltungen")]
    public async Task<ActionResult<List<MeineVeranstaltungDto>>> Veranstaltungen([FromQuery] Guid? orgId)
    {
        if (orgId is { } o && !await rechte.IstMitgliedAsync(o)) throw RenndatenFehler.NichtGefunden("Organisation nicht gefunden.");
        var daten = await LadenAsync(await rechte.MeineGefahrenenVeranstaltungenAsync(orgId), null, null);
        var orgIds = daten.Veranstaltungen.Select(v => v.OrganisationId).OfType<Guid>().Distinct().ToList();
        var orgNamen = await db.Organisationen.Where(x => orgIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
        return dienst.MeineVeranstaltungen(daten, Ich, orgNamen);
    }

    [HttpGet("strecken")]
    public async Task<ActionResult<List<MeineStreckeDto>>> Strecken([FromQuery] int? jahr, [FromQuery] DateOnly? von, [FromQuery] DateOnly? bis)
    {
        (von, bis) = Zeitraum(jahr, von, bis);
        var daten = await LadenAsync(await rechte.MeineGefahrenenVeranstaltungenAsync(), von, bis);
        return dienst.MeineStrecken(daten, Ich, von, bis);
    }

    [HttpGet("fortschritt")]
    public async Task<ActionResult<List<FortschrittReiheDto>>> Fortschritt([FromQuery] Guid? streckeId, [FromQuery] int? jahr,
        [FromQuery] DateOnly? von, [FromQuery] DateOnly? bis, [FromQuery] FortschrittJe je = FortschrittJe.Veranstaltung,
        [FromQuery] double? ausreisserProzent = null, [FromQuery] int? fensterMs = null)
    {
        if (!Enum.IsDefined(je)) throw RenndatenFehler.Ungueltig("je muss Veranstaltung oder Session sein.");
        var optionen = AuswertungDienst.Optionen(ausreisserProzent, fensterMs);
        (von, bis) = Zeitraum(jahr, von, bis);
        var abfrage = await rechte.MeineGefahrenenVeranstaltungenAsync();
        if (streckeId is { } s) abfrage = abfrage.Where(v => v.StreckeId == s);
        var daten = await LadenAsync(abfrage, von, bis);
        return dienst.Fortschritt(daten, Ich, streckeId, von, bis, je, optionen);
    }

    /// <summary>Lädt die Veranstaltungen, deren Zeitraum sich mit von..bis überschneidet (genau filtert der Dienst nach Session-Datum).</summary>
    private async Task<AuswertungsDaten> LadenAsync(IQueryable<Domain.Veranstaltung> abfrage, DateOnly? von, DateOnly? bis)
    {
        if (von is { } a) abfrage = abfrage.Where(v => v.Bis >= a.AddDays(-1));
        if (bis is { } b) abfrage = abfrage.Where(v => v.Von <= b.AddDays(1));
        return await dienst.LadenAsync(await abfrage.Select(v => v.Id).ToListAsync());
    }

    private static (DateOnly? Von, DateOnly? Bis) Zeitraum(int? jahr, DateOnly? von, DateOnly? bis)
    {
        if (jahr is { } j)
        {
            if (j is < 1900 or > 9999) throw RenndatenFehler.Ungueltig("Ungültiges Jahr.");
            return (new DateOnly(j, 1, 1), new DateOnly(j, 12, 31));
        }
        if (von is { } a && bis is { } b && b < a) throw RenndatenFehler.Ungueltig("„Bis“ darf nicht vor „Von“ liegen.");
        return (von, bis);
    }
}
