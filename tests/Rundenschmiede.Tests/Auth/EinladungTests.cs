using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Auth;

public class EinladungTests
{
    private static string TokenAus(string link) => link["/einladung/".Length..];

    private static async Task<(TestApp App, Guid Org, Guid Team, TestKonto Chef)> AufbauAsync()
    {
        var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync("Schmid Racing");
        var team = await app.TeamAnlegenAsync(org, "Kart");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        return (app, org, team, chef);
    }

    private static async Task<EinladungDto> EinladenAsync(TestKonto chef, Guid org, string email, bool admin = false,
        Guid? team = null, TeamRolle? rolle = null) =>
        await (await chef.Client.PostAsJsonAsync($"/api/organisationen/{org}/einladungen",
            new EinladungAnlegenAnfrage(email, admin, team, rolle))).LesenAsync<EinladungDto>(HttpStatusCode.Created);

    [Fact]
    public async Task Einladung_mit_neuem_Konto_annehmen_legt_Konto_an_und_loggt_ein()
    {
        var (app, org, team, chef) = await AufbauAsync();
        using var _ = app;
        var einladung = await EinladenAsync(chef, org, "neu@test.local", team: team, rolle: TeamRolle.Fahrer);
        Assert.Equal(EinladungStatus.Offen, einladung.Status);
        Assert.StartsWith("/einladung/", einladung.Link);
        var token = TokenAus(einladung.Link!);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token); // 32 Byte, URL-sicher

        var gast = app.CreateClient();
        var info = await (await gast.GetAsync($"/api/einladungen/{token}")).LesenAsync<EinladungInfoDto>();
        Assert.Equal(new EinladungInfoDto("neu@test.local", "Schmid Racing", false), info);

        var ich = await (await gast.PostAsJsonAsync("/api/einladungen/annehmen",
            new EinladungAnnehmenAnfrage(token, "Neuling", "Geheim123"))).LesenAsync<AktuellerBenutzerDto>();
        Assert.Equal("Neuling", ich.Benutzername);
        Assert.Equal("neu@test.local", ich.Email);
        Assert.Equal(new OrgKurzDto(org, "Schmid Racing", false), Assert.Single(ich.Organisationen));
        Assert.Equal(TeamRolle.Fahrer, Assert.Single(ich.TeamRollen).Rolle);

        // eingeloggt
        Assert.Equal(HttpStatusCode.OK, (await gast.GetAsync("/api/auth/ich")).StatusCode);
        // und mit dem neuen Passwort kann man sich einloggen
        await app.EingeloggterClientAsync("neu@test.local", "Geheim123");

