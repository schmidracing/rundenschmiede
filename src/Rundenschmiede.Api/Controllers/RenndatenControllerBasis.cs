using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Api.Renndaten;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Was mit einem Renndaten-Objekt geschehen soll (bestimmt die Rechteprüfung).</summary>
public enum RenndatenZugriff
{
    /// <summary>Sehen (Org-Admin, Teamleiter/Mechaniker des Teams, Fahrer der Veranstaltung).</summary>
    Lesen,
    /// <summary>Veranstaltung, Sessions, Runden, Stints ändern (Org-Admin, Teamleiter).</summary>
    Bearbeiten,
    /// <summary>Setups bei Stints ändern (Org-Admin, Teamleiter, Mechaniker).</summary>
    Setups
}

/// <summary>
/// Basis der Renndaten-Controller unter /api/organisationen/{orgId}/veranstaltungen. Lädt Veranstaltung, Session,
/// Session-Fahrzeug und Stint entlang der Route und prüft die Rechte über den Berechtigungsdienst:
/// nicht Mitglied, fremd oder nicht sichtbar = 404, sichtbar aber ohne Recht = 403.
/// Fehler werden als <see cref="RenndatenFehler"/> geworfen und vom Filter zu ProblemDetails.
/// </summary>
[RenndatenFehlerFilter]
public abstract class RenndatenControllerBasis(AppDbContext db, Berechtigungen rechte, RenndatenDienst dienst)
    : OrgControllerBasis(rechte)
{
    protected AppDbContext Db { get; } = db;
    protected RenndatenDienst Dienst { get; } = dienst;

    protected static RenndatenBesitzer Besitzer(Guid orgId) => RenndatenBesitzer.Organisation(orgId);

    /// <summary>Wirft 404, wenn der Benutzer kein Mitglied der (nicht gesperrten) Organisation ist.</summary>
    protected async Task MitgliedPruefenAsync(Guid orgId)
    {
        if (!await Rechte.IstMitgliedAsync(orgId)) throw RenndatenFehler.NichtGefunden("Organisation nicht gefunden.");
    }

    /// <summary>Team-Veranstaltung der Organisation, sichtbar für den Benutzer und mit dem nötigen Recht.</summary>
    protected async Task<Veranstaltung> VeranstaltungAsync(Guid orgId, Guid veranstaltungId, RenndatenZugriff zugriff)
    {
        await MitgliedPruefenAsync(orgId);
        var v = await Db.Veranstaltungen
            .FirstOrDefaultAsync(x => x.Id == veranstaltungId && x.TeamId != null && x.Team!.OrganisationId == orgId);
        if (v is null || !await Rechte.DarfVeranstaltungSehenAsync(veranstaltungId))
            throw RenndatenFehler.NichtGefunden("Veranstaltung nicht gefunden.");

        var erlaubt = zugriff switch
        {
            RenndatenZugriff.Bearbeiten => await Rechte.DarfVeranstaltungBearbeitenAsync(veranstaltungId),
            RenndatenZugriff.Setups => await Rechte.DarfVeranstaltungSetupsBearbeitenAsync(veranstaltungId),
            _ => true
        };
        if (!erlaubt)
            throw RenndatenFehler.Verboten(zugriff == RenndatenZugriff.Setups
                ? "Setups dürfen nur Teamleiter, Mechaniker und Org-Admins bearbeiten."
                : "Das dürfen nur Teamleiter des Teams und Org-Admins.");
        return v;
    }

    protected async Task<Session> SessionAsync(Guid orgId, Guid veranstaltungId, Guid sessionId, RenndatenZugriff zugriff)
    {
        await VeranstaltungAsync(orgId, veranstaltungId, zugriff);
        return await Db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.VeranstaltungId == veranstaltungId)
               ?? throw RenndatenFehler.NichtGefunden("Session nicht gefunden.");
    }

    protected async Task<SessionFahrzeug> SessionFahrzeugAsync(Guid orgId, Guid veranstaltungId, Guid sessionId, Guid sfId, RenndatenZugriff zugriff)
    {
        await SessionAsync(orgId, veranstaltungId, sessionId, zugriff);
        return await Db.SessionFahrzeuge.FirstOrDefaultAsync(x => x.Id == sfId && x.SessionId == sessionId)
               ?? throw RenndatenFehler.NichtGefunden("Fahrzeug in dieser Session nicht gefunden.");
    }

    protected async Task<Stint> StintAsync(Guid sessionFahrzeugId, Guid stintId) =>
        await Db.Stints.FirstOrDefaultAsync(st => st.Id == stintId && st.SessionFahrzeugId == sessionFahrzeugId)
        ?? throw RenndatenFehler.NichtGefunden("Stint nicht gefunden.");
}
