using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Betrieb;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>
/// Einladung ansehen und annehmen (anonym). Konten gibt es nur per Einladung, kein offenes Registrieren.
/// Vertrag: Shared/Dtos/AuthDtos.cs.
/// </summary>
[Route("api/einladungen")]
[AllowAnonymous]
public class EinladungenController(
    AppDbContext db,
    UserManager<Benutzer> users,
    SignInManager<Benutzer> signIn,
    Berechtigungen rechte,
    TimeProvider zeit) : ApiControllerBasis
{
    private const string Ungueltig_ = "Die Einladung ist ungültig, abgelaufen oder wurde schon verwendet.";

    [HttpGet("{token}")]
    public async Task<ActionResult<EinladungInfoDto>> Info(string token)
    {
        if (await OffeneEinladungAsync(token) is not { } e) return NichtGefunden(Ungueltig_);
        var kontoExistiert = await users.FindByEmailAsync(e.Einladung.Email) is not null;
        return new EinladungInfoDto(e.Einladung.Email, e.Organisation.Name, kontoExistiert);
    }

    [HttpPost("annehmen")]
    [EnableRateLimiting(AnmeldeLimit.Richtlinie)]
    public async Task<ActionResult<AktuellerBenutzerDto>> Annehmen(EinladungAnnehmenAnfrage anfrage)
    {
        if (await OffeneEinladungAsync(anfrage.Token) is not { } offen) return Ungueltig(Ungueltig_);
        var einladung = offen.Einladung;

        await using var tx = await db.Database.BeginTransactionAsync();

        var user = await users.FindByEmailAsync(einladung.Email);
        if (user is not null)
        {
            // Bestehendes Konto: nur Passwort bestätigen
            if (!await users.CheckPasswordAsync(user, anfrage.Passwort ?? ""))
                return Ungueltig("Das Passwort ist falsch.");
        }
        else
        {
            var name = anfrage.Benutzername?.Trim();
            if (string.IsNullOrEmpty(name))
                return Ungueltig("Bitte einen Benutzernamen angeben.");
            if (await users.FindByNameAsync(name) is not null) // Identity normalisiert: Prüfung ohne Groß-/Kleinschreibung
                return Ungueltig($"Der Benutzername „{name}“ ist bereits vergeben.");

            user = new Benutzer { UserName = name, Email = einladung.Email, EmailConfirmed = true };
            var ergebnis = await users.CreateAsync(user, anfrage.Passwort ?? "");
            if (!ergebnis.Succeeded) return IdentityFehler(ergebnis);
        }

        // Mitgliedschaft in der Organisation
        var mitgliedschaft = await db.OrgMitgliedschaften
            .FirstOrDefaultAsync(m => m.BenutzerId == user.Id && m.OrganisationId == einladung.OrganisationId);
        if (mitgliedschaft is null)
            db.OrgMitgliedschaften.Add(new OrgMitgliedschaft
            {
                BenutzerId = user.Id, OrganisationId = einladung.OrganisationId, IstOrgAdmin = einladung.IstOrgAdmin,
            });
        else if (einladung.IstOrgAdmin && !mitgliedschaft.IstOrgAdmin)
            mitgliedschaft.IstOrgAdmin = true;

        // Optional: Team-Rolle ab heute (nur wenn das Team noch existiert und die Rolle nicht schon gilt)
        var heute = rechte.Heute;
        if (einladung is { TeamId: { } teamId, Rolle: { } rolle }
            && await db.Teams.AnyAsync(t => t.Id == teamId && t.OrganisationId == einladung.OrganisationId)
            && !await db.TeamMitglieder.AnyAsync(t => t.TeamId == teamId && t.BenutzerId == user.Id && t.Rolle == rolle
                                                      && t.Von <= heute && (t.Bis == null || t.Bis >= heute)))
        {
            db.TeamMitglieder.Add(new TeamMitglied { TeamId = teamId, BenutzerId = user.Id, Rolle = rolle, Von = heute });
        }

        einladung.AngenommenAm = zeit.GetUtcNow().UtcDateTime;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Gleichzeitig schon angenommen oder widerrufen
            return Ungueltig(Ungueltig_);
        }
        await tx.CommitAsync();

        await signIn.SignInAsync(user, isPersistent: true);
        return (await BenutzerInfo.LadenAsync(db, user.Id, heute))!;
    }

    private async Task<(Einladung Einladung, Organisation Organisation)?> OffeneEinladungAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var jetzt = zeit.GetUtcNow().UtcDateTime;
        var e = await db.Einladungen.FirstOrDefaultAsync(x => x.Token == token);
        if (e is null || EinladungsHelfer.Status(e, jetzt) != EinladungStatus.Offen) return null;
        var org = await db.Organisationen.FirstOrDefaultAsync(o => o.Id == e.OrganisationId && !o.Gesperrt);
        return org is null ? null : (e, org);
    }
}
