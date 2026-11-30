using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Renndaten;

public class SetupUndDetailTests
{
    [Fact]
    public async Task Neuer_Stint_uebernimmt_Setup_vom_vorherigen_Stint_derselben_Session()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var druck = await app.SetupFeldAnlegenAsync(r.Org, "Luftdruck", reihenfolge: 1);
        var ritzel = await app.SetupFeldAnlegenAsync(r.Org, "Ritzel", reihenfolge: 2);
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000, 61_500, 61_200, 61_300, 61_400);
        var erster = await app.StintAnlegenAsync(r.SessionFahrzeug, 1, 3, r.Fahrer.Id,
            new Dictionary<Guid, string?> { [druck] = "0,6", [ritzel] = "11" });
        var tl = r.Teamleiter.Client;

        var zweiter = await (await tl.PostAsJsonAsync($"{r.SfUrl}/stints", new StintSpeichernAnfrage(4, 6, r.Fahrer.Id)))
            .LesenAsync<StintDto>(HttpStatusCode.Created);
        var setup = await (await tl.GetAsync($"{r.StintUrl(zweiter.Id)}/setup")).LesenAsync<StintSetupDto>();
        Assert.Equal(erster, setup.VorherigerStintId);
        Assert.Equal("0,6", setup.Werte[druck]);
        Assert.Equal("11", setup.Werte[ritzel]);
        Assert.Empty(setup.Unterschiede);

        // nur ändern, was anders ist; Unterschiede in Feld-Reihenfolge
        setup = await (await r.Mechaniker.Client.PutAsJsonAsync($"{r.StintUrl(zweiter.Id)}/setup", new StintSetupSpeichernAnfrage(
            new Dictionary<Guid, string?> { [druck] = "0,7", [ritzel] = " " }))).LesenAsync<StintSetupDto>();
        Assert.Equal([druck], setup.Werte.Keys);
        Assert.Equal(
            [new SetupUnterschiedDto(druck, "Luftdruck", "0,6", "0,7"), new SetupUnterschiedDto(ritzel, "Ritzel", "11", null)],
            setup.Unterschiede);

        // erster Stint unverändert
        var ersterSetup = await (await tl.GetAsync($"{r.StintUrl(erster)}/setup")).LesenAsync<StintSetupDto>();
        Assert.Equal("11", ersterSetup.Werte[ritzel]);
    }

    [Fact]
    public async Task Ohne_Stint_davor_kommt_das_Setup_aus_der_letzten_frueheren_Session_des_Fahrzeugs()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var druck = await app.SetupFeldAnlegenAsync(r.Org, "Luftdruck");
        var heute = DateTime.UtcNow;

        // frühere Sessions: vorgestern (Stint mit "0,5") und gestern (zwei Stints, der letzte mit "0,8")
        var alteV = await app.VeranstaltungAnlegenAsync(r.Team, r.Strecke, "Alt", TestDaten.Heute.AddDays(-3));
        var vorgestern = await app.SessionFahrzeugAnlegenAsync(await app.SessionAnlegenAsync(alteV, heute.AddDays(-2)), r.Kart);
        await app.StintAnlegenAsync(vorgestern, 1, 5, setup: new() { [druck] = "0,5" });
        var gestern = await app.SessionFahrzeugAnlegenAsync(await app.SessionAnlegenAsync(alteV, heute.AddDays(-1)), r.Kart);
        await app.StintAnlegenAsync(gestern, 1, 5, setup: new() { [druck] = "0,7" });
        var letzter = await app.StintAnlegenAsync(gestern, 6, 9, setup: new() { [druck] = "0,8" });
        // spätere Session und anderes Fahrzeug zählen nicht
        var anderesKart = await app.FahrzeugAnlegenAsync(r.Org, name: "Kart 2");
        var morgen = await app.SessionFahrzeugAnlegenAsync(await app.SessionAnlegenAsync(alteV, heute.AddDays(1)), r.Kart);
        await app.StintAnlegenAsync(morgen, 1, 5, setup: new() { [druck] = "9,9" });
        var anderes = await app.SessionFahrzeugAnlegenAsync(await app.SessionAnlegenAsync(alteV, heute.AddHours(-1)), anderesKart);
        await app.StintAnlegenAsync(anderes, 1, 5, setup: new() { [druck] = "1,1" });

        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000, 61_500, 61_200);
        var dto = await (await r.Teamleiter.Client.PutAsJsonAsync($"{r.SfUrl}/stints", new StintsSpeichernAnfrage(
            [new(null, 3, 4, null), new(null, 1, 2, null)]))).LesenAsync<SessionFahrzeugDto>();

        var stint1 = dto.Stints.Single(s => s.VonRunde == 1).Id;
        var stint2 = dto.Stints.Single(s => s.VonRunde == 3).Id;
        var s1 = await (await r.Teamleiter.Client.GetAsync($"{r.StintUrl(stint1)}/setup")).LesenAsync<StintSetupDto>();
        Assert.Equal(letzter, s1.VorherigerStintId);
        Assert.Equal("0,8", s1.Werte[druck]);
        var s2 = await (await r.Teamleiter.Client.GetAsync($"{r.StintUrl(stint2)}/setup")).LesenAsync<StintSetupDto>();
        Assert.Equal(stint1, s2.VorherigerStintId);
        Assert.Equal("0,8", s2.Werte[druck]);
    }

    [Fact]
    public async Task Vorlage_laden_ueberschreibt_nur_Felder_der_Vorlage()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var druck = await app.SetupFeldAnlegenAsync(r.Org, "Luftdruck");
        var ritzel = await app.SetupFeldAnlegenAsync(r.Org, "Ritzel");
        var reifen = await app.SetupFeldAnlegenAsync(r.Org, "Reifen");
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000);
        var stint = await app.StintAnlegenAsync(r.SessionFahrzeug, 1, 2, r.Fahrer.Id, new() { [druck] = "0,6", [ritzel] = "11" });
        var regen = await app.SetupVorlageAnlegenAsync(r.Kart, "Standard Regen", new() { [druck] = "0,9", [reifen] = "Regen", [ritzel] = "" });
        var anderesKart = await app.FahrzeugAnlegenAsync(r.Org, name: "Kart 2");
        var fremdeVorlage = await app.SetupVorlageAnlegenAsync(anderesKart, "Andere", new() { [druck] = "1,0" });
        var url = $"{r.StintUrl(stint)}/setup/vorlage";

        var setup = await (await r.Mechaniker.Client.PostAsync($"{url}/{regen}", null)).LesenAsync<StintSetupDto>();
        Assert.Equal("0,9", setup.Werte[druck]);
        Assert.Equal("11", setup.Werte[ritzel]);
        Assert.Equal("Regen", setup.Werte[reifen]);

        Assert.Contains("anderen Fahrzeug", await (await r.Teamleiter.Client.PostAsync($"{url}/{fremdeVorlage}", null)).FehlerAsync(HttpStatusCode.BadRequest));
        await (await r.Teamleiter.Client.PostAsync($"{url}/{Guid.NewGuid()}", null)).FehlerAsync(HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.Forbidden, (await r.Fahrer.Client.PostAsync($"{url}/{regen}", null)).StatusCode);
    }

    [Fact]
    public async Task Setup_pruefen_Leihkart_und_fremde_Felder()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var kartFeld = await app.SetupFeldAnlegenAsync(r.Org, "Ritzel");
        var autoFeld = await app.SetupFeldAnlegenAsync(r.Org, "Flügel", FahrzeugTyp.Auto);
        var andereOrg = await app.OrganisationAnlegenAsync("Andere");
        var fremdesFeld = await app.SetupFeldAnlegenAsync(andereOrg, "Ritzel");
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000);
        var stint = await app.StintAnlegenAsync(r.SessionFahrzeug, 1, 2);
        var tl = r.Teamleiter.Client;

        foreach (var feld in new[] { autoFeld, fremdesFeld, Guid.NewGuid() })
            await (await tl.PutAsJsonAsync($"{r.StintUrl(stint)}/setup", new StintSetupSpeichernAnfrage(
                new Dictionary<Guid, string?> { [feld] = "x" }))).FehlerAsync(HttpStatusCode.BadRequest);
        await (await tl.PutAsJsonAsync($"{r.StintUrl(stint)}/setup", new StintSetupSpeichernAnfrage(
            new Dictionary<Guid, string?> { [kartFeld] = "11" }))).LesenAsync<StintSetupDto>();

        // Leihkart: kein Setup
        var leihkart = await app.FahrzeugAnlegenAsync(r.Org, FahrzeugTyp.Leihkart, "Kart 12");
        var sf = await app.SessionFahrzeugAnlegenAsync(r.Session, leihkart);
        await app.RundenAnlegenAsync(sf, 62_000, 61_000);
        var leihStint = await app.StintAnlegenAsync(sf, 1, 2);
        var leihUrl = $"{r.SessionUrl}/fahrzeuge/{sf}/stints/{leihStint}/setup";
        Assert.Contains("Leihkart", await (await tl.GetAsync(leihUrl)).FehlerAsync(HttpStatusCode.BadRequest));
        await (await tl.PutAsJsonAsync(leihUrl, new StintSetupSpeichernAnfrage(new Dictionary<Guid, string?>()))).FehlerAsync(HttpStatusCode.BadRequest);
        var vorlage = await app.SetupVorlageAnlegenAsync(leihkart, "X", new() { [kartFeld] = "1" });
        await (await tl.PostAsync($"{leihUrl}/vorlage/{vorlage}", null)).FehlerAsync(HttpStatusCode.BadRequest);
        // neuer Stint beim Leihkart übernimmt nichts
        var neu = await (await tl.PutAsJsonAsync($"{r.SessionUrl}/fahrzeuge/{sf}/stints", new StintsSpeichernAnfrage(
            [new(leihStint, 1, 1, null), new(null, 2, 2, null)]))).LesenAsync<SessionFahrzeugDto>();
        Assert.Equal(2, neu.Stints.Count);
    }

    [Fact]
    public async Task Session_Detail_liefert_plausible_Kennzahlen_je_Fahrzeug_und_Stint()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var tl = r.Teamleiter.Client;

        // Session mit Feld-Bestzeit als Text anlegen
        var session = await (await tl.PostAsJsonAsync($"{r.VeranstaltungUrl}/sessions", new SessionSpeichernAnfrage(
            SessionArt.Qualifying, "Quali", DateTime.UtcNow, "bewölkt", 18m, 25.5m, "trocken", FeldBestzeit: "1:00.000")))
            .LesenAsync<SessionDetailDto>(HttpStatusCode.Created);
        Assert.Equal(60_000, session.FeldBestzeitMs);
        await app.MitDb(async db => Assert.False((await db.Sessions.FindAsync(session.Id))!.Oeffentlich));
        await (await tl.PostAsJsonAsync($"{r.VeranstaltungUrl}/sessions", new SessionSpeichernAnfrage(
            SessionArt.Qualifying, null, DateTime.UtcNow, null, null, null, null, FeldBestzeit: "schnell"))).FehlerAsync(HttpStatusCode.BadRequest);
        var geaendert = await (await tl.PutAsJsonAsync($"{r.VeranstaltungUrl}/sessions/{session.Id}", new SessionSpeichernAnfrage(
            SessionArt.Rennen, "Lauf", DateTime.UtcNow, null, null, null, null, FeldBestzeitMs: 61_000))).LesenAsync<SessionDetailDto>();
        Assert.Equal((SessionArt.Rennen, 61_000), (geaendert.Art, geaendert.FeldBestzeitMs));

        var sfUrl = $"{r.VeranstaltungUrl}/sessions/{session.Id}/fahrzeuge";
        var sf = await (await tl.PostAsJsonAsync(sfUrl, new SessionFahrzeugAnlegenAnfrage(r.Kart))).LesenAsync<SessionFahrzeugDto>(HttpStatusCode.Created);
        await (await tl.PutAsJsonAsync($"{sfUrl}/{sf.Id}/runden", new RundenSpeichernAnfrage(
            [
                new(1, 70_000, false, UngueltigGrund.Outlap), new(2, 62_000), new(3, 61_000), new(4, 61_400),
                new(5, 61_100, false, UngueltigGrund.Dreher), new(6, 62_000), new(7, 61_500)
            ],
            [new(null, 1, 4, r.Fahrer.Id), new(null, 5, 7, r.Teamleiter.Id)]))).LesenAsync<SessionFahrzeugDto>();

        var detail = await (await tl.GetAsync($"{r.VeranstaltungUrl}/sessions/{session.Id}")).LesenAsync<SessionDetailDto>();
        Assert.True(detail.DarfBearbeiten);
        Assert.Equal(("Lauf", 61_000), (detail.Name, detail.FeldBestzeitMs));
        var f = Assert.Single(detail.Fahrzeuge);
        Assert.Equal("Kart 1", f.FahrzeugName);
        Assert.Equal(7, f.Runden.Count);
        Assert.Equal(UngueltigGrund.Dreher, f.Runden[4].Grund);

        // gültig: 62.0, 61.0, 61.4, 62.0, 61.5
        Assert.Equal(61_000, f.Kennzahlen.SchnellsteMs);
        Assert.Equal(3, f.Kennzahlen.SchnellsteRunde);
        Assert.Equal(5, f.Kennzahlen.AnzahlGueltig);
        Assert.Equal(61_580, f.Kennzahlen.DurchschnittBesteMs!.Value, 3);
        Assert.Equal(3, f.Kennzahlen.RundenImFenster);       // 61.0, 61.4 und 61.5 (≤ 0,5 s hinter Bestzeit)
        Assert.NotNull(f.Kennzahlen.KonstanzMs);
        Assert.Equal(0, f.AbstandZurFeldBestzeit!.Ms);

        Assert.Equal(2, f.Stints.Count);
        var s1 = f.Stints[0];
        Assert.Equal(("fahrer", 3, 61_000), (s1.FahrerName, s1.Kennzahlen.AnzahlGueltig, s1.Kennzahlen.SchnellsteMs));
        var s2 = f.Stints[1];
        Assert.Equal((r.Teamleiter.Id, 2, 61_500), (s2.FahrerBenutzerId!.Value, s2.Kennzahlen.AnzahlGueltig, s2.Kennzahlen.SchnellsteMs));
        Assert.Equal(250, s2.Kennzahlen.KonstanzMs!.Value, 3);
    }
}
