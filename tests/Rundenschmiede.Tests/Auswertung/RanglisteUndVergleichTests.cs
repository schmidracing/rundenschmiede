using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Auswertung;

public class RanglisteUndVergleichTests
{
    private static string Basis(RennSzenario r) => $"/api/organisationen/{r.Org}/auswertung";
    private static string V(RennSzenario r, Guid vId) => $"{Basis(r)}/veranstaltungen/{vId}";

    [Fact]
    public async Task Rangliste_nach_Fahrer_mit_Kennzahlen_und_Abstaenden_ungueltige_Runden_zaehlen_nicht()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await app.MitDb(async db => { db.Sessions.Single(s => s.Id == r.Session).FeldBestzeitMs = 60_000; await db.SaveChangesAsync(); });
        var kart2 = await app.FahrzeugAnlegenAsync(r.Org, name: "Kart 2");
        var fahrer2 = await app.Benutzer("fahrer2").Rolle(r.Team, TeamRolle.Fahrer).EinloggenAsync();
        await app.FahrtAnlegenAsync(r.Session, r.Kart, r.Fahrer.Id, 61_000, 61_200, -59_000, 61_400);
        await app.FahrtAnlegenAsync(r.Session, kart2, fahrer2.Id, 62_000, 62_500);

        var liste = await (await r.Teamleiter.Client.GetAsync($"{V(r, r.Veranstaltung)}/rangliste?art=Fahrer"))
            .LesenAsync<RanglisteDto>();
        Assert.Equal(60_000, liste.FeldBestzeitMs);
        Assert.Equal(2, liste.Zeilen.Count);

        var erster = liste.Zeilen[0];
        Assert.Equal(r.Fahrer.Id, erster.Id);
        Assert.Equal(1, erster.Platz);
        Assert.Equal(61_000, erster.Kennzahlen.SchnellsteMs);   // ungültige 59,000 zählt nicht
        Assert.Equal(3, erster.Kennzahlen.AnzahlGueltig);
        Assert.Equal(0, erster.AbstandZumSchnellsten!.Ms);
        Assert.Equal(1_000, erster.AbstandZurFeldBestzeit!.Ms);
        Assert.Equal(1000 * 100.0 / 60_000, erster.AbstandZurFeldBestzeit.Prozent, 6);
        Assert.Equal(61_200, erster.Kennzahlen.DurchschnittBesteMs!.Value, 6);

        var zweiter = liste.Zeilen[1];
        Assert.Equal(2, zweiter.Platz);
        Assert.Equal("fahrer2", zweiter.Name);
        Assert.Equal(1_000, zweiter.AbstandZumSchnellsten!.Ms);
        Assert.Equal(1000 * 100.0 / 61_000, zweiter.AbstandZumSchnellsten.Prozent, 6);
        Assert.Equal(62_250, zweiter.Kennzahlen.DurchschnittBesteMs!.Value, 6);
        Assert.True(zweiter.Kennzahlen.DurchschnittBesteUnvollstaendig);
        Assert.Equal(2, zweiter.Kennzahlen.RundenImFenster);    // 62,500 liegt genau auf der 500-ms-Grenze

