using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Renndaten;

public class RundenUndStintsTests
{
    private const string Text = """
        1:10.500
        1:02.100
        1:01.900
        1:02.300
        1:35.000
        1:08.000
        1:02.000
        1:01.800
        1:02.200
        """;

    private static async Task<int> AnzahlRundenAsync(TestApp app, Guid sf, bool mitGeloeschten = false)
    {
        var n = 0;
        await app.MitDb(async db => n = await (mitGeloeschten ? db.Runden.IgnoreQueryFilters() : db.Runden)
            .CountAsync(r => r.SessionFahrzeugId == sf));
        return n;
    }

    [Fact]
    public async Task Vorschau_aus_Text_schlaegt_Stints_und_ungueltige_Runden_vor_und_speichert_nichts()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();

        var v = await (await r.Teamleiter.Client.PostAsJsonAsync($"{r.SfUrl}/runden/vorschau",
            new RundenVorschauAnfrage(Text + "\nquatsch"))).LesenAsync<RundenVorschauDto>();

        Assert.Equal(9, v.Runden.Count);
        Assert.Equal(10, Assert.Single(v.Fehler).Zeile);
        Assert.Equal([5], v.BoxenRunden);
        Assert.Equal(2, v.Stints.Count);
        Assert.Equal((1, 5), (v.Stints[0].VonRunde, v.Stints[0].BisRunde));
        Assert.Equal((6, 9), (v.Stints[1].VonRunde, v.Stints[1].BisRunde));
        Assert.Equal(UngueltigGrund.Outlap, v.Runden[0].Grund);
        Assert.Equal(UngueltigGrund.Box, v.Runden[4].Grund);
        Assert.Equal(UngueltigGrund.Outlap, v.Runden[5].Grund);
        Assert.True(v.Runden[5].Vorgeschlagen);
        Assert.True(v.Runden[1].Gueltig);
        Assert.Equal(61_800, v.Kennzahlen.SchnellsteMs);
        Assert.Equal(6, v.Kennzahlen.AnzahlGueltig);

        Assert.Equal(0, await AnzahlRundenAsync(app, r.SessionFahrzeug, mitGeloeschten: true));
        await app.MitDb(async db => Assert.Equal(0, await db.Stints.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task Vorschau_aus_Rundenliste_meldet_Fehler_und_behaelt_Markierungen()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();

        var v = await (await r.Teamleiter.Client.PostAsJsonAsync($"{r.SfUrl}/runden/vorschau", new RundenVorschauAnfrage(null,
            [new(1, 70_000), new(2, 62_000), new(3, 61_000, false, UngueltigGrund.Dreher), new(3, 61_500), new(4, 5)])))
            .LesenAsync<RundenVorschauDto>();

        Assert.Equal([1, 2, 3], v.Runden.Select(x => x.Nummer));
        Assert.Equal(2, v.Fehler.Count);
        Assert.Equal(UngueltigGrund.Dreher, v.Runden[2].Grund);
        Assert.False(v.Runden[2].Vorgeschlagen);
        Assert.Equal(UngueltigGrund.Outlap, v.Runden[0].Grund);
        Assert.Equal(0, await AnzahlRundenAsync(app, r.SessionFahrzeug, mitGeloeschten: true));
    }

    [Fact]
    public async Task Runden_speichern_ersetzt_die_bisherigen_per_Soft_Delete()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 63_000, 62_000, 61_000, 61_500, 62_500);

        var dto = await (await r.Teamleiter.Client.PutAsJsonAsync($"{r.SfUrl}/runden", new RundenSpeichernAnfrage(
            [new(3, 60_500), new(1, 70_000, false), new(2, 61_000, true, UngueltigGrund.Gelb)]))).LesenAsync<SessionFahrzeugDto>();

