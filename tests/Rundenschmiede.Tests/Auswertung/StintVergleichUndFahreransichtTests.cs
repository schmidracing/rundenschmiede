using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Auswertung;

public class StintVergleichUndFahreransichtTests
{
    [Fact]
    public async Task Stint_Vergleich_liefert_Kennzahlen_und_nur_Setup_Unterschiede()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var druck = await app.SetupFeldAnlegenAsync(r.Org, FahrzeugTyp.EigenesKart, "Reifendruck", "bar", reihenfolge: 1);
        var ritzel = await app.SetupFeldAnlegenAsync(r.Org, FahrzeugTyp.EigenesKart, "Ritzel", reihenfolge: 2);
        var achse = await app.SetupFeldAnlegenAsync(r.Org, FahrzeugTyp.EigenesKart, "Achse", reihenfolge: 3);
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_500, 61_800, 61_000, 61_200, 61_300);
        var st1 = await app.StintAnlegenAsync(r.SessionFahrzeug, 1, 3, r.Fahrer.Id, new() { [druck] = "0,8", [ritzel] = "11" });
        var st2 = await app.StintAnlegenAsync(r.SessionFahrzeug, 4, 6, r.Fahrer.Id, new() { [druck] = " 0,9", [ritzel] = "11", [achse] = "hart" });
        var url = $"/api/organisationen/{r.Org}/auswertung/stint-vergleich";

        var vergleich = await (await r.Fahrer.Client.PostAsJsonAsync(url, new StintVergleichAnfrage([st1, st2])))
            .LesenAsync<StintVergleichDto>();
        Assert.Equal([st1, st2], vergleich.Stints.Select(s => s.StintId));
        Assert.Equal(61_500, vergleich.Stints[0].Kennzahlen.SchnellsteMs);
        Assert.Equal(61_000, vergleich.Stints[1].Kennzahlen.SchnellsteMs);
        Assert.Equal(2, vergleich.Stints[0].Platz);
        Assert.Equal(500, vergleich.Stints[0].AbstandZumSchnellsten!.Ms);
        Assert.Equal([1, 2, 3], vergleich.Stints[0].Runden.Select(p => p.Nummer));

        Assert.Equal([druck, achse], vergleich.Setup.Select(z => z.FeldId));
        var d = vergleich.Setup[0];
        Assert.Equal("Reifendruck", d.FeldName);
        Assert.Equal("bar", d.Einheit);
        Assert.Equal(["0,8", "0,9"], d.Werte);
        Assert.True(d.Unterschiedlich);
        Assert.Equal([null, "hart"], vergleich.Setup[1].Werte);

        var alle = await (await r.Fahrer.Client.PostAsJsonAsync(url, new StintVergleichAnfrage([st1, st2], AlleFelder: true)))
            .LesenAsync<StintVergleichDto>();
        Assert.Equal([druck, ritzel, achse], alle.Setup.Select(z => z.FeldId));
        Assert.False(alle.Setup[1].Unterschiedlich);

        await (await r.Fahrer.Client.PostAsJsonAsync(url, new StintVergleichAnfrage([st1]))).FehlerAsync(HttpStatusCode.BadRequest);
        await (await r.Fahrer.Client.PostAsJsonAsync(url, new StintVergleichAnfrage([st1, Guid.NewGuid()]))).FehlerAsync(HttpStatusCode.NotFound);
        var fremderFahrer = await app.Benutzer("anderer").Rolle(r.Team, TeamRolle.Fahrer).EinloggenAsync();
        await (await fremderFahrer.Client.PostAsJsonAsync(url, new StintVergleichAnfrage([st1, st2]))).FehlerAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Streckenuebersicht_nimmt_beste_gueltige_Runde_aus_Teamrennen_und_Logbuch()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var ich = r.Fahrer.Id;
        var rotax = await app.FahrzeugAnlegenAsync(r.Org, name: "Rotax-Kart", klasse: "Rotax Max");
        var anderer = await app.Benutzer("anderer").Rolle(r.Team, TeamRolle.Fahrer).AnlegenAsync();

        // Heute: Teamrennen mit ungültiger, schnellerer Runde
        await app.FahrtAnlegenAsync(r.Session, r.Kart, ich, 61_000, -58_000, 61_500);
        await app.FahrtAnlegenAsync(r.Session, rotax, ich, 60_500);
        await app.FahrtAnlegenAsync(r.Session, r.Kart, anderer, 55_000);           // fremder Stint zählt nicht für mich
        // Vor 30 Tagen: früheres Teamrennen
        var v2 = await app.VeranstaltungAnlegenAsync(r.Team, r.Strecke, "Saisonstart", TestDaten.Heute.AddDays(-30));
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(v2, DateTime.UtcNow.AddDays(-30)), r.Kart, ich, 62_000, 61_800);
        // Vor 10 Tagen: privates Logbuch (Fahrer offen = ich), gleiche Klasse wie das Team-Kart
        var lb = await app.LogbuchVeranstaltungAnlegenAsync(ich, r.Strecke, von: TestDaten.Heute.AddDays(-10));
        var lbKart = await app.LogbuchFahrzeugAnlegenAsync(ich, FahrzeugTyp.EigenesKart, "Mein Kart");
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(lb, DateTime.UtcNow.AddDays(-10)), lbKart, null, 60_900, -50_000);
        // Logbuch eines anderen: nie sichtbar
        var fremdLb = await app.LogbuchVeranstaltungAnlegenAsync(anderer, r.Strecke);
        var fremdKart = await app.LogbuchFahrzeugAnlegenAsync(anderer, FahrzeugTyp.EigenesKart, "Fremd");
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(fremdLb), fremdKart, null, 50_000);

        var strecken = await (await r.Fahrer.Client.GetAsync("/api/ich/strecken")).LesenAsync<List<MeineStreckeDto>>();
        var s = Assert.Single(strecken);
        Assert.Equal("Wachauring", s.StreckeName);
        Assert.Equal(60_500, s.BestzeitMs);
        Assert.Equal(2, s.Klassen.Count);
        Assert.Equal("Rotax Max", s.Klassen[0].Klasse);
        Assert.Equal(60_500, s.Klassen[0].BestzeitMs);
        var ohneKlasse = s.Klassen[1];
        Assert.Null(ohneKlasse.Klasse);
        Assert.Equal(60_900, ohneKlasse.BestzeitMs);                      // ungültige 50,000 bzw. 58,000 zählen nicht
        Assert.Equal(DatenQuelle.Logbuch, ohneKlasse.Quelle);
        Assert.Equal(lb, ohneKlasse.VeranstaltungId);
        Assert.Equal(3, ohneKlasse.AnzahlVeranstaltungen);

        // Zeitraum ohne Logbuch-Tag: Bestzeit kommt aus dem Teamrennen
        var neu = await (await r.Fahrer.Client.GetAsync($"/api/ich/strecken?von={TestDaten.Heute.AddDays(-5):yyyy-MM-dd}"))
            .LesenAsync<List<MeineStreckeDto>>();
        var k = neu.Single().Klassen.Single(x => x.Klasse is null);
        Assert.Equal(61_000, k.BestzeitMs);
        Assert.Equal(DatenQuelle.Teamrennen, k.Quelle);

        // Meine Veranstaltungen enthalten auch das Logbuch (ohne Platz)
        var meine = await (await r.Fahrer.Client.GetAsync("/api/ich/veranstaltungen")).LesenAsync<List<MeineVeranstaltungDto>>();
        Assert.Equal([r.Veranstaltung, lb, v2], meine.Select(v => v.Id));
        Assert.Null(meine[1].Platz);
        Assert.Equal(2, meine[0].Platz);   // „anderer“ ist mit 55,000 schneller (Kart-Gruppe der Veranstaltung)
    }

    [Fact]
    public async Task Saison_Fortschritt_je_Veranstaltung_mit_laufender_Bestzeit()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var ich = r.Fahrer.Id;
        var v2 = await app.VeranstaltungAnlegenAsync(r.Team, r.Strecke, "Saisonstart", TestDaten.Heute.AddDays(-30));
        var s2 = await app.SessionAnlegenAsync(v2, DateTime.UtcNow.AddDays(-30));
        await app.FahrtAnlegenAsync(s2, r.Kart, ich, 62_000, 61_800);
        var v3 = await app.VeranstaltungAnlegenAsync(r.Team, r.Strecke, "Mitte", TestDaten.Heute.AddDays(-15));
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(v3, DateTime.UtcNow.AddDays(-15)), r.Kart, ich, 61_000);
        await app.FahrtAnlegenAsync(r.Session, r.Kart, ich, 61_200, 61_300);
        var andereStrecke = await app.StreckeAnlegenAsync("Salzburgring");
        var v4 = await app.VeranstaltungAnlegenAsync(r.Team, andereStrecke, "Ausflug");
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(v4), r.Kart, ich, 80_000);

        var reihen = await (await r.Fahrer.Client.GetAsync($"/api/ich/fortschritt?streckeId={r.Strecke}"))
            .LesenAsync<List<FortschrittReiheDto>>();
        var reihe = Assert.Single(reihen);
        Assert.Equal([v2, v3, r.Veranstaltung], reihe.Punkte.Select(p => p.VeranstaltungId));
        Assert.Equal([61_800, 61_000, 61_200], reihe.Punkte.Select(p => p.BestzeitMs));
        Assert.Equal([61_800, 61_000, 61_000], reihe.Punkte.Select(p => p.BisherBesteMs));
        Assert.Equal([true, true, false], reihe.Punkte.Select(p => p.NeueBestzeit));
        Assert.Equal(61_900, reihe.Punkte[0].DurchschnittBesteMs!.Value, 6);
        Assert.True(reihe.Punkte[0].DurchschnittBesteUnvollstaendig);

        Assert.Equal(2, (await (await r.Fahrer.Client.GetAsync("/api/ich/fortschritt")).LesenAsync<List<FortschrittReiheDto>>()).Count);
        var jeSession = await (await r.Fahrer.Client.GetAsync($"/api/ich/fortschritt?streckeId={r.Strecke}&je=Session&von={TestDaten.Heute.AddDays(-20):yyyy-MM-dd}"))
            .LesenAsync<List<FortschrittReiheDto>>();
        Assert.Equal([v3, r.Veranstaltung], jeSession.Single().Punkte.Select(p => p.VeranstaltungId));
        Assert.All(jeSession.Single().Punkte, p => Assert.NotNull(p.SessionId));

        await (await r.Fahrer.Client.GetAsync("/api/ich/fortschritt?von=2026-05-01&bis=2026-04-01")).FehlerAsync(HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync("/api/ich/strecken")).StatusCode);
    }
}
