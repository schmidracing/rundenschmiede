using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Auth;

public class LoginTests
{
    [Fact]
    public async Task Login_mit_richtigem_Passwort_liefert_Benutzer_und_Cookie()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync("Org A");
        var team = await app.TeamAnlegenAsync(org, "Kart");
        await app.Benutzer("anna").OrgAdmin(org).Rolle(team, TeamRolle.Fahrer).AnlegenAsync();

        var client = app.CreateClient();
        var ich = await (await client.PostAsJsonAsync("/api/auth/login", new LoginAnfrage("ANNA@test.local", TestDaten.StandardPasswort)))
            .LesenAsync<AktuellerBenutzerDto>();

        Assert.Equal("anna", ich.Benutzername);
        Assert.Equal("anna@test.local", ich.Email);
        Assert.False(ich.IstPlattformAdmin);
        var o = Assert.Single(ich.Organisationen);
        Assert.Equal(new OrgKurzDto(org, "Org A", true), o);
        var r = Assert.Single(ich.TeamRollen);
        Assert.Equal(new TeamRolleDto(team, "Kart", org, TeamRolle.Fahrer), r);

        // Cookie gesetzt: /ich funktioniert
        var ich2 = await (await client.GetAsync("/api/auth/ich")).LesenAsync<AktuellerBenutzerDto>();
        Assert.Equal(ich.Id, ich2.Id);
    }

    [Fact]
    public async Task Login_mit_falschem_Passwort_oder_unbekannter_Email_liefert_401()
    {
        using var app = new TestApp();
        await app.Benutzer("anna").AnlegenAsync();
        var client = app.CreateClient();

        var falsch = await client.PostAsJsonAsync("/api/auth/login", new LoginAnfrage("anna@test.local", "Falsch1234"));
        Assert.Contains("falsch", await falsch.FehlerAsync(HttpStatusCode.Unauthorized));

        var unbekannt = await client.PostAsJsonAsync("/api/auth/login", new LoginAnfrage("nix@test.local", "Falsch1234"));
        Assert.Equal(HttpStatusCode.Unauthorized, unbekannt.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/ich")).StatusCode);
    }

    [Fact]
    public async Task Ich_ohne_Login_liefert_401()
    {
        using var app = new TestApp();
        var antwort = await app.CreateClient().GetAsync("/api/auth/ich");
        Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
    }

    [Fact]
    public async Task Logout_beendet_die_Sitzung()
    {
        using var app = new TestApp();
        var anna = await app.Benutzer("anna").EinloggenAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await anna.Client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anna.Client.GetAsync("/api/auth/ich")).StatusCode);
    }

    [Fact]
    public async Task Ich_zeigt_keine_gesperrten_Organisationen_und_nur_aktive_Rollen()
    {
        using var app = new TestApp();
        var offen = await app.OrganisationAnlegenAsync("Offen");
        var gesperrt = await app.OrganisationAnlegenAsync("Gesperrt", gesperrt: true);
        var teamOffen = await app.TeamAnlegenAsync(offen, "A");
        var teamGesperrt = await app.TeamAnlegenAsync(gesperrt, "B");
        var heute = TestDaten.Heute;
        var anna = await app.Benutzer("anna")
            .Rolle(teamOffen, TeamRolle.Mechaniker)
            .Rolle(teamOffen, TeamRolle.Fahrer, heute.AddYears(-2), heute.AddDays(-1)) // abgelaufen
            .Rolle(teamOffen, TeamRolle.Teamleiter, heute.AddDays(1))                  // erst ab morgen
            .Rolle(teamGesperrt, TeamRolle.Teamleiter)
            .EinloggenAsync();

        var ich = await (await anna.Client.GetAsync("/api/auth/ich")).LesenAsync<AktuellerBenutzerDto>();
        Assert.Equal(offen, Assert.Single(ich.Organisationen).Id);
        Assert.Equal(TeamRolle.Mechaniker, Assert.Single(ich.TeamRollen).Rolle);
    }

    [Fact]
    public async Task Plattform_Admin_wird_im_Ich_angezeigt()
    {
        using var app = new TestApp();
        var admin = await app.Benutzer("admin").PlattformAdmin().EinloggenAsync();
        var ich = await (await admin.Client.GetAsync("/api/auth/ich")).LesenAsync<AktuellerBenutzerDto>();
        Assert.True(ich.IstPlattformAdmin);
        Assert.Empty(ich.Organisationen);
    }

    [Fact]
    public async Task Offenes_Registrieren_gibt_es_nicht()
    {
        using var app = new TestApp();
        var antwort = await app.CreateClient().PostAsJsonAsync("/api/auth/register", new { email = "x@test.local", password = "Test1234!" });
        Assert.Equal(HttpStatusCode.NotFound, antwort.StatusCode);
    }
}