        Assert.Equal([1, 2, 3], dto.Runden.Select(x => x.Nummer));
        Assert.Equal(UngueltigGrund.Sonstiges, dto.Runden[0].Grund);   // ungültig ohne Grund
        Assert.Null(dto.Runden[1].Grund);                              // gültig: Grund wird ignoriert
        Assert.Equal(60_500, dto.Kennzahlen.SchnellsteMs);
        Assert.Equal(3, await AnzahlRundenAsync(app, r.SessionFahrzeug));
        Assert.Equal(8, await AnzahlRundenAsync(app, r.SessionFahrzeug, mitGeloeschten: true));
    }

    [Fact]
    public async Task Runden_speichern_mit_Stints_und_Pruefungen()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var tl = r.Teamleiter.Client;
        var url = $"{r.SfUrl}/runden";
        List<RundeEingabeDto> runden = [new(1, 70_000), new(2, 62_000), new(3, 61_000), new(4, 61_500)];

        var dto = await (await tl.PutAsJsonAsync(url, new RundenSpeichernAnfrage(runden,
            [new(null, 1, 2, r.Fahrer.Id), new(null, 3, 4, r.Teamleiter.Id, "Regen")]))).LesenAsync<SessionFahrzeugDto>();
        Assert.Equal(2, dto.Stints.Count);
        Assert.Equal(61_000, dto.Stints[1].Kennzahlen.SchnellsteMs);
        Assert.Equal("Regen", dto.Stints[1].Notizen);

        // ohne Stints: bisherige bleiben, müssen aber passen
        Assert.Contains("passen nicht", await (await tl.PutAsJsonAsync(url, new RundenSpeichernAnfrage(runden.Take(3).ToList())))
            .FehlerAsync(HttpStatusCode.BadRequest));
        dto = await (await tl.PutAsJsonAsync(url, new RundenSpeichernAnfrage(runden.Select(x => x with { ZeitMs = x.ZeitMs + 100 }).ToList())))
            .LesenAsync<SessionFahrzeugDto>();
        Assert.Equal(2, dto.Stints.Count);
        Assert.Equal(4, await AnzahlRundenAsync(app, r.SessionFahrzeug));

        // ungültige Eingaben
        await (await tl.PutAsJsonAsync(url, new RundenSpeichernAnfrage([new(1, 62_000), new(1, 62_000)]))).FehlerAsync(HttpStatusCode.BadRequest);
        await (await tl.PutAsJsonAsync(url, new RundenSpeichernAnfrage([new(0, 62_000)]))).FehlerAsync(HttpStatusCode.BadRequest);
        await (await tl.PutAsJsonAsync(url, new RundenSpeichernAnfrage([new(1, 500)]))).FehlerAsync(HttpStatusCode.BadRequest);
        Assert.Equal(4, await AnzahlRundenAsync(app, r.SessionFahrzeug));
    }

    [Fact]
    public async Task Einzelne_Runde_umschalten_und_Zeit_korrigieren()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000, 61_500);
        var tl = r.Teamleiter.Client;

        var dto = await (await tl.PutAsJsonAsync($"{r.SfUrl}/runden/2", new RundeAendernAnfrage(Grund: UngueltigGrund.Dreher))).LesenAsync<SessionFahrzeugDto>();
        Assert.False(dto.Runden[1].Gueltig);
        Assert.Equal(UngueltigGrund.Dreher, dto.Runden[1].Grund);
        Assert.Equal(61_500, dto.Kennzahlen.SchnellsteMs);

        dto = await (await tl.PutAsJsonAsync($"{r.SfUrl}/runden/2", new RundeAendernAnfrage(Gueltig: true, Zeit: "1:00.9"))).LesenAsync<SessionFahrzeugDto>();
        Assert.True(dto.Runden[1].Gueltig);
        Assert.Null(dto.Runden[1].Grund);
        Assert.Equal(60_900, dto.Runden[1].ZeitMs);

        await (await tl.PutAsJsonAsync($"{r.SfUrl}/runden/2", new RundeAendernAnfrage(Zeit: "abc"))).FehlerAsync(HttpStatusCode.BadRequest);
        await (await tl.PutAsJsonAsync($"{r.SfUrl}/runden/9", new RundeAendernAnfrage(Gueltig: false))).FehlerAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Stints_duerfen_sich_nicht_ueberlappen_und_muessen_in_den_Runden_liegen()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000, 61_500, 61_200, 61_300, 61_400);
        var tl = r.Teamleiter.Client;
        var url = $"{r.SfUrl}/stints";

        Assert.Contains("überlappen", await (await tl.PutAsJsonAsync(url, new StintsSpeichernAnfrage(
            [new(null, 1, 3, null), new(null, 3, 6, null)]))).FehlerAsync(HttpStatusCode.BadRequest));
        Assert.Contains("außerhalb", await (await tl.PutAsJsonAsync(url, new StintsSpeichernAnfrage(
            [new(null, 1, 7, null)]))).FehlerAsync(HttpStatusCode.BadRequest));
        await (await tl.PutAsJsonAsync(url, new StintsSpeichernAnfrage([new(null, 4, 2, null)]))).FehlerAsync(HttpStatusCode.BadRequest);

        var erster = await (await tl.PostAsJsonAsync(url, new StintSpeichernAnfrage(1, 3, r.Fahrer.Id))).LesenAsync<StintDto>(HttpStatusCode.Created);
        Assert.Equal("fahrer", erster.FahrerName);
        Assert.Equal(61_000, erster.Kennzahlen.SchnellsteMs);
        Assert.Contains("überlappen", await (await tl.PostAsJsonAsync(url, new StintSpeichernAnfrage(2, 4, null))).FehlerAsync(HttpStatusCode.BadRequest));
        var zweiter = await (await tl.PostAsJsonAsync(url, new StintSpeichernAnfrage(4, 6, null))).LesenAsync<StintDto>(HttpStatusCode.Created);
        Assert.Contains("überlappen", await (await tl.PutAsJsonAsync(r.StintUrl(zweiter.Id), new StintSpeichernAnfrage(3, 6, null)))
            .FehlerAsync(HttpStatusCode.BadRequest));

        // ändern und löschen
        var geaendert = await (await tl.PutAsJsonAsync(r.StintUrl(zweiter.Id), new StintSpeichernAnfrage(5, 6, r.Teamleiter.Id))).LesenAsync<StintDto>();
        Assert.Equal((5, "tl"), (geaendert.VonRunde, geaendert.FahrerName));
        Assert.Equal(HttpStatusCode.NoContent, (await tl.DeleteAsync(r.StintUrl(erster.Id))).StatusCode);
        var detail = await (await tl.GetAsync(r.SessionUrl)).LesenAsync<SessionDetailDto>();
        Assert.Equal(zweiter.Id, Assert.Single(detail.Fahrzeuge[0].Stints).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await tl.DeleteAsync(r.StintUrl(erster.Id))).StatusCode);
    }

    [Fact]
    public async Task Stints_ohne_Runden_sind_nicht_erlaubt()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await (await r.Teamleiter.Client.PostAsJsonAsync($"{r.SfUrl}/stints", new StintSpeichernAnfrage(1, 1, null)))
            .FehlerAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Fahrer_muss_Mitglied_der_Organisation_sein_Teamrolle_ist_nicht_noetig()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000, 61_500);
        var gast = await app.Benutzer("gast").Mitglied(r.Org).AnlegenAsync();       // ohne Team-Rolle
        var fremd = await app.Benutzer("fremd").AnlegenAsync();                      // in keiner Organisation
        var url = $"{r.SfUrl}/stints";

        Assert.Contains("Mitglied", await (await r.Teamleiter.Client.PostAsJsonAsync(url, new StintSpeichernAnfrage(1, 3, fremd)))
            .FehlerAsync(HttpStatusCode.BadRequest));
        await (await r.Teamleiter.Client.PostAsJsonAsync(url, new StintSpeichernAnfrage(1, 3, Guid.NewGuid()))).FehlerAsync(HttpStatusCode.BadRequest);
        var st = await (await r.Teamleiter.Client.PostAsJsonAsync(url, new StintSpeichernAnfrage(1, 3, gast))).LesenAsync<StintDto>(HttpStatusCode.Created);
        Assert.Equal("gast", st.FahrerName);
    }

    [Fact]
    public async Task Fahrzeug_der_Session_hinzufuegen_und_entfernen()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var leihkart = await app.FahrzeugAnlegenAsync(r.Org, FahrzeugTyp.Leihkart, "Kart 12");
        var tl = r.Teamleiter.Client;
        var url = $"{r.SessionUrl}/fahrzeuge";

        var sf = await (await tl.PostAsJsonAsync(url, new SessionFahrzeugAnlegenAnfrage(leihkart))).LesenAsync<SessionFahrzeugDto>(HttpStatusCode.Created);
        Assert.Equal(FahrzeugTyp.Leihkart, sf.FahrzeugTyp);
        await (await tl.PostAsJsonAsync(url, new SessionFahrzeugAnlegenAnfrage(leihkart))).FehlerAsync(HttpStatusCode.Conflict);
        await (await tl.PostAsJsonAsync(url, new SessionFahrzeugAnlegenAnfrage(Guid.NewGuid()))).FehlerAsync(HttpStatusCode.BadRequest);
        Assert.Equal(2, (await (await tl.GetAsync(r.SessionUrl)).LesenAsync<SessionDetailDto>()).Fahrzeuge.Count);

        await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_000);
        Assert.Equal(HttpStatusCode.NoContent, (await tl.DeleteAsync(r.SfUrl)).StatusCode);
        Assert.Equal(0, await AnzahlRundenAsync(app, r.SessionFahrzeug));
        Assert.Equal(sf.Id, Assert.Single((await (await tl.GetAsync(r.SessionUrl)).LesenAsync<SessionDetailDto>()).Fahrzeuge).Id);
    }
}
