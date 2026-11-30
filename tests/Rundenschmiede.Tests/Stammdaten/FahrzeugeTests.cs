using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Stammdaten;

public class FahrzeugeTests
{
    [Fact]
    public async Task Org_Admin_legt_Fahrzeuge_je_Typ_an_und_liest_sie()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var wachau = await app.StreckeAnlegenAsync("Wachauring", "Melk");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var o = $"/api/organisationen/{org}/fahrzeuge";

        var leih = await (await chef.Client.PostAsJsonAsync(o, new FahrzeugSpeichernAnfrage(FahrzeugTyp.Leihkart, null, wachau, " 12 ",
            Klasse: "wird ignoriert"))).LesenAsync<FahrzeugDto>(HttpStatusCode.Created);
        Assert.Equal("Kart 12 (Wachauring)", leih.Name);
        Assert.Equal(("12", wachau, "Wachauring"), (leih.Kartnummer, leih.StreckeId!.Value, leih.StreckeName));
        Assert.Null(leih.Klasse);
        Assert.False(leih.HatSetup);

        var kart = await (await chef.Client.PostAsJsonAsync(o, new FahrzeugSpeichernAnfrage(FahrzeugTyp.EigenesKart, "Mein Kart",
            Klasse: "Rotax Max Junior", Chassis: "Tony Kart", Modell: "ignoriert", StreckeId: wachau))).LesenAsync<FahrzeugDto>(HttpStatusCode.Created);
        Assert.Equal(("Mein Kart", "Rotax Max Junior", "Tony Kart"), (kart.Name, kart.Klasse!, kart.Chassis!));
        Assert.Null(kart.Modell);
        Assert.Null(kart.StreckeId);
        Assert.True(kart.HatSetup);

        var auto = await (await chef.Client.PostAsJsonAsync(o, new FahrzeugSpeichernAnfrage(FahrzeugTyp.Auto, "Golf",
            Klasse: "TCR", Modell: "VW Golf GTI TCR", Chassis: "ignoriert"))).LesenAsync<FahrzeugDto>(HttpStatusCode.Created);
        Assert.Equal("VW Golf GTI TCR", auto.Modell);
        Assert.Null(auto.Chassis);

        Assert.Equal(3, (await (await chef.Client.GetAsync(o)).LesenAsync<List<FahrzeugDto>>()).Count);
        var nurAutos = await (await chef.Client.GetAsync($"{o}?typ=Auto")).LesenAsync<List<FahrzeugDto>>();
        Assert.Equal(auto.Id, Assert.Single(nurAutos).Id);
        var nurWachau = await (await chef.Client.GetAsync($"{o}?streckeId={wachau}")).LesenAsync<List<FahrzeugDto>>();
        Assert.Equal(leih.Id, Assert.Single(nurWachau).Id);
        Assert.Equal(kart, await (await chef.Client.GetAsync($"{o}/{kart.Id}")).LesenAsync<FahrzeugDto>());

