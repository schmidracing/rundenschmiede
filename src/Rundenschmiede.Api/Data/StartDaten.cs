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
/// <item>Offizielle Strecken in Österreich (<see cref="OffizielleStrecken"/>), wenn es noch keine offiziellen
///       Strecken gibt (auch in Production).</item>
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
        await OffizielleStreckenAsync(db, log);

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

    /// <summary>
    /// Start-Seed offizieller Strecken. Nur gesicherte Angaben: Länge und Variante bleiben leer, wenn sie nicht
    /// eindeutig feststehen (der Plattform-Admin ergänzt sie unter /api/admin/strecken).
    /// </summary>
    public static IReadOnlyList<(string Name, string Ort, string? Variante, int? LaengeMeter)> OffizielleStrecken { get; } =
    [
        ("Wachauring", "Melk", null, null),
        ("Red Bull Ring", "Spielberg", "Grand Prix", 4318),
        ("Salzburgring", "Plainfeld", null, null),
    ];

    /// <summary>
    /// Legt die <see cref="OffizielleStrecken"/> an, wenn es noch gar keine offiziellen Strecken gibt
    /// (auch keine gelöschten, damit vom Admin gelöschte Strecken nicht zurückkommen).
    /// </summary>
    /// <returns>Anzahl angelegter Strecken.</returns>
    public static async Task<int> OffizielleStreckenAsync(AppDbContext db, ILogger? log = null)
    {
        if (await db.Strecken.IgnoreQueryFilters().AnyAsync(s => s.Offiziell)) return 0;
        foreach (var (name, ort, variante, laenge) in OffizielleStrecken)
            db.Strecken.Add(new Strecke { Name = name, Ort = ort, Variante = variante, LaengeMeter = laenge, Offiziell = true });
        await db.SaveChangesAsync();
        log?.LogInformation("{Anzahl} offizielle Strecken angelegt", OffizielleStrecken.Count);
        return OffizielleStrecken.Count;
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
