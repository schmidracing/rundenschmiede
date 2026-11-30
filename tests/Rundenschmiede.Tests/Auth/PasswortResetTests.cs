using System.Net;
using System.Net.Http.Json;
using System.Web;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Auth;

public class PasswortResetTests
{
    private static string Url(Guid org, Guid benutzer) => $"/api/organisationen/{org}/mitglieder/{benutzer}/passwort-zuruecksetzen";

    private static PasswortZuruecksetzenAnfrage AnfrageAus(string link, string neuesPasswort)
    {
        var query = HttpUtility.ParseQueryString(new Uri("http://x" + link).Query);
        return new PasswortZuruecksetzenAnfrage(query["email"]!, query["token"]!, neuesPasswort);
    }

    [Fact]
    public async Task Org_Admin_erzeugt_Link_und_Mitglied_setzt_neues_Passwort()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var vergesslich = await app.Benutzer("vergesslich").Mitglied(org).AnlegenAsync();

        var dto = await (await chef.Client.PostAsync(Url(org, vergesslich), null)).LesenAsync<PasswortResetLinkDto>();
        Assert.StartsWith("/passwort-zuruecksetzen?email=", dto.Link);
        Assert.True(dto.GueltigBis > DateTime.UtcNow);

        var gast = app.CreateClient();
        var antwort = await gast.PostAsJsonAsync("/api/auth/passwort-zuruecksetzen", AnfrageAus(dto.Link, "GanzNeu123"));
        Assert.Equal(HttpStatusCode.NoContent, antwort.StatusCode);

        await app.EingeloggterClientAsync("vergesslich@test.local", "GanzNeu123");
        var alt = await gast.PostAsJsonAsync("/api/auth/login", new LoginAnfrage("vergesslich@test.local", TestDaten.StandardPasswort));
        Assert.Equal(HttpStatusCode.Unauthorized, alt.StatusCode);

        // Link ist nur einmal verwendbar
        var nochmal = await gast.PostAsJsonAsync("/api/auth/passwort-zuruecksetzen", AnfrageAus(dto.Link, "NochNeuer123"));
        Assert.Contains("ungültig", await nochmal.FehlerAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Falsches_Token_und_schwaches_Passwort_liefern_400()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var anna = await app.Benutzer("anna").Mitglied(org).AnlegenAsync();
        var dto = await (await chef.Client.PostAsync(Url(org, anna), null)).LesenAsync<PasswortResetLinkDto>();
        var gast = app.CreateClient();

        var falsch = await gast.PostAsJsonAsync("/api/auth/passwort-zuruecksetzen",
            new PasswortZuruecksetzenAnfrage("anna@test.local", "falsch", "GanzNeu123"));
        Assert.Equal(HttpStatusCode.BadRequest, falsch.StatusCode);

        var schwach = await gast.PostAsJsonAsync("/api/auth/passwort-zuruecksetzen", AnfrageAus(dto.Link, "kurz"));
        Assert.Contains("zu kurz", await schwach.FehlerAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Link_nur_fuer_Org_Admin_und_nur_bei_Konten_ohne_fremde_Organisation()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync("A");
        var fremd = await app.OrganisationAnlegenAsync("B");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var mitglied = await app.Benutzer("mitglied").Mitglied(org).EinloggenAsync();
        var anna = await app.Benutzer("anna").Mitglied(org).AnlegenAsync();
        var doppelt = await app.Benutzer("doppelt").Mitglied(org).Mitglied(fremd).AnlegenAsync();
        var plattform = await app.Benutzer("plattform").PlattformAdmin().Mitglied(org).AnlegenAsync();
        var aussen = await app.Benutzer("aussen").Mitglied(fremd).AnlegenAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await mitglied.Client.PostAsync(Url(org, anna), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.PostAsync(Url(org, doppelt), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.PostAsync(Url(org, plattform), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.PostAsync(Url(org, aussen), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.PostAsync(Url(fremd, aussen), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().PostAsync(Url(org, anna), null)).StatusCode);
    }
}
