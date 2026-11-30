using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Stammdaten;

public class SetupVorlagenTests
{
    private static string Pfad(Guid org, Guid fahrzeug) => $"/api/organisationen/{org}/fahrzeuge/{fahrzeug}/setup-vorlagen";

    [Fact]
    public async Task Vorlage_anlegen_lesen_aendern_loeschen()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var kart = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Kart");
        var ritzel = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Ritzel");
        var druck = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Druck");
        var achse = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Achse");
        var p = Pfad(org, kart);

        var v = await (await chef.Client.PostAsJsonAsync(p, new SetupVorlageSpeichernAnfrage(" Standard Regen ",
            new Dictionary<Guid, string?> { [ritzel] = " 11 ", [druck] = "0,6", [achse] = "  " }))).LesenAsync<SetupVorlageDto>(HttpStatusCode.Created);
        Assert.Equal("Standard Regen", v.Name);
        Assert.Equal(new Dictionary<Guid, string?> { [ritzel] = "11", [druck] = "0,6" }, v.Werte);

        var gelesen = await (await chef.Client.GetAsync($"{p}/{v.Id}")).LesenAsync<SetupVorlageDto>();
        Assert.Equal(v.Werte, gelesen.Werte);
        Assert.Equal(v.Id, Assert.Single(await (await chef.Client.GetAsync(p)).LesenAsync<List<SetupVorlageKurzDto>>()).Id);

        // Ändern ersetzt alle Werte
        var geaendert = await (await chef.Client.PutAsJsonAsync($"{p}/{v.Id}", new SetupVorlageSpeichernAnfrage("Regen nass",
            new Dictionary<Guid, string?> { [ritzel] = "12", [achse] = "weich" }))).LesenAsync<SetupVorlageDto>();
        Assert.Equal("Regen nass", geaendert.Name);
        Assert.Equal(new Dictionary<Guid, string?> { [ritzel] = "12", [achse] = "weich" }, geaendert.Werte);
        await app.MitDb(async db => Assert.Equal(2, await db.SetupVorlageWerte.CountAsync(w => w.SetupVorlageId == v.Id)));

        // Doppelter Name: 409
        Assert.Equal(HttpStatusCode.Conflict, (await chef.Client.PostAsJsonAsync(p, new SetupVorlageSpeichernAnfrage("regen NASS", null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync(p, new SetupVorlageSpeichernAnfrage(" ", null))).StatusCode);

        // Gelöschtes Feld: Wert bleibt in der DB, wird aber nicht mehr geliefert und beim Ändern nicht angefasst
        await app.MitDb(async db => { db.SetupFelder.Remove(await db.SetupFelder.SingleAsync(f => f.Id == achse)); await db.SaveChangesAsync(); });
        var ohneAchse = await (await chef.Client.PutAsJsonAsync($"{p}/{v.Id}", new SetupVorlageSpeichernAnfrage("Regen nass",
            new Dictionary<Guid, string?> { [ritzel] = "12" }))).LesenAsync<SetupVorlageDto>();
        Assert.Equal(new Dictionary<Guid, string?> { [ritzel] = "12" }, ohneAchse.Werte);
        await app.MitDb(async db => Assert.Equal("weich", (await db.SetupVorlageWerte.SingleAsync(w => w.SetupFeldId == achse)).Wert));

        Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"{p}/{v.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"{p}/{v.Id}")).StatusCode);
        Assert.Empty(await (await chef.Client.GetAsync(p)).LesenAsync<List<SetupVorlageKurzDto>>());
    }

    [Fact]
    public async Task Werte_nur_fuer_passende_Felder()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var fremd = await app.OrganisationAnlegenAsync("Fremd");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var kart = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Kart");
        var kartFeld = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Ritzel");
        var autoFeld = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.Auto, "Flügel");
        var fremdesFeld = await app.SetupFeldAnlegenAsync(fremd, FahrzeugTyp.EigenesKart, "Ritzel");
        var geloeschtesFeld = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Alt");
        await app.MitDb(async db => { db.SetupFelder.Remove(await db.SetupFelder.SingleAsync(f => f.Id == geloeschtesFeld)); await db.SaveChangesAsync(); });
        var p = Pfad(org, kart);

        foreach (var falsch in new[] { autoFeld, fremdesFeld, geloeschtesFeld, Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync(p, new SetupVorlageSpeichernAnfrage("V",
                new Dictionary<Guid, string?> { [kartFeld] = "11", [falsch] = "x" }))).StatusCode);

