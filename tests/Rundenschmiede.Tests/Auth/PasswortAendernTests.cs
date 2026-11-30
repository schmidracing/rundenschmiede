using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Auth;

public class PasswortAendernTests
{
    private const string Url = "/api/auth/passwort-aendern";

    [Fact]
    public async Task Eigenes_Passwort_aendern_bleibt_angemeldet_und_neues_Passwort_gilt()
    {
        using var app = new TestApp();
        var anna = await app.Benutzer("anna").EinloggenAsync();

        var antwort = await anna.Client.PostAsJsonAsync(Url, new PasswortAendernAnfrage(TestDaten.StandardPasswort, "GanzNeu123"));
        Assert.Equal(HttpStatusCode.NoContent, antwort.StatusCode);

        // Dieses Gerät bleibt angemeldet
        Assert.Equal(HttpStatusCode.OK, (await anna.Client.GetAsync("/api/auth/ich")).StatusCode);

        await app.EingeloggterClientAsync("anna@test.local", "GanzNeu123");
        var alt = await app.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginAnfrage("anna@test.local", TestDaten.StandardPasswort));
        Assert.Equal(HttpStatusCode.Unauthorized, alt.StatusCode);
    }

    [Fact]
    public async Task Falsches_bisheriges_Passwort_liefert_400_und_aendert_nichts()
    {
        using var app = new TestApp();
        var anna = await app.Benutzer("anna").EinloggenAsync();

        var antwort = await anna.Client.PostAsJsonAsync(Url, new PasswortAendernAnfrage("Falsch123", "GanzNeu123"));
        Assert.Equal("Das bisherige Passwort ist falsch.", await antwort.FehlerAsync(HttpStatusCode.BadRequest));

        await app.EingeloggterClientAsync("anna@test.local");
    }

    [Fact]
    public async Task Zu_schwaches_neues_Passwort_liefert_400()
    {
        using var app = new TestApp();
        var anna = await app.Benutzer("anna").EinloggenAsync();

        var antwort = await anna.Client.PostAsJsonAsync(Url, new PasswortAendernAnfrage(TestDaten.StandardPasswort, "kurz"));
        Assert.Contains("zu kurz", await antwort.FehlerAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Ohne_Anmeldung_401()
    {
        using var app = new TestApp();
        var antwort = await app.CreateClient().PostAsJsonAsync(Url, new PasswortAendernAnfrage("egal1234", "GanzNeu123"));
        Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
    }
}