        // Nach Fahrzeug und nach Stint; der Fahrer sieht seine eigene Veranstaltung
        var fahrzeuge = await (await r.Fahrer.Client.GetAsync($"{V(r, r.Veranstaltung)}/rangliste?art=Fahrzeug")).LesenAsync<RanglisteDto>();
        Assert.Equal([r.Kart, kart2], fahrzeuge.Zeilen.Select(z => z.Id));
        Assert.True(fahrzeuge.Zeilen[0].IchSelbst);
        Assert.False(fahrzeuge.Zeilen[1].IchSelbst);
        var stints = await (await r.Fahrer.Client.GetAsync($"{V(r, r.Veranstaltung)}/rangliste?art=Stint&sessionId={r.Session}"))
            .LesenAsync<RanglisteDto>();
        Assert.Equal(2, stints.Zeilen.Count);
        Assert.Equal(r.Session, stints.SessionId);
    }

    [Fact]
    public async Task Optionen_Ausreisser_und_Fenster_wirken()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await app.FahrtAnlegenAsync(r.Session, r.Kart, r.Fahrer.Id, 60_000, 60_300, 60_600, 64_000);
        var url = $"{V(r, r.Veranstaltung)}/rangliste";

        var standard = (await (await r.Fahrer.Client.GetAsync(url)).LesenAsync<RanglisteDto>()).Zeilen.Single().Kennzahlen;
        Assert.Equal(4, standard.KonstanzAnzahl);      // 64,000 liegt unter 7 % über der Bestzeit
        Assert.Equal(2, standard.RundenImFenster);     // 60,600 ist 600 ms hinter der Bestzeit

        var eingestellt = await (await r.Fahrer.Client.GetAsync($"{url}?ausreisserProzent=5&fensterMs=700")).LesenAsync<RanglisteDto>();
        Assert.Equal(5, eingestellt.Optionen.AusreisserProzent);
        Assert.Equal(700, eingestellt.Optionen.FensterMs);
        var kz = eingestellt.Zeilen.Single().Kennzahlen;
        Assert.Equal(3, kz.KonstanzAnzahl);
        Assert.Equal(1, kz.AusreisserAnzahl);
        Assert.Equal(3, kz.RundenImFenster);

        // Auch im Vergleich (Body)
        var vergleich = await (await r.Fahrer.Client.PostAsJsonAsync($"{V(r, r.Veranstaltung)}/vergleich",
            new VergleichAnfrage(AuswertungArt.Fahrer, [r.Fahrer.Id], FensterMs: 0))).LesenAsync<VergleichDto>();
        Assert.Equal(1, vergleich.Rangliste.Zeilen.Single().Kennzahlen.RundenImFenster);
        Assert.Equal([1, 2, 3, 4], vergleich.Verlaeufe.Single().Runden.Select(p => p.Index));

        await (await r.Fahrer.Client.GetAsync($"{url}?fensterMs=-1")).FehlerAsync(HttpStatusCode.BadRequest);
        await (await r.Fahrer.Client.GetAsync($"{url}?ausreisserProzent=101")).FehlerAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Fahrer_sieht_nur_Veranstaltungen_in_denen_er_gefahren_ist()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var fahrer2 = await app.Benutzer("fahrer2").Rolle(r.Team, TeamRolle.Fahrer).EinloggenAsync();
        var schneller = await app.Benutzer("schneller").Rolle(r.Team, TeamRolle.Fahrer).EinloggenAsync();
        await app.FahrtAnlegenAsync(r.Session, r.Kart, r.Fahrer.Id, 61_000, 61_500);
        await app.FahrtAnlegenAsync(r.Session, r.Kart, schneller.Id, 60_000);

        var v2 = await app.VeranstaltungAnlegenAsync(r.Team, r.Strecke, "Anderes Wochenende", TestDaten.Heute.AddDays(-20));
        var s2 = await app.SessionAnlegenAsync(v2, DateTime.UtcNow.AddDays(-20));
        await app.FahrtAnlegenAsync(s2, r.Kart, fahrer2.Id, 62_000);

        Assert.Equal(HttpStatusCode.OK, (await r.Fahrer.Client.GetAsync($"{V(r, r.Veranstaltung)}/rangliste")).StatusCode);
        await (await r.Fahrer.Client.GetAsync($"{V(r, v2)}/rangliste")).FehlerAsync(HttpStatusCode.NotFound);
        await (await r.Fahrer.Client.GetAsync($"{V(r, v2)}/kandidaten")).FehlerAsync(HttpStatusCode.NotFound);
        await (await r.Fahrer.Client.PostAsJsonAsync($"{V(r, v2)}/vergleich", new VergleichAnfrage(AuswertungArt.Fahrer, [fahrer2.Id])))
            .FehlerAsync(HttpStatusCode.NotFound);
        await (await fahrer2.Client.GetAsync($"{V(r, r.Veranstaltung)}/kandidaten")).FehlerAsync(HttpStatusCode.NotFound);

        // Fahreransicht: nur die eigene Veranstaltung, mit Bestzeit und Platz
        var meine = await (await r.Fahrer.Client.GetAsync("/api/ich/veranstaltungen")).LesenAsync<List<MeineVeranstaltungDto>>();
        var v = Assert.Single(meine);
        Assert.Equal(r.Veranstaltung, v.Id);
        Assert.Equal(DatenQuelle.Teamrennen, v.Quelle);
        Assert.Equal("Org", v.OrganisationName);
        Assert.Equal(61_000, v.MeineBestzeitMs);
        Assert.Equal(2, v.Platz);
        Assert.Equal(2, v.AnzahlFahrer);
        Assert.Single(await (await r.Fahrer.Client.GetAsync($"/api/ich/veranstaltungen?orgId={r.Org}")).LesenAsync<List<MeineVeranstaltungDto>>());

        var meine2 = await (await fahrer2.Client.GetAsync("/api/ich/veranstaltungen")).LesenAsync<List<MeineVeranstaltungDto>>();
        Assert.Equal(v2, Assert.Single(meine2).Id);
        Assert.Equal(1, meine2[0].Platz);

        // Fremde Organisation als Filter: 404
        var fremd = await app.OrganisationAnlegenAsync("Fremd");
        await (await r.Fahrer.Client.GetAsync($"/api/ich/veranstaltungen?orgId={fremd}")).FehlerAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Kart_Vergleich_mit_gleicher_Veranstaltung_anderer_Teams_derselben_Organisation()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var teamB = await app.TeamAnlegenAsync(r.Org, "Team B");
        var fahrerB = await app.Benutzer("fahrerB").Rolle(teamB, TeamRolle.Fahrer).EinloggenAsync();
        var fahrerC = await app.Benutzer("fahrerC").Rolle(teamB, TeamRolle.Fahrer).AnlegenAsync();
        var kartB = await app.FahrzeugAnlegenAsync(r.Org, FahrzeugTyp.Leihkart, kartnummer: "7");
        await app.FahrtAnlegenAsync(r.Session, r.Kart, r.Fahrer.Id, 61_000, 61_400);

        // Gleiche Veranstaltung: anderes Team, gleiche Strecke, überlappender Zeitraum (Name egal)
        var vB = await app.VeranstaltungAnlegenAsync(teamB, r.Strecke, "Team-B-Wochenende", TestDaten.Heute.AddDays(1));
        var sB = await app.SessionAnlegenAsync(vB);
        await app.FahrtAnlegenAsync(sB, kartB, fahrerB.Id, 60_500, 60_800, 61_100);

        // Nicht gleich: andere Strecke bzw. anderer Zeitraum
        var andereStrecke = await app.StreckeAnlegenAsync("Salzburgring");
        var vC = await app.VeranstaltungAnlegenAsync(teamB, andereStrecke, "Woanders");
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(vC), kartB, fahrerC, 59_000);
        var vD = await app.VeranstaltungAnlegenAsync(teamB, r.Strecke, "Später", TestDaten.Heute.AddDays(30));
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(vD, DateTime.UtcNow.AddDays(30)), kartB, fahrerC, 59_000);

        var kandidaten = await (await r.Fahrer.Client.GetAsync($"{V(r, r.Veranstaltung)}/kandidaten")).LesenAsync<VergleichsKandidatenDto>();
        Assert.True(kandidaten.HatKart);
        Assert.Equal([r.Veranstaltung, vB], kandidaten.Veranstaltungen.Select(v => v.Id));
        Assert.Equal([fahrerB.Id, r.Fahrer.Id], kandidaten.Fahrer.Select(f => f.Id));   // nach Bestzeit
        var b = kandidaten.Fahrer[0];
        Assert.True(b.AnderesTeam);
        Assert.Equal(["Team B"], b.TeamNamen);
        Assert.True(kandidaten.Fahrer[1].IchSelbst);
        Assert.Contains(kandidaten.Fahrzeuge, f => f.Id == kartB && f.AnderesTeam);
        Assert.Equal(2, kandidaten.Stints.Count);

        var vergleich = await (await r.Fahrer.Client.PostAsJsonAsync($"{V(r, r.Veranstaltung)}/vergleich",
            new VergleichAnfrage(AuswertungArt.Fahrer, [r.Fahrer.Id, fahrerB.Id]))).LesenAsync<VergleichDto>();
        Assert.Equal([fahrerB.Id, r.Fahrer.Id], vergleich.Rangliste.Zeilen.Select(z => z.Id));
        Assert.Equal(500, vergleich.Rangliste.Zeilen[1].AbstandZumSchnellsten!.Ms);
        Assert.Equal([r.Fahrer.Id, fahrerB.Id], vergleich.Verlaeufe.Select(v => v.Id));     // Reihenfolge der Auswahl
        Assert.Equal([60_500, 60_800, 61_100], vergleich.Verlaeufe[1].Runden.Select(p => p.ZeitMs));

        // Fahrer C (andere Strecke/anderer Zeitraum) ist nicht vergleichbar
        await (await r.Fahrer.Client.PostAsJsonAsync($"{V(r, r.Veranstaltung)}/vergleich",
            new VergleichAnfrage(AuswertungArt.Fahrer, [r.Fahrer.Id, fahrerC]))).FehlerAsync(HttpStatusCode.NotFound);

        // Nur eigenes Team, wenn gewünscht
        var nurEigene = await (await r.Fahrer.Client.GetAsync($"{V(r, r.Veranstaltung)}/kandidaten?andereTeams=false"))
            .LesenAsync<VergleichsKandidatenDto>();
        Assert.Equal(r.Fahrer.Id, Assert.Single(nurEigene.Fahrer).Id);
        var rangliste = await (await r.Fahrer.Client.GetAsync($"{V(r, r.Veranstaltung)}/rangliste?andereTeams=true"))
            .LesenAsync<RanglisteDto>();
        Assert.Equal(2, rangliste.Zeilen.Count);

        // Mit Session: im anderen Team nur Sessions gleicher Art am gleichen Tag
        var sB2 = await app.SessionAnlegenAsync(vB, art: SessionArt.Rennen);
        await app.FahrtAnlegenAsync(sB2, kartB, fahrerC, 58_000);
        var mitSession = await (await r.Fahrer.Client.GetAsync($"{V(r, r.Veranstaltung)}/kandidaten?sessionId={r.Session}"))
            .LesenAsync<VergleichsKandidatenDto>();
        Assert.DoesNotContain(mitSession.Fahrer, f => f.Id == fahrerC);
        Assert.Contains(mitSession.Fahrer, f => f.Id == fahrerB.Id);
    }

    [Fact]
    public async Task Kein_Vergleich_ueber_Organisationsgrenzen()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        await app.FahrtAnlegenAsync(r.Session, r.Kart, r.Fahrer.Id, 61_000);

        // Andere Organisation, gleiche Strecke, gleicher Tag
        var org2 = await app.OrganisationAnlegenAsync("Org 2");
        var team2 = await app.TeamAnlegenAsync(org2, "Fremdteam");
        var kart2 = await app.FahrzeugAnlegenAsync(org2, name: "Fremdkart");
        var fremder = await app.Benutzer("fremder").Rolle(team2, TeamRolle.Fahrer).EinloggenAsync();
        var v2 = await app.VeranstaltungAnlegenAsync(team2, r.Strecke);
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(v2), kart2, fremder.Id, 60_000);

        var kandidaten = await (await r.Fahrer.Client.GetAsync($"{V(r, r.Veranstaltung)}/kandidaten")).LesenAsync<VergleichsKandidatenDto>();
        Assert.Equal(r.Fahrer.Id, Assert.Single(kandidaten.Fahrer).Id);
        Assert.Single(kandidaten.Veranstaltungen);
        await (await r.Fahrer.Client.PostAsJsonAsync($"{V(r, r.Veranstaltung)}/vergleich",
            new VergleichAnfrage(AuswertungArt.Fahrer, [r.Fahrer.Id, fremder.Id]))).FehlerAsync(HttpStatusCode.NotFound);

        // Der Fremde kommt weder über die fremde noch über die eigene Organisation an die Daten
        await (await fremder.Client.GetAsync($"{V(r, r.Veranstaltung)}/rangliste")).FehlerAsync(HttpStatusCode.NotFound);
        await (await fremder.Client.GetAsync($"/api/organisationen/{org2}/auswertung/veranstaltungen/{r.Veranstaltung}/rangliste"))
            .FehlerAsync(HttpStatusCode.NotFound);
        var seineKandidaten = await (await fremder.Client.GetAsync($"/api/organisationen/{org2}/auswertung/veranstaltungen/{v2}/kandidaten"))
            .LesenAsync<VergleichsKandidatenDto>();
        Assert.Equal(fremder.Id, Assert.Single(seineKandidaten.Fahrer).Id);
        await (await fremder.Client.PostAsJsonAsync($"/api/organisationen/{org2}/auswertung/stint-vergleich",
            new StintVergleichAnfrage([.. kandidaten.Stints.Select(s => s.Id), .. seineKandidaten.Stints.Select(s => s.Id)])))
            .FehlerAsync(HttpStatusCode.NotFound);

        // Ohne Login
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync($"{V(r, r.Veranstaltung)}/rangliste")).StatusCode);
    }

    [Fact]
    public async Task Auto_nur_Fahrer_im_selben_Auto_und_keine_anderen_Teams()
    {
        using var app = new TestApp();
        var r = await app.RennSzenarioAsync();
        var autoA = await app.FahrzeugAnlegenAsync(r.Org, FahrzeugTyp.Auto, "Golf");
        var autoB = await app.FahrzeugAnlegenAsync(r.Org, FahrzeugTyp.Auto, "Polo");
        var y = await app.Benutzer("y").Rolle(r.Team, TeamRolle.Fahrer).AnlegenAsync();
        var z = await app.Benutzer("z").Rolle(r.Team, TeamRolle.Fahrer).AnlegenAsync();
        var vAuto = await app.VeranstaltungAnlegenAsync(r.Team, r.Strecke, "Langstrecke");
        var s = await app.SessionAnlegenAsync(vAuto, art: SessionArt.Rennen);
        await app.FahrtAnlegenAsync(s, autoA, r.Fahrer.Id, 100_000, 101_000);
        await app.FahrtAnlegenAsync(s, autoA, y, 99_500, 100_500);
        await app.FahrtAnlegenAsync(s, autoB, z, 98_000);

        // Anderes Team derselben Organisation am gleichen Ort und Tag: beim Auto nie vergleichbar
        var teamB = await app.TeamAnlegenAsync(r.Org, "Team B");
        var w = await app.Benutzer("w").Rolle(teamB, TeamRolle.Fahrer).AnlegenAsync();
        var vB = await app.VeranstaltungAnlegenAsync(teamB, r.Strecke);
        await app.FahrtAnlegenAsync(await app.SessionAnlegenAsync(vB, art: SessionArt.Rennen), autoA, w, 97_000);

        var url = V(r, vAuto);
        var kandidaten = await (await r.Fahrer.Client.GetAsync($"{url}/kandidaten")).LesenAsync<VergleichsKandidatenDto>();
        Assert.True(kandidaten.HatAuto);
        Assert.False(kandidaten.HatKart);
        Assert.Single(kandidaten.Veranstaltungen);
        Assert.DoesNotContain(kandidaten.Fahrer, f => f.Id == w);
        Assert.Equal([autoB], kandidaten.Fahrer.Single(f => f.Id == z).FahrzeugIds);

        var vergleichUrl = $"{url}/vergleich";
        var meldung = await (await r.Fahrer.Client.PostAsJsonAsync(vergleichUrl,
            new VergleichAnfrage(AuswertungArt.Fahrer, [r.Fahrer.Id, z]))).FehlerAsync(HttpStatusCode.BadRequest);
        Assert.Contains("selben Auto", meldung);
        var ok = await (await r.Fahrer.Client.PostAsJsonAsync(vergleichUrl,
            new VergleichAnfrage(AuswertungArt.Fahrer, [r.Fahrer.Id, y]))).LesenAsync<VergleichDto>();
        Assert.Equal([y, r.Fahrer.Id], ok.Rangliste.Zeilen.Select(x => x.Id));
        await (await r.Fahrer.Client.PostAsJsonAsync(vergleichUrl,
            new VergleichAnfrage(AuswertungArt.Fahrer, [r.Fahrer.Id, w]))).FehlerAsync(HttpStatusCode.NotFound);

        // Rangliste aller Fahrer: bei mehreren Autos ein Auto wählen
        await (await r.Fahrer.Client.GetAsync($"{url}/rangliste")).FehlerAsync(HttpStatusCode.BadRequest);
        var golf = await (await r.Fahrer.Client.GetAsync($"{url}/rangliste?fahrzeugId={autoA}")).LesenAsync<RanglisteDto>();
        Assert.Equal([y, r.Fahrer.Id], golf.Zeilen.Select(x => x.Id));
        // Fahrzeuge untereinander dürfen verglichen werden
        var autos = await (await r.Fahrer.Client.GetAsync($"{url}/rangliste?art=Fahrzeug")).LesenAsync<RanglisteDto>();
        Assert.Equal([autoB, autoA], autos.Zeilen.Select(x => x.Id));
    }
}
