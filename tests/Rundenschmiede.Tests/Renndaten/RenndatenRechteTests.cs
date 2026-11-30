using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Renndaten;

public class RenndatenRechteTests
{
    private static SessionSpeichernAnfrage NeueSession => new(SessionArt.Rennen, "Lauf 1", DateTime.UtcNow, "sonnig", 21.5m, 30m, null);

    [Fact]
    public async Task Teamleiter_legt_Veranstaltung_Session_Fahrzeug_Runden_und_Stints_an()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var tl = r.Teamleiter.Client;

        var v = await (await tl.PostAsJsonAsync(r.VeranstaltungenUrl,
            new VeranstaltungAnlegenAnfrage(r.Team, " Saisonauftakt ", r.Strecke, TestDaten.Heute, TestDaten.Heute.AddDays(2))))
            .LesenAsync<VeranstaltungDto>(HttpStatusCode.Created);
        Assert.Equal("Saisonauftakt", v.Name);
        Assert.Equal("Wachauring", v.StreckeName);
        Assert.True(v.DarfBearbeiten);
        Assert.True(v.DarfSetupsBearbeiten);

        var vUrl = $"{r.VeranstaltungenUrl}/{v.Id}";
        var s = await (await tl.PostAsJsonAsync($"{vUrl}/sessions", NeueSession)).LesenAsync<SessionDetailDto>(HttpStatusCode.Created);
        var sf = await (await tl.PostAsJsonAsync($"{vUrl}/sessions/{s.Id}/fahrzeuge", new SessionFahrzeugAnlegenAnfrage(r.Kart)))
            .LesenAsync<SessionFahrzeugDto>(HttpStatusCode.Created);
        var sfUrl = $"{vUrl}/sessions/{s.Id}/fahrzeuge/{sf.Id}";

        var gespeichert = await (await tl.PutAsJsonAsync($"{sfUrl}/runden", new RundenSpeichernAnfrage(
            [new(1, 70_000, false, UngueltigGrund.Outlap), new(2, 62_000), new(3, 61_500)],
            [new(null, 1, 3, r.Fahrer.Id)]))).LesenAsync<SessionFahrzeugDto>();
        Assert.Equal(3, gespeichert.Runden.Count);
        Assert.Equal("fahrer", Assert.Single(gespeichert.Stints).FahrerName);

        var geaendert = await (await tl.PutAsJsonAsync(vUrl,
            new VeranstaltungAendernAnfrage("Auftakt", r.Strecke, TestDaten.Heute, TestDaten.Heute))).LesenAsync<VeranstaltungDto>();
        Assert.Equal("Auftakt", geaendert.Name);
        Assert.Single(geaendert.Sessions);
        Assert.Equal(1, geaendert.Sessions[0].AnzahlFahrzeuge);
        Assert.Equal(3, geaendert.Sessions[0].AnzahlRunden);

        Assert.Equal(HttpStatusCode.NoContent, (await tl.DeleteAsync(vUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tl.GetAsync(vUrl)).StatusCode);
        await app.MitDb(async db =>
        {
            Assert.False(db.Runden.Any(x => x.SessionFahrzeugId == sf.Id));
            Assert.False(db.Stints.Any(x => x.SessionFahrzeugId == sf.Id));
            await Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Mechaniker_sieht_alles_bearbeitet_aber_nur_Setups()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var feld = await app.SetupFeldAnlegenAsync(r.Org, "Luftdruck vorne");
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000, 61_500);
        var stint = await app.StintAnlegenAsync(r.SessionFahrzeug, 1, 3, r.Fahrer.Id);
        var m = r.Mechaniker.Client;

        Assert.Single(await (await m.GetAsync(r.VeranstaltungenUrl)).LesenAsync<List<VeranstaltungListeDto>>());
        var v = await (await m.GetAsync(r.VeranstaltungUrl)).LesenAsync<VeranstaltungDto>();
        Assert.False(v.DarfBearbeiten);
        Assert.True(v.DarfSetupsBearbeiten);
        Assert.Equal(HttpStatusCode.OK, (await m.GetAsync(r.SessionUrl)).StatusCode);

        // Setups: ja
        var setup = await (await m.PutAsJsonAsync($"{r.StintUrl(stint)}/setup",
            new StintSetupSpeichernAnfrage(new Dictionary<Guid, string?> { [feld] = "0,6" }))).LesenAsync<StintSetupDto>();
        Assert.Equal("0,6", setup.Werte[feld]);

        // alles andere: 403
        await AllesAusserSetupVerbotenAsync(m, r, stint);
    }

    [Fact]
    public async Task Fahrer_sieht_nur_eigene_Veranstaltungen_und_darf_nichts_aendern()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await app.SetupFeldAnlegenAsync(r.Org, "Luftdruck vorne");
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000, 61_500);
        var f = r.Fahrer.Client;

