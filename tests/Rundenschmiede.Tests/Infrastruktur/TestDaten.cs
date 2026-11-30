using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Tests.Infrastruktur;

/// <summary>Angelegtes Testkonto mit eigenem, eingeloggtem HttpClient (eigene Cookies).</summary>
public sealed record TestKonto(Guid Id, string Benutzername, string Email, string Passwort, HttpClient Client);

/// <summary>
/// Helfer zum Vorbereiten von Testdaten über die TestApp. Beispiel:
/// <code>
/// using var app = new TestApp();
/// var org  = await app.OrganisationAnlegenAsync("Org A");
/// var team = await app.TeamAnlegenAsync(org, "Kart");
/// var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
/// var tl   = await app.Benutzer("tl").Rolle(team, TeamRolle.Teamleiter).EinloggenAsync();
/// var alt  = await app.Benutzer("alt").Rolle(team, TeamRolle.Mechaniker, bis: Heute.AddDays(-1)).EinloggenAsync();
/// var antwort = await tl.Client.GetAsync($"/api/organisationen/{org}/teams");
/// </code>
/// <see cref="TestBenutzerBauer.Rolle"/> legt die Mitgliedschaft in der Organisation des Teams automatisch an.
/// </summary>
public static class TestDaten
{
    public const string StandardPasswort = "Test1234!";

    /// <summary>Heutiges Datum, wie es der Berechtigungsdienst verwendet (lokale Zeit).</summary>
    public static DateOnly Heute => DateOnly.FromDateTime(DateTime.Now);

    public static async Task<Guid> OrganisationAnlegenAsync(this TestApp app, string name = "Testorganisation", bool gesperrt = false)
    {
        var org = new Organisation { Name = name, Gesperrt = gesperrt };
        await app.MitDb(async db => { db.Organisationen.Add(org); await db.SaveChangesAsync(); });
        return org.Id;
    }

    public static async Task<Guid> TeamAnlegenAsync(this TestApp app, Guid organisationId, string name = "Testteam", string? farbe = null)
    {
        var team = new Team { OrganisationId = organisationId, Name = name, Farbe = farbe };
        await app.MitDb(async db => { db.Teams.Add(team); await db.SaveChangesAsync(); });
        return team.Id;
    }

    /// <summary>Startet den Bau eines Testkontos. E-Mail: {benutzername}@test.local, Passwort: <see cref="StandardPasswort"/>.</summary>
    public static TestBenutzerBauer Benutzer(this TestApp app, string benutzername) => new(app, benutzername);

    /// <summary>Loggt einen (neuen) Client mit E-Mail und Passwort ein.</summary>
    public static async Task<HttpClient> EingeloggterClientAsync(this TestApp app, string email, string passwort = StandardPasswort)
    {
        var client = app.CreateClient();
        var antwort = await client.PostAsJsonAsync("/api/auth/login", new LoginAnfrage(email, passwort));
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        return client;
    }

    /// <summary>Prüft den Statuscode und liest den JSON-Inhalt.</summary>
    public static async Task<T> LesenAsync<T>(this HttpResponseMessage antwort, HttpStatusCode erwartet = HttpStatusCode.OK)
    {
        var text = await antwort.Content.ReadAsStringAsync();
        Assert.True(antwort.StatusCode == erwartet, $"Erwartet {(int)erwartet}, war {(int)antwort.StatusCode}: {text}");
        return (await antwort.Content.ReadFromJsonAsync<T>())!;
    }

    /// <summary>Prüft den Statuscode und gibt die deutsche Fehlermeldung (ProblemDetails.Detail) zurück.</summary>
    public static async Task<string> FehlerAsync(this HttpResponseMessage antwort, HttpStatusCode erwartet)
    {
        var text = await antwort.Content.ReadAsStringAsync();
        Assert.True(antwort.StatusCode == erwartet, $"Erwartet {(int)erwartet}, war {(int)antwort.StatusCode}: {text}");
        var pd = System.Text.Json.JsonDocument.Parse(text).RootElement;
        return pd.TryGetProperty("detail", out var d) ? d.GetString() ?? "" : "";
    }
}

/// <summary>Fluent-Bauer für ein Testkonto mit Organisationen und Team-Rollen.</summary>
public class TestBenutzerBauer(TestApp app, string benutzername)
{
    private bool _plattformAdmin;
    private string _passwort = TestDaten.StandardPasswort;
    private string _email = $"{benutzername}@test.local";
    private readonly Dictionary<Guid, bool> _orgs = new();
    private readonly List<(Guid TeamId, TeamRolle Rolle, DateOnly Von, DateOnly? Bis)> _rollen = [];

    public TestBenutzerBauer PlattformAdmin() { _plattformAdmin = true; return this; }
    public TestBenutzerBauer MitPasswort(string passwort) { _passwort = passwort; return this; }
    public TestBenutzerBauer MitEmail(string email) { _email = email; return this; }

    /// <summary>Mitglied der Organisation (optional als Org-Admin).</summary>
    public TestBenutzerBauer Mitglied(Guid organisationId, bool orgAdmin = false)
    {
        _orgs[organisationId] = orgAdmin || _orgs.GetValueOrDefault(organisationId);
        return this;
    }

    public TestBenutzerBauer OrgAdmin(Guid organisationId) => Mitglied(organisationId, orgAdmin: true);

    /// <summary>Team-Rolle. Von: Standard vor einem Jahr. Bis: Standard offen. Mitgliedschaft in der Org kommt automatisch.</summary>
    public TestBenutzerBauer Rolle(Guid teamId, TeamRolle rolle, DateOnly? von = null, DateOnly? bis = null)
    {
        _rollen.Add((teamId, rolle, von ?? TestDaten.Heute.AddYears(-1), bis));
        return this;
    }

    /// <summary>Legt das Konto samt Mitgliedschaften und Rollen in der Datenbank an (ohne Login).</summary>
    public async Task<Guid> AnlegenAsync()
    {
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Benutzer>>();
        var db = scope.ServiceProvider.GetRequiredService<Rundenschmiede.Api.Data.AppDbContext>();

        var user = new Benutzer { UserName = benutzername, Email = _email, EmailConfirmed = true, IstPlattformAdmin = _plattformAdmin };
        var ergebnis = await users.CreateAsync(user, _passwort);
        Assert.True(ergebnis.Succeeded, string.Join(" ", ergebnis.Errors.Select(e => e.Description)));

        foreach (var (teamId, _, _, _) in _rollen)
        {
            var org = await db.Teams.Where(t => t.Id == teamId).Select(t => t.OrganisationId).SingleAsync();
            if (!_orgs.ContainsKey(org)) _orgs[org] = false;
        }
        foreach (var (org, admin) in _orgs)
            db.OrgMitgliedschaften.Add(new OrgMitgliedschaft { BenutzerId = user.Id, OrganisationId = org, IstOrgAdmin = admin });
        foreach (var (teamId, rolle, von, bis) in _rollen)
            db.TeamMitglieder.Add(new TeamMitglied { TeamId = teamId, BenutzerId = user.Id, Rolle = rolle, Von = von, Bis = bis });
        await db.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>Legt das Konto an und liefert einen eingeloggten Client.</summary>
    public async Task<TestKonto> EinloggenAsync()
    {
        var id = await AnlegenAsync();
        var client = await app.EingeloggterClientAsync(_email, _passwort);
        return new TestKonto(id, benutzername, _email, _passwort, client);
    }
}
