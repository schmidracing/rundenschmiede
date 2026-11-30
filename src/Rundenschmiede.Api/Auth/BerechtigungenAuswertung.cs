using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Domain;

namespace Rundenschmiede.Api.Auth;

/// <summary>
/// Rechte für die Auswertung (Konzept Kap. 3 und 7). Teil des zentralen Berechtigungsdienstes <see cref="Berechtigungen"/>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Bezug eines Vergleichs ist immer eine Veranstaltung, die man nach <see cref="DarfVeranstaltungSehenAsync"/> sehen darf.
///       Fahrer sehen also nur Veranstaltungen, in denen sie gefahren sind, und vergleichen sich dort mit allen Fahrern.</item>
/// <item>Beim Kart kommen die „gleichen Veranstaltungen“ anderer Teams derselben Organisation dazu
///       (<see cref="GleicheVeranstaltungenAndererTeamsAsync"/>). Nie über Organisationsgrenzen hinweg.</item>
/// <item>Persönliche Auswertungen (<see cref="MeineGefahrenenVeranstaltungenAsync"/>) lesen nur Teamrennen aus Organisationen,
///       in denen man (nicht gesperrt) Mitglied ist, und das eigene private Logbuch.</item>
/// </list>
/// </remarks>
public partial class Berechtigungen
{
    /// <summary>
    /// Ids der „gleichen Veranstaltung“ anderer Teams zur Team-Veranstaltung <paramref name="veranstaltungId"/>.
    /// Jedes Team führt eigene Veranstaltungs-Datensätze; gleich ist eine Veranstaltung, wenn sie
    /// <list type="bullet">
    /// <item>einem <b>anderen Team derselben Organisation</b> gehört (nie fremde Organisationen, nie privates Logbuch),</item>
    /// <item>auf <b>derselben Strecke</b> stattfindet (gleiche StreckeId, also auch gleiche Variante) und</item>
    /// <item>sich der Zeitraum <b>überschneidet</b> (Von &lt;= Bis des anderen und Bis &gt;= Von des anderen).</item>
    /// </list>
    /// Der Name zählt bewusst nicht (jedes Team benennt frei). Leer, wenn der Benutzer die Veranstaltung nicht sehen darf.
    /// Ob die Daten verwendet werden (nur Karts), entscheidet die Auswertung.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GleicheVeranstaltungenAndererTeamsAsync(Guid veranstaltungId)
    {
        if (!await DarfVeranstaltungSehenAsync(veranstaltungId)) return [];
        var v = await _db.Veranstaltungen.Where(x => x.Id == veranstaltungId && x.TeamId != null)
            .Select(x => new { x.TeamId, x.Team!.OrganisationId, x.StreckeId, x.Von, x.Bis })
            .FirstOrDefaultAsync();
        if (v is null || !await IstMitgliedAsync(v.OrganisationId)) return [];

        return await _db.Veranstaltungen
            .Where(w => w.TeamId != null && w.TeamId != v.TeamId && w.Team!.OrganisationId == v.OrganisationId
                        && w.StreckeId == v.StreckeId && w.Von <= v.Bis && w.Bis >= v.Von)
            .Select(w => w.Id)
            .ToListAsync();
    }

    /// <summary>
    /// Alle Veranstaltungen, die in meine persönliche Auswertung einfließen:
    /// <list type="bullet">
    /// <item>Teamrennen in Organisationen, in denen ich Mitglied bin (nicht gesperrt) und mindestens einen Stint gefahren bin,</item>
    /// <item>mein privates Logbuch (<see cref="Veranstaltung.BenutzerId"/> = ich), nur ohne <paramref name="organisationId"/>.</item>
    /// </list>
    /// Anonym: leer. Weiter filterbar.
    /// </summary>
    /// <param name="organisationId">Nur Teamrennen dieser Organisation (ohne Logbuch).</param>
    public async Task<IQueryable<Veranstaltung>> MeineGefahrenenVeranstaltungenAsync(Guid? organisationId = null)
    {
        if (BenutzerId is not { } ich) return _db.Veranstaltungen.Where(v => false);
        var orgs = (await MeineOrganisationIdsAsync()).Where(o => organisationId is null || o == organisationId).ToList();
        var mitLogbuch = organisationId is null;
        return _db.Veranstaltungen.Where(v =>
            (v.TeamId != null && orgs.Contains(v.Team!.OrganisationId)
                              && v.Sessions.Any(s => s.Fahrzeuge.Any(f => f.Stints.Any(st => st.FahrerBenutzerId == ich))))
            || (mitLogbuch && v.TeamId == null && v.BenutzerId == ich));
    }
}