        // Status in der Liste: angenommen, kein Link mehr
        var liste = await (await chef.Client.GetAsync($"/api/organisationen/{org}/einladungen")).LesenAsync<List<EinladungDto>>();
        var e = Assert.Single(liste);
        Assert.Equal(EinladungStatus.Angenommen, e.Status);
        Assert.Null(e.Link);
        Assert.NotNull(e.AngenommenAm);
    }

    [Fact]
    public async Task Einladung_mit_bestehendem_Konto_braucht_Passwort_und_ergaenzt_Mitgliedschaft()
    {
        var (app, org, team, chef) = await AufbauAsync();
        using var _ = app;
        var andereOrg = await app.OrganisationAnlegenAsync("Andere");
        var bert = await app.Benutzer("bert").Mitglied(andereOrg).AnlegenAsync();

        var einladung = await EinladenAsync(chef, org, "BERT@test.local", admin: true, team: team, rolle: TeamRolle.Mechaniker);
        var token = TokenAus(einladung.Link!);
        var gast = app.CreateClient();

        var info = await (await gast.GetAsync($"/api/einladungen/{token}")).LesenAsync<EinladungInfoDto>();
        Assert.True(info.KontoExistiert);

        var falsch = await gast.PostAsJsonAsync("/api/einladungen/annehmen", new EinladungAnnehmenAnfrage(token, null, "Falsch999"));
        Assert.Contains("Passwort", await falsch.FehlerAsync(HttpStatusCode.BadRequest));

        var ich = await (await gast.PostAsJsonAsync("/api/einladungen/annehmen",
            new EinladungAnnehmenAnfrage(token, "wirdIgnoriert", TestDaten.StandardPasswort))).LesenAsync<AktuellerBenutzerDto>();
        Assert.Equal(bert, ich.Id);
        Assert.Equal("bert", ich.Benutzername);
        Assert.Equal(2, ich.Organisationen.Count);
        Assert.True(ich.Organisationen.Single(o => o.Id == org).IstOrgAdmin);
        Assert.Equal(new TeamRolleDto(team, "Kart", org, TeamRolle.Mechaniker), Assert.Single(ich.TeamRollen));
    }

    [Fact]
    public async Task Abgelaufene_Einladung_wird_abgelehnt()
    {
        var (app, org, _, chef) = await AufbauAsync();
        using var __ = app;
        var einladung = await EinladenAsync(chef, org, "spaet@test.local");
        Assert.True(einladung.Ablauf > DateTime.UtcNow.AddDays(13.9) && einladung.Ablauf < DateTime.UtcNow.AddDays(14.1));
        await app.MitDb(async db =>
        {
            var e = await db.Einladungen.SingleAsync(x => x.Id == einladung.Id);
            e.Ablauf = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        });
        var token = TokenAus(einladung.Link!);
        var gast = app.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await gast.GetAsync($"/api/einladungen/{token}")).StatusCode);
        var antwort = await gast.PostAsJsonAsync("/api/einladungen/annehmen", new EinladungAnnehmenAnfrage(token, "spaet", "Geheim123"));
        Assert.Contains("abgelaufen", await antwort.FehlerAsync(HttpStatusCode.BadRequest));

        var liste = await (await chef.Client.GetAsync($"/api/organisationen/{org}/einladungen")).LesenAsync<List<EinladungDto>>();
        Assert.Equal(EinladungStatus.Abgelaufen, Assert.Single(liste).Status);
    }

    [Fact]
    public async Task Einladung_ist_nur_einmal_verwendbar()
    {
        var (app, org, _, chef) = await AufbauAsync();
        using var __ = app;
        var token = TokenAus((await EinladenAsync(chef, org, "einmal@test.local")).Link!);
        var gast = app.CreateClient();

        var erste = await gast.PostAsJsonAsync("/api/einladungen/annehmen", new EinladungAnnehmenAnfrage(token, "einmal", "Geheim123"));
        Assert.Equal(HttpStatusCode.OK, erste.StatusCode);

        var zweite = await app.CreateClient().PostAsJsonAsync("/api/einladungen/annehmen", new EinladungAnnehmenAnfrage(token, "nochmal", "Geheim123"));
        Assert.Equal(HttpStatusCode.BadRequest, zweite.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await gast.GetAsync($"/api/einladungen/{token}")).StatusCode);
    }

    [Fact]
    public async Task Vergebener_Benutzername_wird_ohne_Gross_Kleinschreibung_erkannt()
    {
        var (app, org, _, chef) = await AufbauAsync();
        using var __ = app;
        await app.Benutzer("Anna").AnlegenAsync();
        var token = TokenAus((await EinladenAsync(chef, org, "anna2@test.local")).Link!);

        var antwort = await app.CreateClient().PostAsJsonAsync("/api/einladungen/annehmen",
            new EinladungAnnehmenAnfrage(token, "aNNA", "Geheim123"));
        Assert.Contains("bereits vergeben", await antwort.FehlerAsync(HttpStatusCode.BadRequest));

        // Einladung ist danach noch offen
        Assert.Equal(HttpStatusCode.OK, (await app.CreateClient().GetAsync($"/api/einladungen/{token}")).StatusCode);
    }

    [Fact]
    public async Task Zu_schwaches_Passwort_und_fehlender_Benutzername_liefern_deutsche_Fehler()
    {
        var (app, org, _, chef) = await AufbauAsync();
        using var __ = app;
        var token = TokenAus((await EinladenAsync(chef, org, "schwach@test.local")).Link!);
        var gast = app.CreateClient();

        var kurz = await gast.PostAsJsonAsync("/api/einladungen/annehmen", new EinladungAnnehmenAnfrage(token, "schwach", "kurz"));
        Assert.Contains("mindestens 8 Zeichen", await kurz.FehlerAsync(HttpStatusCode.BadRequest));

        var ohneName = await gast.PostAsJsonAsync("/api/einladungen/annehmen", new EinladungAnnehmenAnfrage(token, " ", "Geheim123"));
        Assert.Contains("Benutzernamen", await ohneName.FehlerAsync(HttpStatusCode.BadRequest));

        await app.MitDb(async db => Assert.False(await db.Users.AnyAsync(u => u.Email == "schwach@test.local")));
    }

    [Fact]
    public async Task Unbekanntes_widerrufenes_oder_gesperrtes_Token_wird_abgelehnt()
    {
        var (app, org, _, chef) = await AufbauAsync();
        using var __ = app;
        var gast = app.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await gast.GetAsync("/api/einladungen/gibtsnicht")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await gast.PostAsJsonAsync("/api/einladungen/annehmen", new EinladungAnnehmenAnfrage("gibtsnicht", "x", "Geheim123"))).StatusCode);

        // widerrufen
        var e = await EinladenAsync(chef, org, "weg@test.local");
        Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"/api/organisationen/{org}/einladungen/{e.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await gast.GetAsync($"/api/einladungen/{TokenAus(e.Link!)}")).StatusCode);

        // Organisation gesperrt
        var e2 = await EinladenAsync(chef, org, "gesperrt@test.local");
        await app.MitDb(async db => { (await db.Organisationen.SingleAsync(o => o.Id == org)).Gesperrt = true; await db.SaveChangesAsync(); });
        Assert.Equal(HttpStatusCode.NotFound, (await gast.GetAsync($"/api/einladungen/{TokenAus(e2.Link!)}")).StatusCode);
    }

    [Fact]
    public async Task Einladung_anlegen_prueft_Eingaben_und_Rechte()
    {
        var (app, org, team, chef) = await AufbauAsync();
        using var __ = app;
        var fremdeOrg = await app.OrganisationAnlegenAsync("Fremd");
        var fremdesTeam = await app.TeamAnlegenAsync(fremdeOrg);
        var url = $"/api/organisationen/{org}/einladungen";

        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync(url, new EinladungAnlegenAnfrage("keine-mail", false, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync(url, new EinladungAnlegenAnfrage("a@test.local", false, team, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync(url, new EinladungAnlegenAnfrage("a@test.local", false, fremdesTeam, TeamRolle.Fahrer))).StatusCode);

        var fahrer = await app.Benutzer("fahrer").Rolle(team, TeamRolle.Fahrer).EinloggenAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await fahrer.Client.PostAsJsonAsync(url, new EinladungAnlegenAnfrage("a@test.local", false, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fahrer.Client.GetAsync(url)).StatusCode);
    }
}
