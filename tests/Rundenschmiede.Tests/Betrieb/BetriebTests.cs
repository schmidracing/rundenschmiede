using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Rundenschmiede.Api.Betrieb;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Betrieb;

public class BetriebTests
{
    [Fact]
    public async Task Health_ist_anonym_und_meldet_gesund()
    {
        using var app = new TestApp();
        var antwort = await app.CreateClient().GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        Assert.Equal("Healthy", await antwort.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Rate_Limit_ist_in_Tests_standardmaessig_aus()
    {
        using var app = new TestApp();
        var client = app.CreateClient();
        for (var i = 0; i < 15; i++)
        {
            var antwort = await client.PostAsJsonAsync("/api/auth/login", new LoginAnfrage("nix@test.local", "Falsch1234"));
            Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
        }
    }

    [Fact]
    public async Task Rate_Limit_liefert_429_mit_deutscher_Meldung_wenn_aktiviert()
    {
        using var basis = new TestApp();
        using var app = basis.WithWebHostBuilder(b => b
            .UseSetting("RateLimit:Aktiv", "true")
            .UseSetting("RateLimit:ProMinute", "3"));
        var client = app.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            var antwort = await client.PostAsJsonAsync("/api/auth/login", new LoginAnfrage("nix@test.local", "Falsch1234"));
            Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
        }

        var gesperrt = await client.PostAsJsonAsync("/api/auth/login", new LoginAnfrage("nix@test.local", "Falsch1234"));
        Assert.Equal(AnmeldeLimit.Meldung, await gesperrt.FehlerAsync(HttpStatusCode.TooManyRequests));
        Assert.True(gesperrt.Headers.Contains("Retry-After"));

        // Auch Einladung annehmen und Passwort zurücksetzen sind begrenzt (gemeinsames Kontingent pro IP)
        var einladung = await client.PostAsJsonAsync("/api/einladungen/annehmen", new EinladungAnnehmenAnfrage("x", "neu", "Test1234!"));
        Assert.Equal(HttpStatusCode.TooManyRequests, einladung.StatusCode);
        var reset = await client.PostAsJsonAsync("/api/auth/passwort-zuruecksetzen", new PasswortZuruecksetzenAnfrage("nix@test.local", "x", "Test1234!"));
        Assert.Equal(HttpStatusCode.TooManyRequests, reset.StatusCode);

        // Andere Endpunkte sind nicht betroffen
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/ich")).StatusCode);
    }
}
