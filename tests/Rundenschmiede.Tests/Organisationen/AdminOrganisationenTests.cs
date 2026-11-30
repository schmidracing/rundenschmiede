using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Organisationen;

public class AdminOrganisationenTests
{
    private const string Url = "/api/admin/organisationen";

    [Fact]
    public async Task Plattform_Admin_legt_Organisation_an_und_erster_Org_Admin_nimmt_Einladung_an()
    {
        using var app = new TestApp();
        var admin = await app.Benutzer("admin").PlattformAdmin().EinloggenAsync();

        var angelegt = await (await admin.Client.PostAsJsonAsync(Url, new OrganisationAnlegenAnfrage(" Schmid Racing ", "chef@test.local")))
            .LesenAsync<OrganisationAngelegtDto>(HttpStatusCode.Created);
        Assert.Equal("Schmid Racing", angelegt.Organisation.Name);
        Assert.Equal("chef@test.local", angelegt.Einladung.Email);
        Assert.StartsWith("/einladung/", angelegt.Einladung.Link);

        var gast = app.CreateClient();
        var ich = await (await gast.PostAsJsonAsync("/api/einladungen/annehmen",
            new EinladungAnnehmenAnfrage(angelegt.Einladung.Link["/einladung/".Length..], "chef", "Geheim123"))).LesenAsync<AktuellerBenutzerDto>();
        Assert.True(Assert.Single(ich.Organisationen).IstOrgAdmin);

        var liste = await (await admin.Client.GetAsync(Url)).LesenAsync<List<AdminOrganisationDto>>();
        Assert.Equal(new AdminOrganisationDto(angelegt.Organisation.Id, "Schmid Racing", false, 1), Assert.Single(liste));

        // doppelter Name
        var doppelt = await admin.Client.PostAsJsonAsync(Url, new OrganisationAnlegenAnfrage("schmid racing", "x@test.local"));
        Assert.Equal(HttpStatusCode.Conflict, doppelt.StatusCode);
        // ungültige Eingaben
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Client.PostAsJsonAsync(Url, new OrganisationAnlegenAnfrage("", "x@test.local"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Client.PostAsJsonAsync(Url, new OrganisationAnlegenAnfrage("Neu", "kein"))).StatusCode);

        // neue Admin-Einladung
        var neu = await (await admin.Client.PostAsJsonAsync($"{Url}/{angelegt.Organisation.Id}/admin-einladung", new AdminEinladungAnfrage("zweit@test.local")))
            .LesenAsync<AdminEinladungDto>(HttpStatusCode.Created);
        Assert.StartsWith("/einladung/", neu.Link);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.Client.PostAsJsonAsync($"{Url}/{Guid.NewGuid()}/admin-einladung", new AdminEinladungAnfrage("x@test.local"))).StatusCode);
    }

    [Fact]
    public async Task Nur_Plattform_Admin_darf_Organisationen_verwalten()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.PostAsJsonAsync(Url, new OrganisationAnlegenAnfrage("X", "x@test.local"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.PostAsync($"{Url}/{org}/sperren", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Gesperrte_Organisation_ist_fuer_Mitglieder_nicht_mehr_erreichbar()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync("Org");
        var team = await app.TeamAnlegenAsync(org);
        var admin = await app.Benutzer("admin").PlattformAdmin().EinloggenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();

        Assert.Equal(HttpStatusCode.OK, (await chef.Client.GetAsync($"/api/organisationen/{org}")).StatusCode);

        var gesperrt = await (await admin.Client.PostAsync($"{Url}/{org}/sperren", null)).LesenAsync<AdminOrganisationDto>();
        Assert.True(gesperrt.Gesperrt);
        Assert.Equal(1, gesperrt.AnzahlMitglieder);

        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"/api/organisationen/{org}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"/api/organisationen/{org}/teams")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.PostAsJsonAsync($"/api/organisationen/{org}/teams", new TeamSpeichernAnfrage("X", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"/api/organisationen/{org}/teams/{team}/mitglieder")).StatusCode);
        var ich = await (await chef.Client.GetAsync("/api/auth/ich")).LesenAsync<AktuellerBenutzerDto>();
        Assert.Empty(ich.Organisationen);

        var entsperrt = await (await admin.Client.PostAsync($"{Url}/{org}/entsperren", null)).LesenAsync<AdminOrganisationDto>();
        Assert.False(entsperrt.Gesperrt);
        Assert.Equal(HttpStatusCode.OK, (await chef.Client.GetAsync($"/api/organisationen/{org}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.PostAsync($"{Url}/{Guid.NewGuid()}/sperren", null)).StatusCode);
    }

    [Fact]
    public async Task Plattform_Admin_sieht_keine_Daten_der_Organisationen()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync("Fremd");
        var team = await app.TeamAnlegenAsync(org);
        await app.Benutzer("chef").OrgAdmin(org).AnlegenAsync();
        var admin = await app.Benutzer("admin").PlattformAdmin().EinloggenAsync();

        foreach (var pfad in new[] { "", "/teams", $"/teams/{team}", $"/teams/{team}/mitglieder", "/mitglieder", "/einladungen" })
            Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.GetAsync($"/api/organisationen/{org}{pfad}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.Client.PostAsJsonAsync($"/api/organisationen/{org}/teams", new TeamSpeichernAnfrage("X", null))).StatusCode);
    }

    [Fact]
    public async Task Plattform_Admin_als_Mitglied_sieht_seine_Organisation_wie_ein_normales_Mitglied()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync("Eigene");
        var admin = await app.Benutzer("admin").PlattformAdmin().Mitglied(org).EinloggenAsync();

        Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync($"/api/organisationen/{org}/teams")).StatusCode);
        // aber ohne Org-Admin-Flag keine Verwaltung
        Assert.Equal(HttpStatusCode.Forbidden,
            (await admin.Client.PostAsJsonAsync($"/api/organisationen/{org}/teams", new TeamSpeichernAnfrage("X", null))).StatusCode);
    }
}