        // noch keinen Stint gefahren: nichts sichtbar
        Assert.Empty(await (await f.GetAsync(r.VeranstaltungenUrl)).LesenAsync<List<VeranstaltungListeDto>>());
        Assert.Equal(HttpStatusCode.NotFound, (await f.GetAsync(r.VeranstaltungUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await f.GetAsync(r.SessionUrl)).StatusCode);

        var stint = await app.StintAnlegenAsync(r.SessionFahrzeug, 1, 3, r.Fahrer.Id);
        var andere = await app.VeranstaltungAnlegenAsync(r.Team, r.Strecke, "Andere");

        var liste = await (await f.GetAsync(r.VeranstaltungenUrl)).LesenAsync<List<VeranstaltungListeDto>>();
        Assert.Equal(r.Veranstaltung, Assert.Single(liste).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await f.GetAsync($"{r.VeranstaltungenUrl}/{andere}")).StatusCode);
        var v = await (await f.GetAsync(r.VeranstaltungUrl)).LesenAsync<VeranstaltungDto>();
        Assert.False(v.DarfBearbeiten);
        Assert.False(v.DarfSetupsBearbeiten);
        var detail = await (await f.GetAsync(r.SessionUrl)).LesenAsync<SessionDetailDto>();
        Assert.Equal(3, Assert.Single(detail.Fahrzeuge).Runden.Count);
        Assert.Equal(HttpStatusCode.OK, (await f.GetAsync($"{r.StintUrl(stint)}/setup")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await f.PutAsJsonAsync($"{r.StintUrl(stint)}/setup",
            new StintSetupSpeichernAnfrage(new Dictionary<Guid, string?>()))).StatusCode);
        await AllesAusserSetupVerbotenAsync(f, r, stint);
    }

    [Fact]
    public async Task Teamleiter_eines_anderen_Teams_sieht_nichts_und_darf_nichts_anlegen()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var teamB = await app.TeamAnlegenAsync(r.Org, "Team B");
        var tlB = await app.Benutzer("tlB").Rolle(teamB, TeamRolle.Teamleiter).EinloggenAsync();
        var c = tlB.Client;

        Assert.Empty(await (await c.GetAsync(r.VeranstaltungenUrl)).LesenAsync<List<VeranstaltungListeDto>>());
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync(r.VeranstaltungUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync(r.SessionUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PutAsJsonAsync($"{r.SfUrl}/runden", new RundenSpeichernAnfrage([]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync(r.VeranstaltungUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync(r.VeranstaltungenUrl,
            new VeranstaltungAnlegenAnfrage(r.Team, "X", r.Strecke, TestDaten.Heute, TestDaten.Heute))).StatusCode);

        // eigenes Team geht, Filter nach Team
        await (await c.PostAsJsonAsync(r.VeranstaltungenUrl,
            new VeranstaltungAnlegenAnfrage(teamB, "B-Rennen", r.Strecke, TestDaten.Heute, TestDaten.Heute))).LesenAsync<VeranstaltungDto>(HttpStatusCode.Created);
        Assert.Equal(2, (await (await r.Admin.Client.GetAsync(r.VeranstaltungenUrl)).LesenAsync<List<VeranstaltungListeDto>>()).Count);
        var nurB = await (await r.Admin.Client.GetAsync($"{r.VeranstaltungenUrl}?teamId={teamB}")).LesenAsync<List<VeranstaltungListeDto>>();
        Assert.Equal("B-Rennen", Assert.Single(nurB).Name);
    }

    [Fact]
    public async Task Fremde_Organisation_bekommt_ueberall_404()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync("a");
        var b = await app.RennSzenarioAsync("b");
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000);
        var stint = await app.StintAnlegenAsync(r.SessionFahrzeug, 1, 2);
        var fremd = b.Admin.Client;

        foreach (var url in new[] { r.VeranstaltungenUrl, r.VeranstaltungUrl, r.SessionUrl, $"{r.StintUrl(stint)}/setup" })
            Assert.Equal(HttpStatusCode.NotFound, (await fremd.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fremd.PutAsJsonAsync($"{r.SfUrl}/runden", new RundenSpeichernAnfrage([]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fremd.DeleteAsync(r.VeranstaltungUrl)).StatusCode);

        // Veranstaltung der Org A über die Route der eigenen Org B
        Assert.Equal(HttpStatusCode.NotFound, (await fremd.GetAsync($"{b.VeranstaltungenUrl}/{r.Veranstaltung}")).StatusCode);
        // Team der Org A in der eigenen Org B
        Assert.Equal(HttpStatusCode.NotFound, (await fremd.PostAsJsonAsync(b.VeranstaltungenUrl,
            new VeranstaltungAnlegenAnfrage(r.Team, "X", r.Strecke, TestDaten.Heute, TestDaten.Heute))).StatusCode);
        // Fahrzeug der Org A in eine Session der Org B
        Assert.Equal(HttpStatusCode.BadRequest, (await fremd.PostAsJsonAsync($"{b.SessionUrl}/fahrzeuge",
            new SessionFahrzeugAnlegenAnfrage(r.Kart))).StatusCode);
        // Fahrer der Org A in einem Stint der Org B
        await app.RundenAnlegenAsync(b.SessionFahrzeug, 62_000, 61_000);
        Assert.Equal(HttpStatusCode.BadRequest, (await fremd.PostAsJsonAsync($"{b.SfUrl}/stints",
            new StintSpeichernAnfrage(1, 2, r.Fahrer.Id))).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync(r.VeranstaltungenUrl)).StatusCode);
    }

    [Fact]
    public async Task Ehemaliger_Teamleiter_sieht_noch_darf_aber_nicht_mehr_bearbeiten()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var alt = await app.Benutzer("alt").Rolle(r.Team, TeamRolle.Teamleiter, TestDaten.Heute.AddYears(-1), TestDaten.Heute.AddDays(-30)).EinloggenAsync();
        var frueher = await app.VeranstaltungAnlegenAsync(r.Team, r.Strecke, "Früher", TestDaten.Heute.AddDays(-60));

        Assert.Equal(HttpStatusCode.OK, (await alt.Client.GetAsync($"{r.VeranstaltungenUrl}/{frueher}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await alt.Client.PostAsJsonAsync($"{r.VeranstaltungenUrl}/{frueher}/sessions", NeueSession)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alt.Client.GetAsync(r.VeranstaltungUrl)).StatusCode);
    }

    [Fact]
    public async Task Veranstaltung_braucht_offizielle_Strecke_und_gueltigen_Zeitraum()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var privat = await app.StreckeAnlegenAsync("Privat", offiziell: false);
        var tl = r.Teamleiter.Client;

        Assert.Contains("offiziell", await (await tl.PostAsJsonAsync(r.VeranstaltungenUrl,
            new VeranstaltungAnlegenAnfrage(r.Team, "X", privat, TestDaten.Heute, TestDaten.Heute))).FehlerAsync(HttpStatusCode.BadRequest));
        await (await tl.PostAsJsonAsync(r.VeranstaltungenUrl,
            new VeranstaltungAnlegenAnfrage(r.Team, "X", Guid.NewGuid(), TestDaten.Heute, TestDaten.Heute))).FehlerAsync(HttpStatusCode.BadRequest);
        await (await tl.PostAsJsonAsync(r.VeranstaltungenUrl,
            new VeranstaltungAnlegenAnfrage(r.Team, "X", r.Strecke, TestDaten.Heute, TestDaten.Heute.AddDays(-1)))).FehlerAsync(HttpStatusCode.BadRequest);
        await (await tl.PostAsJsonAsync(r.VeranstaltungenUrl,
            new VeranstaltungAnlegenAnfrage(r.Team, " ", r.Strecke, TestDaten.Heute, TestDaten.Heute))).FehlerAsync(HttpStatusCode.BadRequest);
    }

    /// <summary>Alle Änderungen außer Setups müssen 403 liefern.</summary>
    private static async Task AllesAusserSetupVerbotenAsync(HttpClient c, RennSzenario r, Guid stint)
    {
        var antworten = new List<HttpResponseMessage>
        {
            await c.PostAsJsonAsync(r.VeranstaltungenUrl, new VeranstaltungAnlegenAnfrage(r.Team, "X", r.Strecke, TestDaten.Heute, TestDaten.Heute)),
            await c.PutAsJsonAsync(r.VeranstaltungUrl, new VeranstaltungAendernAnfrage("X", r.Strecke, TestDaten.Heute, TestDaten.Heute)),
            await c.DeleteAsync(r.VeranstaltungUrl),
            await c.PostAsJsonAsync($"{r.VeranstaltungUrl}/sessions", NeueSession),
            await c.PutAsJsonAsync(r.SessionUrl, NeueSession),
            await c.DeleteAsync(r.SessionUrl),
            await c.PostAsJsonAsync($"{r.SessionUrl}/fahrzeuge", new SessionFahrzeugAnlegenAnfrage(r.Kart)),
            await c.DeleteAsync(r.SfUrl),
            await c.PostAsJsonAsync($"{r.SfUrl}/runden/vorschau", new RundenVorschauAnfrage("1:02.000")),
            await c.PutAsJsonAsync($"{r.SfUrl}/runden", new RundenSpeichernAnfrage([new(1, 62_000)])),
            await c.PutAsJsonAsync($"{r.SfUrl}/runden/1", new RundeAendernAnfrage(Gueltig: false)),
            await c.PutAsJsonAsync($"{r.SfUrl}/stints", new StintsSpeichernAnfrage([])),
            await c.PostAsJsonAsync($"{r.SfUrl}/stints", new StintSpeichernAnfrage(1, 1, null)),
            await c.PutAsJsonAsync(r.StintUrl(stint), new StintSpeichernAnfrage(1, 1, null)),
            await c.DeleteAsync(r.StintUrl(stint)),
        };
        foreach (var a in antworten)
            Assert.True(a.StatusCode == HttpStatusCode.Forbidden,
                $"{a.RequestMessage!.Method} {a.RequestMessage.RequestUri}: {(int)a.StatusCode} {await a.Content.ReadAsStringAsync()}");
    }
}
