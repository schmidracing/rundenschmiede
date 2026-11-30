using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Stammdaten;

public class StreckenTests
{
    [Fact]
    public async Task Angemeldete_sehen_offizielle_und_eigene_private_Strecken()
    {
        using var app = new TestApp();
        var anna = await app.Benutzer("anna").EinloggenAsync();
        var bert = await app.Benutzer("bert").EinloggenAsync();
        var wachau = await app.StreckeAnlegenAsync("Wachauring", "Melk");
        var annasBahn = await app.StreckeAnlegenAsync("Annas Bahn", offiziell: false, erstelltVonId: anna.Id);
        var bertsBahn = await app.StreckeAnlegenAsync("Berts Bahn", offiziell: false, erstelltVonId: bert.Id);
        var geloescht = await app.StreckeAnlegenAsync("Weg");
        await app.MitDb(async db => { db.Strecken.Remove(await db.Strecken.SingleAsync(s => s.Id == geloescht)); await db.SaveChangesAsync(); });

        var liste = await (await anna.Client.GetAsync("/api/strecken")).LesenAsync<List<StreckeDto>>();
        Assert.Equal(["Annas Bahn", "Wachauring"], liste.Select(s => s.Name));
        Assert.True(liste.Single(s => s.Id == annasBahn).Eigene);
        Assert.False(liste.Single(s => s.Id == wachau).Eigene);
        Assert.Equal("Melk", liste.Single(s => s.Id == wachau).Ort);

        await (await anna.Client.GetAsync($"/api/strecken/{wachau}")).LesenAsync<StreckeDto>();
        await (await anna.Client.GetAsync($"/api/strecken/{annasBahn}")).LesenAsync<StreckeDto>();
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Client.GetAsync($"/api/strecken/{bertsBahn}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Client.GetAsync($"/api/strecken/{geloescht}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync("/api/strecken")).StatusCode);
    }

    [Fact]
    public async Task Plattform_Admin_verwaltet_offizielle_Strecken()
    {
        using var app = new TestApp();
        var admin = await app.Benutzer("admin").PlattformAdmin().EinloggenAsync();
        var anna = await app.Benutzer("anna").EinloggenAsync();
        const string a = "/api/admin/strecken";

        var rbr = await (await admin.Client.PostAsJsonAsync(a, new StreckeSpeichernAnfrage(" Red Bull Ring ", "Spielberg", "Grand Prix", 4318)))
            .LesenAsync<StreckeDto>(HttpStatusCode.Created);
        Assert.Equal(("Red Bull Ring", "Spielberg", "Grand Prix", 4318, true), (rbr.Name, rbr.Ort!, rbr.Variante!, rbr.LaengeMeter!.Value, rbr.Offiziell));

        // Für alle sichtbar
        Assert.Equal(rbr.Id, Assert.Single(await (await anna.Client.GetAsync("/api/strecken")).LesenAsync<List<StreckeDto>>()).Id);

        // Gleicher Name + Variante: 409, andere Variante ok
        Assert.Equal(HttpStatusCode.Conflict, (await admin.Client.PostAsJsonAsync(a, new StreckeSpeichernAnfrage("red bull ring", null, "grand prix", null))).StatusCode);
        var kurz = await (await admin.Client.PostAsJsonAsync(a, new StreckeSpeichernAnfrage("Red Bull Ring", "Spielberg", "Kurz", null)))
            .LesenAsync<StreckeDto>(HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Client.PostAsJsonAsync(a, new StreckeSpeichernAnfrage(" ", null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Client.PostAsJsonAsync(a, new StreckeSpeichernAnfrage("X", null, null, 0))).StatusCode);

        var geaendert = await (await admin.Client.PutAsJsonAsync($"{a}/{kurz.Id}", new StreckeSpeichernAnfrage("Red Bull Ring", "Spielberg", "Südschleife", null)))
            .LesenAsync<StreckeDto>();
        Assert.Equal("Südschleife", geaendert.Variante);
        Assert.Equal(2, (await (await admin.Client.GetAsync(a)).LesenAsync<List<StreckeDto>>()).Count);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.DeleteAsync($"{a}/{kurz.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Client.GetAsync($"/api/strecken/{kurz.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.DeleteAsync($"{a}/{kurz.Id}")).StatusCode);

        // Private Strecken kann der Plattform-Admin hier nicht anfassen
        var privat = await app.StreckeAnlegenAsync("Privat", offiziell: false, erstelltVonId: anna.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.PutAsJsonAsync($"{a}/{privat}", new StreckeSpeichernAnfrage("X", null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.DeleteAsync($"{a}/{privat}")).StatusCode);
        Assert.DoesNotContain(await (await admin.Client.GetAsync(a)).LesenAsync<List<StreckeDto>>(), s => s.Id == privat);
    }

    [Fact]
    public async Task Nicht_Admin_darf_keine_offiziellen_Strecken_verwalten()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var chef = await app.Benutzer("chef").OrgAdmin(org).EinloggenAsync();
        var strecke = await app.StreckeAnlegenAsync("Wachauring");
        const string a = "/api/admin/strecken";

        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.GetAsync(a)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.PostAsJsonAsync(a, new StreckeSpeichernAnfrage("X", null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.PutAsJsonAsync($"{a}/{strecke}", new StreckeSpeichernAnfrage("X", null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chef.Client.DeleteAsync($"{a}/{strecke}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().PostAsJsonAsync(a, new StreckeSpeichernAnfrage("X", null, null, null))).StatusCode);
        await app.MitDb(async db => Assert.Equal(1, await db.Strecken.CountAsync()));
    }

    [Fact]
    public async Task Verwendete_Strecke_kann_nicht_geloescht_werden()
    {
        using var app = new TestApp();
        var org = await app.OrganisationAnlegenAsync();
        var admin = await app.Benutzer("admin").PlattformAdmin().EinloggenAsync();
        var strecke = await app.StreckeAnlegenAsync("Wachauring");
        await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.Leihkart, streckeId: strecke, kartnummer: "1");

        Assert.Equal(HttpStatusCode.Conflict, (await admin.Client.DeleteAsync($"/api/admin/strecken/{strecke}")).StatusCode);
    }

    [Fact]
    public async Task Start_Seed_legt_offizielle_Strecken_genau_einmal_an()
    {
        using var app = new TestApp();
        await app.MitDb(async db =>
        {
            Assert.Equal(StartDaten.OffizielleStrecken.Count, await StartDaten.OffizielleStreckenAsync(db));
            Assert.Equal(0, await StartDaten.OffizielleStreckenAsync(db));
            var namen = await db.Strecken.Where(s => s.Offiziell).Select(s => s.Name).ToListAsync();
            Assert.Contains("Wachauring", namen);
            Assert.Contains("Red Bull Ring", namen);
            Assert.Equal(StartDaten.OffizielleStrecken.Count, namen.Count);

            // Auch wenn der Admin alle gelöscht hat, kommen sie nicht zurück
            db.Strecken.RemoveRange(await db.Strecken.ToListAsync());
            await db.SaveChangesAsync();
            Assert.Equal(0, await StartDaten.OffizielleStreckenAsync(db));
        });
    }
}