        var v = await (await chef.Client.PostAsJsonAsync(p, new SetupVorlageSpeichernAnfrage("V",
            new Dictionary<Guid, string?> { [kartFeld] = "11" }))).LesenAsync<SetupVorlageDto>(HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PutAsJsonAsync($"{p}/{v.Id}", new SetupVorlageSpeichernAnfrage("V",
            new Dictionary<Guid, string?> { [autoFeld] = "3" }))).StatusCode);
        await app.MitDb(async db => Assert.Equal(1, await db.SetupVorlageWerte.CountAsync()));
    }

    [Fact]
    public async Task Leihkart_hat_keine_Vorlagen()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var strecke = await app.StreckeAnlegenAsync();
        var leih = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.Leihkart, streckeId: strecke, kartnummer: "5");

        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.GetAsync(Pfad(org, leih))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync(Pfad(org, leih), new SetupVorlageSpeichernAnfrage("V", null))).StatusCode);
    }

    [Fact]
    public async Task Rechte_je_Rolle_und_fremde_Organisation()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var fremd = await app.OrganisationAnlegenAsync("Fremd");
        var team = await app.TeamAnlegenAsync(org);
        var auto = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.Auto, "Auto");
        var fremdesAuto = await app.FahrzeugAnlegenAsync(fremd, FahrzeugTyp.Auto, "Fremdes Auto");
        var fremdeVorlage = await app.SetupVorlageAnlegenAsync(fremdesAuto, "Fremd");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var tl = await app.Benutzer("tl").Rolle(team, TeamRolle.Teamleiter).EinloggenAsync();
        var mech = await app.Benutzer("mech").Rolle(team, TeamRolle.Mechaniker).EinloggenAsync();
        var fahrer = await app.Benutzer("fahrer").Rolle(team, TeamRolle.Fahrer).EinloggenAsync();
        var altMech = await app.Benutzer("altmech").Rolle(team, TeamRolle.Mechaniker, bis: TestDaten.Heute.AddDays(-1)).EinloggenAsync();
        var p = Pfad(org, auto);

        // Org-Admin, Teamleiter, Mechaniker dürfen bearbeiten
        foreach (var (k, i) in new[] { chef, tl, mech }.Select((k, i) => (k, i)))
        {
            var v = await (await k.Client.PostAsJsonAsync(p, new SetupVorlageSpeichernAnfrage($"V{i}", null))).LesenAsync<SetupVorlageDto>(HttpStatusCode.Created);
            await (await k.Client.PutAsJsonAsync($"{p}/{v.Id}", new SetupVorlageSpeichernAnfrage($"V{i}b", null))).LesenAsync<SetupVorlageDto>();
        }
        var vorlage = (await (await chef.Client.GetAsync(p)).LesenAsync<List<SetupVorlageKurzDto>>())[0].Id;
        Assert.Equal(HttpStatusCode.NoContent, (await mech.Client.DeleteAsync($"{p}/{vorlage}")).StatusCode);

        // Fahrer und frühere Mechaniker: nur lesen
        foreach (var k in new[] { fahrer, altMech })
        {
            var liste = await (await k.Client.GetAsync(p)).LesenAsync<List<SetupVorlageKurzDto>>();
            Assert.Equal(2, liste.Count);
            await (await k.Client.GetAsync($"{p}/{liste[0].Id}")).LesenAsync<SetupVorlageDto>();
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.PostAsJsonAsync(p, new SetupVorlageSpeichernAnfrage("X", null))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.PutAsJsonAsync($"{p}/{liste[0].Id}", new SetupVorlageSpeichernAnfrage("X", null))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.DeleteAsync($"{p}/{liste[0].Id}")).StatusCode);
        }

        // Fremde Organisation und fremdes Fahrzeug über die eigene Route: 404
        var f = Pfad(fremd, fremdesAuto);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync(f)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"{f}/{fremdeVorlage}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.PostAsJsonAsync(f, new SetupVorlageSpeichernAnfrage("X", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.DeleteAsync($"{f}/{fremdeVorlage}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync(Pfad(org, fremdesAuto))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.DeleteAsync($"{Pfad(org, fremdesAuto)}/{fremdeVorlage}")).StatusCode);
        // Vorlage eines anderen Fahrzeugs über das eigene Fahrzeug
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"{p}/{fremdeVorlage}")).StatusCode);
    }
}
