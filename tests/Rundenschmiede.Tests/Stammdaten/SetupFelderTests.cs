using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Shared.Setup;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Stammdaten;

public class SetupFelderTests
{
    [Fact]
    public async Task Startvorlage_wird_genau_einmal_angelegt()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var andereOrg = await app.OrganisationAnlegenAsync("Andere");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}/setup-felder";

        // Gleichzeitige Aufrufe
        var antworten = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => chef.Client.GetAsync($"{o}?typ=EigenesKart")));
        foreach (var a in antworten)
            Assert.Equal(SetupStartvorlage.Kart.Count, (await a.LesenAsync<List<SetupFeldDto>>()).Count);
        var kart = await (await chef.Client.GetAsync($"{o}?typ=EigenesKart")).LesenAsync<List<SetupFeldDto>>();
        Assert.Equal(SetupStartvorlage.Kart.Select(f => f.Name), kart.Select(f => f.Name));
        Assert.Equal(kart.OrderBy(f => f.Reihenfolge).Select(f => f.Id), kart.Select(f => f.Id));
        var druck = kart.First(f => f.Name == "Reifendruck vorne kalt");
        Assert.Equal(("bar", "Reifen"), (druck.Einheit!, druck.Gruppe!));
        Assert.Equal("Zähne", kart.Single(f => f.Name == "Ritzel").Einheit);

        var auto = await (await chef.Client.GetAsync($"{o}?typ={(int)FahrzeugTyp.Auto}")).LesenAsync<List<SetupFeldDto>>();
        Assert.Equal(SetupStartvorlage.Auto.Count, auto.Count);
        Assert.All(auto, f => Assert.Equal(FahrzeugTyp.Auto, f.Fahrzeugtyp));
        Assert.Contains(auto, f => f.Name == "Luftdruck hinten rechts warm" && f.Einheit == "bar");

        await app.MitDb(async db =>
        {
            Assert.Equal(SetupStartvorlage.Kart.Count + SetupStartvorlage.Auto.Count, await db.SetupFelder.CountAsync(f => f.OrganisationId == org));
            Assert.Equal(0, await db.SetupFelder.CountAsync(f => f.OrganisationId == andereOrg));
        });

        // Alle gelöscht: die Startvorlage kommt nicht zurück
        foreach (var f in kart)
            Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"{o}/{f.Id}")).StatusCode);
        Assert.Empty(await (await chef.Client.GetAsync($"{o}?typ=EigenesKart")).LesenAsync<List<SetupFeldDto>>());
    }

    [Fact]
    public async Task Erstes_eigenes_Feld_kommt_nach_der_Startvorlage()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}/setup-felder";

        var neu = await (await chef.Client.PostAsJsonAsync(o, new SetupFeldAnlegenAnfrage(FahrzeugTyp.Auto, " Ballast ", "kg", "Gewicht")))
            .LesenAsync<SetupFeldDto>(HttpStatusCode.Created);
        var liste = await (await chef.Client.GetAsync($"{o}?typ=Auto")).LesenAsync<List<SetupFeldDto>>();
        Assert.Equal(SetupStartvorlage.Auto.Count + 1, liste.Count);
        Assert.Equal(neu, liste[^1]);
        Assert.Equal("Ballast", neu.Name);
    }

    [Fact]
    public async Task Org_Admin_bearbeitet_Felder()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}/setup-felder";
        var felder = await (await chef.Client.GetAsync($"{o}?typ=EigenesKart")).LesenAsync<List<SetupFeldDto>>();

        // Umbenennen, Einheit/Gruppe ändern
        var erstes = felder[0];
        var geaendert = await (await chef.Client.PutAsJsonAsync($"{o}/{erstes.Id}", new SetupFeldAendernAnfrage("Luftdruck VL", "psi", "Luft")))
            .LesenAsync<SetupFeldDto>();
        Assert.Equal(("Luftdruck VL", "psi", "Luft", erstes.Reihenfolge), (geaendert.Name, geaendert.Einheit!, geaendert.Gruppe!, geaendert.Reihenfolge));
        // Doppelter Name im selben Typ: 409 (ohne Groß-/Kleinschreibung)
        Assert.Equal(HttpStatusCode.Conflict, (await chef.Client.PutAsJsonAsync($"{o}/{felder[1].Id}", new SetupFeldAendernAnfrage("luftdruck vl", null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await chef.Client.PostAsJsonAsync(o, new SetupFeldAnlegenAnfrage(FahrzeugTyp.EigenesKart, "Ritzel", null, null))).StatusCode);
        // Gleicher Name in anderem Typ geht
        await (await chef.Client.PostAsJsonAsync(o, new SetupFeldAnlegenAnfrage(FahrzeugTyp.Auto, "Ritzel", null, null))).LesenAsync<SetupFeldDto>(HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync(o, new SetupFeldAnlegenAnfrage(FahrzeugTyp.EigenesKart, " ", null, null))).StatusCode);

        // Reihenfolge umdrehen
        var umgedreht = felder.Select(f => f.Id).Reverse().ToList();
        var neu = await (await chef.Client.PutAsJsonAsync($"{o}/reihenfolge", new SetupFeldReihenfolgeAnfrage(FahrzeugTyp.EigenesKart, umgedreht)))
            .LesenAsync<List<SetupFeldDto>>();
        Assert.Equal(umgedreht, neu.Select(f => f.Id));
        Assert.Equal(10, neu[0].Reihenfolge);
        // Unvollständige Liste: 400
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PutAsJsonAsync($"{o}/reihenfolge",
            new SetupFeldReihenfolgeAnfrage(FahrzeugTyp.EigenesKart, umgedreht.Skip(1).ToList()))).StatusCode);

        // Löschen ist Soft Delete, vorhandene Werte bleiben
        var kart = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Kart");
        var vorlage = await app.SetupVorlageAnlegenAsync(kart, "Trocken", (erstes.Id, "0,7"));
        Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"{o}/{erstes.Id}")).StatusCode);
        Assert.DoesNotContain(await (await chef.Client.GetAsync($"{o}?typ=EigenesKart")).LesenAsync<List<SetupFeldDto>>(), f => f.Id == erstes.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.DeleteAsync($"{o}/{erstes.Id}")).StatusCode);
        await app.MitDb(async db =>
        {
            Assert.True((await db.SetupFelder.IgnoreQueryFilters().SingleAsync(f => f.Id == erstes.Id)).Geloescht);
            var wert = await db.SetupVorlageWerte.SingleAsync(w => w.SetupVorlageId == vorlage);
            Assert.Equal(("0,7", false), (wert.Wert!, wert.Geloescht));
        });
    }

    [Fact]
    public async Task Leihkart_hat_kein_Setup()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}/setup-felder";

        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.GetAsync($"{o}?typ=Leihkart")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.GetAsync(o)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await chef.Client.PostAsJsonAsync(o, new SetupFeldAnlegenAnfrage(FahrzeugTyp.Leihkart, "X", null, null))).StatusCode);
        await app.MitDb(async db => Assert.Equal(0, await db.SetupFelder.CountAsync()));
    }

    [Fact]
    public async Task Rechte_je_Rolle_und_fremde_Organisation()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var fremd = await app.OrganisationAnlegenAsync("Fremd");
        var team = await app.TeamAnlegenAsync(org);
        var feld = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.Auto, "Flügel");
        var fremdesFeld = await app.SetupFeldAnlegenAsync(fremd, FahrzeugTyp.Auto, "Flügel");
        var tl = await app.Benutzer("tl").Rolle(team, TeamRolle.Teamleiter).EinloggenAsync();
        var mech = await app.Benutzer("mech").Rolle(team, TeamRolle.Mechaniker).EinloggenAsync();
        var fahrer = await app.Benutzer("fahrer").Rolle(team, TeamRolle.Fahrer).EinloggenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}/setup-felder";

        foreach (var k in new[] { tl, mech, fahrer })
        {
            Assert.Single(await (await k.Client.GetAsync($"{o}?typ=Auto")).LesenAsync<List<SetupFeldDto>>());
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.PostAsJsonAsync(o, new SetupFeldAnlegenAnfrage(FahrzeugTyp.Auto, "X", null, null))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.PutAsJsonAsync($"{o}/{feld}", new SetupFeldAendernAnfrage("X", null, null))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.PutAsJsonAsync($"{o}/reihenfolge", new SetupFeldReihenfolgeAnfrage(FahrzeugTyp.Auto, [feld]))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.DeleteAsync($"{o}/{feld}")).StatusCode);
        }

        var f = $"/api/organisationen/{fremd}/setup-felder";
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"{f}?typ=Auto")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.PostAsJsonAsync(f, new SetupFeldAnlegenAnfrage(FahrzeugTyp.Auto, "X", null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.DeleteAsync($"{f}/{fremdesFeld}")).StatusCode);
        // Feld der fremden Org über die eigene Route
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.PutAsJsonAsync($"{o}/{fremdesFeld}", new SetupFeldAendernAnfrage("X", null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.DeleteAsync($"{o}/{fremdesFeld}")).StatusCode);
        await app.MitDb(async db => Assert.Equal(0, await db.SetupFelder.CountAsync(x => x.OrganisationId == fremd && x.Id != fremdesFeld)));
    }
}