        // Ändern: eigener Name beim Leihkart
        var geaendert = await (await chef.Client.PutAsJsonAsync($"{o}/{leih.Id}",
            new FahrzeugSpeichernAnfrage(FahrzeugTyp.Leihkart, "Schnelles Kart", wachau, "12"))).LesenAsync<FahrzeugDto>();
        Assert.Equal("Schnelles Kart", geaendert.Name);
    }

    [Fact]
    public async Task Validierung_je_Fahrzeugtyp()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var strecke = await app.StreckeAnlegenAsync("Wachauring");
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var privat = await app.StreckeAnlegenAsync("Meine Bahn", offiziell: false, erstelltVonId: chef.Id);
        var o = $"/api/organisationen/{org}/fahrzeuge";

        async Task<string> Fehler(FahrzeugSpeichernAnfrage a, HttpStatusCode code = HttpStatusCode.BadRequest) =>
            await (await chef.Client.PostAsJsonAsync(o, a)).FehlerAsync(code);

        // Leihkart: Strecke und Kartnummer Pflicht, Strecke muss offiziell existieren
        Assert.Contains("Strecke", await Fehler(new(FahrzeugTyp.Leihkart, null, null, "12")));
        Assert.Contains("Kartnummer", await Fehler(new(FahrzeugTyp.Leihkart, null, strecke, "  ")));
        Assert.Contains("Strecke", await Fehler(new(FahrzeugTyp.Leihkart, null, Guid.NewGuid(), "12")));
        Assert.Contains("offiziell", await Fehler(new(FahrzeugTyp.Leihkart, null, privat, "12")));
        // EigenesKart und Auto: Name Pflicht
        Assert.Contains("Namen", await Fehler(new(FahrzeugTyp.EigenesKart, " ", Klasse: "Rotax")));
        Assert.Contains("Namen", await Fehler(new(FahrzeugTyp.Auto, null, Modell: "Golf")));
        Assert.Contains("Fahrzeugtyp", await Fehler(new((FahrzeugTyp)99, "X")));
        Assert.Contains("höchstens", await Fehler(new(FahrzeugTyp.Auto, new string('x', 101))));

        // Doppeltes Leihkart
        await (await chef.Client.PostAsJsonAsync(o, new FahrzeugSpeichernAnfrage(FahrzeugTyp.Leihkart, null, strecke, "7")))
            .LesenAsync<FahrzeugDto>(HttpStatusCode.Created);
        await Fehler(new(FahrzeugTyp.Leihkart, "anderer Name", strecke, "7"), HttpStatusCode.Conflict);

        // Typ kann nicht gewechselt werden
        var kart = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Kart");
        Assert.Contains("Fahrzeugtyp", await (await chef.Client.PutAsJsonAsync($"{o}/{kart}",
            new FahrzeugSpeichernAnfrage(FahrzeugTyp.Auto, "Kart"))).FehlerAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Rechte_je_Rolle()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var team = await app.TeamAnlegenAsync(org);
        var strecke = await app.StreckeAnlegenAsync("Wachauring");
        var tl = await app.Benutzer("tl").Rolle(team, TeamRolle.Teamleiter).EinloggenAsync();
        var mech = await app.Benutzer("mech").Rolle(team, TeamRolle.Mechaniker).EinloggenAsync();
        var fahrer = await app.Benutzer("fahrer").Rolle(team, TeamRolle.Fahrer).EinloggenAsync();
        var mitglied = await app.Benutzer("mitglied").Mitglied(org).EinloggenAsync();
        var altTl = await app.Benutzer("alttl").Rolle(team, TeamRolle.Teamleiter, bis: TestDaten.Heute.AddDays(-1)).EinloggenAsync();
        var kuenftigTl = await app.Benutzer("neutl").Rolle(team, TeamRolle.Teamleiter, von: TestDaten.Heute.AddDays(1)).EinloggenAsync();
        var kart = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Kart");
        var o = $"/api/organisationen/{org}/fahrzeuge";
        var leihkart = new FahrzeugSpeichernAnfrage(FahrzeugTyp.Leihkart, null, strecke, "3");

        // Lesen: alle Mitglieder
        foreach (var k in new[] { tl, mech, fahrer, mitglied, altTl })
        {
            Assert.Single(await (await k.Client.GetAsync(o)).LesenAsync<List<FahrzeugDto>>());
            await (await k.Client.GetAsync($"{o}/{kart}")).LesenAsync<FahrzeugDto>();
        }

        // Teamleiter (heute aktiv) darf Leihkarts anlegen, aber sonst nichts
        await (await tl.Client.PostAsJsonAsync(o, leihkart)).LesenAsync<FahrzeugDto>(HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.PostAsJsonAsync(o, new FahrzeugSpeichernAnfrage(FahrzeugTyp.EigenesKart, "X"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.PostAsJsonAsync(o, new FahrzeugSpeichernAnfrage(FahrzeugTyp.Auto, "X"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.PutAsJsonAsync($"{o}/{kart}", new FahrzeugSpeichernAnfrage(FahrzeugTyp.EigenesKart, "Y"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.DeleteAsync($"{o}/{kart}")).StatusCode);

        // Mechaniker, Fahrer, einfaches Mitglied, früherer/künftiger Teamleiter: gar nichts anlegen
        foreach (var k in new[] { mech, fahrer, mitglied, altTl, kuenftigTl })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.PostAsJsonAsync(o, leihkart with { Kartnummer = "99" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await k.Client.DeleteAsync($"{o}/{kart}")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync(o)).StatusCode);
    }

    [Fact]
    public async Task Teamleiter_eines_geloeschten_Teams_darf_keine_Leihkarts_anlegen()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var team = await app.TeamAnlegenAsync(org);
        var strecke = await app.StreckeAnlegenAsync();
        var tl = await app.Benutzer("tl").Rolle(team, TeamRolle.Teamleiter).EinloggenAsync();
        await app.MitDb(async db => { db.Teams.Remove(await db.Teams.SingleAsync(t => t.Id == team)); await db.SaveChangesAsync(); });

        Assert.Equal(HttpStatusCode.Forbidden, (await tl.Client.PostAsJsonAsync($"/api/organisationen/{org}/fahrzeuge",
            new FahrzeugSpeichernAnfrage(FahrzeugTyp.Leihkart, null, strecke, "1"))).StatusCode);
    }

    [Fact]
    public async Task Fremde_Organisation_404()
    {
        using var app = new TestApp();
        var orgA = await app.OrganisationAnlegenAsync("A");
        var orgB = await app.OrganisationAnlegenAsync("B");
        var teamA = await app.TeamAnlegenAsync(orgA);
        var strecke = await app.StreckeAnlegenAsync();
        var chefA = await app.Benutzer("chefA").OrgAdmin(orgA).Rolle(teamA, TeamRolle.Teamleiter).EinloggenAsync();
        var kartB = await app.FahrzeugAnlegenAsync(orgB, FahrzeugTyp.EigenesKart, "B-Kart");
        var b = $"/api/organisationen/{orgB}/fahrzeuge";
        var a = $"/api/organisationen/{orgA}/fahrzeuge";

        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.GetAsync(b)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.GetAsync($"{b}/{kartB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.PostAsJsonAsync(b, new FahrzeugSpeichernAnfrage(FahrzeugTyp.Leihkart, null, strecke, "1"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.PutAsJsonAsync($"{b}/{kartB}", new FahrzeugSpeichernAnfrage(FahrzeugTyp.EigenesKart, "X"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.DeleteAsync($"{b}/{kartB}")).StatusCode);
        // Fahrzeug von B über die Route von A
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.GetAsync($"{a}/{kartB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.PutAsJsonAsync($"{a}/{kartB}", new FahrzeugSpeichernAnfrage(FahrzeugTyp.EigenesKart, "X"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.DeleteAsync($"{a}/{kartB}")).StatusCode);
        Assert.Empty(await (await chefA.Client.GetAsync(a)).LesenAsync<List<FahrzeugDto>>());

        // Gesperrte eigene Organisation: auch 404
        await app.MitDb(async db => { (await db.Organisationen.SingleAsync(o => o.Id == orgA)).Gesperrt = true; await db.SaveChangesAsync(); });
        Assert.Equal(HttpStatusCode.NotFound, (await chefA.Client.GetAsync(a)).StatusCode);
    }

    [Fact]
    public async Task Loeschen_ist_Soft_Delete_samt_Vorlagen_und_blockiert_bei_Sessions()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var team = await app.TeamAnlegenAsync(org);
        var strecke = await app.StreckeAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var kart = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Kart");
        var feld = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.EigenesKart, "Ritzel");
        var vorlage = await app.SetupVorlageAnlegenAsync(kart, "Regen", (feld, "11"));
        var o = $"/api/organisationen/{org}/fahrzeuge";

        Assert.Equal(HttpStatusCode.NoContent, (await chef.Client.DeleteAsync($"{o}/{kart}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await chef.Client.GetAsync($"{o}/{kart}")).StatusCode);
        Assert.Empty(await (await chef.Client.GetAsync(o)).LesenAsync<List<FahrzeugDto>>());
        await app.MitDb(async db =>
        {
            Assert.True((await db.Fahrzeuge.IgnoreQueryFilters().SingleAsync(f => f.Id == kart)).Geloescht);
            Assert.True((await db.SetupVorlagen.IgnoreQueryFilters().SingleAsync(v => v.Id == vorlage)).Geloescht);
            Assert.True((await db.SetupVorlageWerte.IgnoreQueryFilters().SingleAsync()).Geloescht);
        });

        // In einer Session eingetragen: 409
        var auto = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.Auto, "Auto");
        await app.MitDb(async db =>
        {
            var v = new Rundenschmiede.Api.Domain.Veranstaltung
            {
                TeamId = team, Name = "Rennen", StreckeId = strecke, Von = TestDaten.Heute, Bis = TestDaten.Heute,
            };
            var s = new Rundenschmiede.Api.Domain.Session { VeranstaltungId = v.Id, Datum = DateTime.UtcNow };
            db.Veranstaltungen.Add(v);
            db.Sessions.Add(s);
            db.SessionFahrzeuge.Add(new Rundenschmiede.Api.Domain.SessionFahrzeug { SessionId = s.Id, FahrzeugId = auto });
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.Conflict, (await chef.Client.DeleteAsync($"{o}/{auto}")).StatusCode);
    }
}
