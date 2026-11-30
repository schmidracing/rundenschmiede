using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;

namespace Rundenschmiede.Api.Data;

/// <summary>
/// Startdaten beim Hochfahren (nicht in der Testumgebung):
/// <list type="bullet">
/// <item>Erster Plattform-Admin, wenn es noch keinen gibt und Seed:AdminEmail, Seed:AdminBenutzername,
///       Seed:AdminPasswort konfiguriert sind.</item>
/// <item>Nur Development: Demo-Organisation „Schmid Racing“ mit dem Admin als Org-Admin und einem Team,
///       wenn es noch gar keine Organisation gibt.</item>
/// </list>
/// </summary>
public static class StartDaten
{
    public static async Task AusfuehrenAsync(IServiceProvider services, IConfiguration config, IHostEnvironment umgebung)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var users = sp.GetRequiredService<UserManager<Benutzer>>();
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(StartDaten));

        var admin = await PlattformAdminAsync(db, users, config, log);

        if (umgebung.IsDevelopment() && admin is not null && !await db.Organisationen.IgnoreQueryFilters().AnyAsync())
        {
            var org = new Organisation { Name = "Schmid Racing" };
            db.Organisationen.Add(org);
            db.OrgMitgliedschaften.Add(new OrgMitgliedschaft { OrganisationId = org.Id, BenutzerId = admin.Id, IstOrgAdmin = true });
            var team = new Team { OrganisationId = org.Id, Name = "Schmid Racing Kart", Farbe = "#E53935" };
            db.Teams.Add(team);
            db.TeamMitglieder.Add(new TeamMitglied
            {
                TeamId = team.Id, BenutzerId = admin.Id, Rolle = TeamRolle.Teamleiter,
                Von = DateOnly.FromDateTime(DateTime.Today),
            });
            await db.SaveChangesAsync();
            log.LogInformation("Demo-Organisation {Name} angelegt", org.Name);
        }
    }

    private static async Task<Benutzer?> PlattformAdminAsync(AppDbContext db, UserManager<Benutzer> users,
        IConfiguration config, ILogger log)
    {
        var vorhanden = await db.Users.FirstOrDefaultAsync(u => u.IstPlattformAdmin);
        if (vorhanden is not null) return vorhanden;

        var email = config["Seed:AdminEmail"];
        var name = config["Seed:AdminBenutzername"];
        var passwort = config["Seed:AdminPasswort"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(passwort))
            return null;

        // Gibt es das Konto schon (ohne Admin-Flag), wird es zum Plattform-Admin gemacht
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new Benutzer { UserName = name, Email = email, EmailConfirmed = true, IstPlattformAdmin = true };
            var ergebnis = await users.CreateAsync(user, passwort);
            if (!ergebnis.Succeeded)
            {
                log.LogError("Plattform-Admin konnte nicht angelegt werden: {Fehler}",
                    string.Join(" ", ergebnis.Errors.Select(e => e.Description)));
                return null;
            }
        }
        else
        {
            user.IstPlattformAdmin = true;
            await users.UpdateAsync(user);
        }
        log.LogInformation("Plattform-Admin {Email} angelegt", email);
        return user;
    }
}
