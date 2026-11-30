using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Organisationen;

public class OrganisationVerwaltungTests
{
    [Fact]
    public async Task Organisationen_sehen_sich_gegenseitig_nicht()
    {
        using var app = new TestApp();
        var orgA = await app.OrganisationAnlegenAsync("A");
        var orgB = await app.OrganisationAnlegenAsync("B");
        var teamB = await app.TeamAnlegenAsync(orgB);
        var chefA = await app.Benutzer("chefA").OrgAdmin(orgA).EinloggenAsync();
        var annaB = await app.Benutzer("annaB").Mitglied(orgB).AnlegenAsync();
        var b = $"/api/organisationen/{orgB}";

        foreach (var pfad in new[] { "", "/teams", $"/teams/{teamB}", $"/teams/{teamB}/mitglieder", "/mitglieder", "/einladungen" })
            Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.GetAsync(b + pfad)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.PostAsJsonAsync($"{b}/teams", new TeamSpeichernAnfrage("X", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.PutAsJsonAsync($"{b}/teams/{teamB}", new TeamSpeichernAnfrage("X", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.DeleteAsync($"{b}/teams/{teamB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.DeleteAsync($"{b}/mitglieder/{annaB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.PutAsJsonAsync($"{b}/mitglieder/{annaB}/orgadmin", new OrgAdminSetzenAnfrage(true))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.PostAsJsonAsync($"{b}/einladungen", new EinladungAnlegenAnfrage("x@test.local", true, null, null))).StatusCode);

        // Team einer fremden Org über die eigene Org-Route
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.GetAsync($"/api/organisationen/{orgA}/teams/{teamB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.DeleteAsync($"/api/organisationen/{orgA}/teams/{teamB}")).StatusCode);
        // fremde Person kann nicht ins eigene Team
        var teamA = await app.TeamAnlegenAsync(orgA);
        Assert.Equal(HttpStatusCode.BadRequest, (await chefA.Client.PostAsJsonAsync($"/api/organisationen/{orgA}/teams/{teamA}/mitglieder",
            new TeamMitgliedAnlegenAnfrage(annaB, TeamRolle.Fahrer, TestDaten.Heute, null))).StatusCode);
    }

    [Fact]
    public async Task Mitglied_ohne_Org_Admin_darf_lesen_aber_nicht_verwalten()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync("Org");
        var team = await app.TeamAnlegenAsync(org, "Kart");
        var chef = await app.Benutzer("chef").OrgAdmin(org).AnlegenAsync();
        var tl = await app.Benutzer("tl").Rolle(team, TeamRolle.Teamleiter).EinloggenAsync();
        var o = $"/api/organisationen/{org}";

        var dto = await (await tl.Client.GetAsync(o)).LesenAsync<OrganisationDto>();
        Assert.Equal(new OrganisationDto(org, "Org", false), dto);
        Assert.Single(await (await tl.Client.GetAsync($"{o}/teams")).LesenAsync<List<TeamDto>>());
        Assert.Single(await (await tl.Client.GetAsync($"{o}/teams/{team}/mitglieder")).LesenAsync<List<TeamMitgliedDto>>());

        // E-Mail anderer Mitglieder nur für Org-Admins sichtbar, die eigene schon
        var mitglieder = await (await tl.Client.GetAsync($"{o}/mitglieder")).LesenAsync<List<MitgliedDto>>();
        Assert.Equal(2, mitglieder.Count);
        Assert.Null(mitglieder.Single(m => m.BenutzerId == chef).Email);
        Assert.Equal("tl@test.local", mitglieder.Single(m => m.BenutzerId == tl.Id).Email);

        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.PostAsJsonAsync($"{o}/teams", new TeamSpeichernAnfrage("X", null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.PutAsJsonAsync($"{o}/teams/{team}", new TeamSpeichernAnfrage("X", null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.DeleteAsync($"{o}/teams/{team}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.PostAsJsonAsync($"{o}/teams/{team}/mitglieder",
            new TeamMitgliedAnlegenAnfrage(tl.Id, TeamRolle.Mechaniker, TestDaten.Heute, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.PutAsJsonAsync($"{o}/mitglieder/{tl.Id}/orgadmin", new OrgAdminSetzenAnfrage(true))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.DeleteAsync($"{o}/mitglieder/{chef}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.GetAsync($"{o}/einladungen")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync($"{o}/teams")).StatusCode);
    }

    [Fact]
    public async Task Org_Admin_verwaltet_Teams()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}";

        var team = await (await chef.Client.PostAsJsonAsync($"{o}/teams", new TeamSpeichernAnfrage(" Kart ", "#e53935")))
            .LesenAsync<TeamDto>(HttpStatusCode.Created);
        Assert.Equal("Kart", team.Name);
        Assert.Equal("#E53935", team.Farbe);

        var geaendert = await (await chef.Client.PutAsJsonAsync($"{o}/teams/{team.Id}", new TeamSpeichernAnfrage("Auto", null)))
            .LesenAsync<TeamDto>();
        Assert.Equal(new TeamDto(team.Id, "Auto", null), geaendert);

        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync($"{o}/teams", new TeamSpeichernAnfrage("", null))).StatusCode);
        var farbe = await chef.Client.PostAsJsonAsync($"{o}/teams", new TeamSpeichernAnfrage("X", "rot"));
        Assert.Contains("#RRGGBB", await farbe.FehlerAsync(HttpStatusCode.BadRequest));

        Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"{o}/teams/{team.Id}")).StatusCode);
        Assert.Empty(await (await chef.Client.GetAsync($"{o}/teams")).LesenAsync<List<TeamDto>>());
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"{o}/teams/{team.Id}")).StatusCode);
    }

    [Fact]
    public async Task Team_mit_Veranstaltungen_kann_nicht_geloescht_werden()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var team = await app.TeamAnlegenAsync(org);
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        await app.MitDb(async db =>
        {
            db.Veranstaltungen.Add(new Veranstaltung
            {
                TeamId = team, Name = "Rennen", Strecke = new Strecke { Name = "Bahn" }, Von = TestDaten.Heute, Bis = TestDaten.Heute,
            });
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.Conflict, (await chef.Client.DeleteAsync($"/api/organisationen/{org}/teams/{team}")).StatusCode);
    }

    [Fact]
    public async Task Team_Mitglieder_mit_mehreren_Rollen_und_Zeitraeumen()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var kart = await app.TeamAnlegenAsync(org, "Kart");
        var auto = await app.TeamAnlegenAsync(org, "Auto");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var anna = await app.Benutzer("anna").Mitglied(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}";
        var heute = TestDaten.Heute;

        var fahrer = await (await chef.Client.PostAsJsonAsync($"{o}/teams/{kart}/mitglieder",
            new TeamMitgliedAnlegenAnfrage(anna.Id, TeamRolle.Fahrer, heute.AddMonths(-1), null))).LesenAsync<TeamMitgliedDto>(HttpStatusCode.Created);
        Assert.True(fahrer.Aktiv);
        Assert.Equal("anna", fahrer.Benutzername);
        await (await chef.Client.PostAsJsonAsync($"{o}/teams/{kart}/mitglieder",
            new TeamMitgliedAnlegenAnfrage(anna.Id, TeamRolle.Mechaniker, heute, null))).LesenAsync<TeamMitgliedDto>(HttpStatusCode.Created);
        var altesAuto = await (await chef.Client.PostAsJsonAsync($"{o}/teams/{auto}/mitglieder",
            new TeamMitgliedAnlegenAnfrage(anna.Id, TeamRolle.Teamleiter, heute.AddYears(-1), heute.AddDays(-1)))).LesenAsync<TeamMitgliedDto>(HttpStatusCode.Created);
        Assert.False(altesAuto.Aktiv);

        // Bis vor Von
        var falsch = await chef.Client.PostAsJsonAsync($"{o}/teams/{kart}/mitglieder",
            new TeamMitgliedAnlegenAnfrage(anna.Id, TeamRolle.Fahrer, heute, heute.AddDays(-1)));
        Assert.Contains("Bis-Datum", await falsch.FehlerAsync(HttpStatusCode.BadRequest));

        // Rolle mit Bis in der Vergangenheit zählt nicht (Ich zeigt nur Kart-Rollen)
        var ich = await (await anna.Client.GetAsync("/api/auth/ich")).LesenAsync<AktuellerBenutzerDto>();
        Assert.Equal([TeamRolle.Mechaniker, TeamRolle.Fahrer], ich.TeamRollen.Select(r => r.Rolle).ToArray());
        Assert.All(ich.TeamRollen, r => Assert.Equal(kart, r.TeamId));

        var mitglieder = await (await chef.Client.GetAsync($"{o}/mitglieder")).LesenAsync<List<MitgliedDto>>();
        Assert.Equal(3, mitglieder.Single(m => m.BenutzerId == anna.Id).TeamRollen.Count);

        // Ändern: Auto-Rolle wieder aktiv machen
        var wieder = await (await chef.Client.PutAsJsonAsync($"{o}/teams/{auto}/mitglieder/{altesAuto.Id}",
            new TeamMitgliedAendernAnfrage(TeamRolle.Teamleiter, heute.AddYears(-1), null))).LesenAsync<TeamMitgliedDto>();
        Assert.True(wieder.Aktiv);
        // über falsches Team nicht erreichbar
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.PutAsJsonAsync($"{o}/teams/{kart}/mitglieder/{altesAuto.Id}",
            new TeamMitgliedAendernAnfrage(TeamRolle.Teamleiter, heute, null))).StatusCode);

        // Entfernen
        Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"{o}/teams/{kart}/mitglieder/{fahrer.Id}")).StatusCode);
        var kartMitglieder = await (await chef.Client.GetAsync($"{o}/teams/{kart}/mitglieder")).LesenAsync<List<TeamMitgliedDto>>();
        Assert.Equal(TeamRolle.Mechaniker, Assert.Single(kartMitglieder).Rolle);
    }

    [Fact]
    public async Task Letzter_Org_Admin_kann_sich_nicht_entfernen()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var anna = await app.Benutzer("anna").Mitglied(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}";

        var flag = await chef.Client.PutAsJsonAsync($"{o}/mitglieder/{chef.Id}/orgadmin", new OrgAdminSetzenAnfrage(false));
        Assert.Contains("letzte Org-Admin", await flag.FehlerAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.Conflict, (await chef.Client.DeleteAsync($"{o}/mitglieder/{chef.Id}")).StatusCode);

        // Anna zur Org-Admin machen, dann darf der Chef gehen
        var annaDto = await (await chef.Client.PutAsJsonAsync($"{o}/mitglieder/{anna.Id}/orgadmin", new OrgAdminSetzenAnfrage(true))).LesenAsync<MitgliedDto>();
        Assert.True(annaDto.IstOrgAdmin);
        Assert.True((await (await anna.Client.GetAsync(o)).LesenAsync<OrganisationDto>()).IchBinOrgAdmin);

        var chefDto = await (await chef.Client.PutAsJsonAsync($"{o}/mitglieder/{chef.Id}/orgadmin", new OrgAdminSetzenAnfrage(false))).LesenAsync<MitgliedDto>();
        Assert.False(chefDto.IstOrgAdmin);
        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.PostAsJsonAsync($"{o}/teams", new TeamSpeichernAnfrage("X", null))).StatusCode);

        // Jetzt ist Anna die letzte
        Assert.Equal(HttpStatusCode.Conflict, (await anna.Client.DeleteAsync($"{o}/mitglieder/{anna.Id}")).StatusCode);
    }

    [Fact]
    public async Task Mitglied_entfernen_nimmt_Zugriff_und_Team_Rollen()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var team = await app.TeamAnlegenAsync(org);
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var anna = await app.Benutzer("anna").Rolle(team, TeamRolle.Fahrer).EinloggenAsync();
        var o = $"/api/organisationen/{org}";

        Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"{o}/mitglieder/{anna.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Client.GetAsync(o)).StatusCode);
        Assert.Empty(await (await chef.Client.GetAsync($"{o}/teams/{team}/mitglieder")).LesenAsync<List<TeamMitgliedDto>>());
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.DeleteAsync($"{o}/mitglieder/{anna.Id}")).StatusCode);

        var ich = await (await anna.Client.GetAsync("/api/auth/ich")).LesenAsync<AktuellerBenutzerDto>();
        Assert.Empty(ich.Organisationen);
        Assert.Empty(ich.TeamRollen);
    }

    [Fact]
    public async Task Einladungen_auflisten_mit_Status()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var team = await app.TeamAnlegenAsync(org, "Kart");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var url = $"/api/organisationen/{org}/einladungen";

        var e = await (await chef.Client.PostAsJsonAsync(url, new EinladungAnlegenAnfrage("neu@test.local", false, team, TeamRolle.Mechaniker)))
            .LesenAsync<EinladungDto>(HttpStatusCode.Created);
        Assert.Equal("Kart", e.TeamName);
        Assert.Equal(TeamRolle.Mechaniker, e.Rolle);
        Assert.Equal(EinladungStatus.Offen, e.Status);

        var liste = await (await chef.Client.GetAsync(url)).LesenAsync<List<EinladungDto>>();
        Assert.Equal(e, Assert.Single(liste));

        Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"{url}/{e.Id}")).StatusCode);
        Assert.Empty(await (await chef.Client.GetAsync(url)).LesenAsync<List<EinladungDto>>());
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.DeleteAsync($"{url}/{e.Id}")).StatusCode);
    }
}
