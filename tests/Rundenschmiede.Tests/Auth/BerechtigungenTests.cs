using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Tests.Infrastruktur;

namespace Rundenschmiede.Tests.Auth;

/// <summary>Unit-Tests für den zentralen Berechtigungsdienst (direkt gegen die Testdatenbank, feste Zeit).</summary>
public class BerechtigungenTests : IDisposable
{
    /// <summary>Feste Zeit: 15.06.2026, Zeitzone UTC.</summary>
    private sealed class FesteZeit : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static readonly DateOnly Heute = new(2026, 6, 15);
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private async Task<T> MitRechten<T>(Guid? benutzerId, Func<Berechtigungen, Task<T>> pruefung)
    {
        T ergebnis = default!;
        await _app.MitDb(async db => ergebnis = await pruefung(new Berechtigungen(db, benutzerId, new FesteZeit())));
        return ergebnis;
    }

    [Fact]
    public async Task Heute_kommt_aus_dem_TimeProvider()
    {
        Assert.Equal(Heute, await MitRechten(null, r => Task.FromResult(r.Heute)));
    }

    [Fact]
    public async Task Rolle_gilt_nur_zwischen_Von_und_Bis()
    {
        var org = await _app.OrganisationAnlegenAsync();
        var team = await _app.TeamAnlegenAsync(org);
        var anna = await _app.Benutzer("anna")
            .Rolle(team, TeamRolle.Mechaniker, new DateOnly(2025, 1, 1), new DateOnly(2026, 6, 14)) // bis gestern
            .Rolle(team, TeamRolle.Fahrer, new DateOnly(2026, 6, 15))                              // ab heute
            .Rolle(team, TeamRolle.Teamleiter, new DateOnly(2026, 6, 16))                          // ab morgen
            .AnlegenAsync();

        Assert.Equal([TeamRolle.Fahrer], await MitRechten(anna, r => r.AktiveRollenAsync(team)));
        Assert.False(await MitRechten(anna, r => r.HatRolleAsync(team, TeamRolle.Mechaniker)));
        Assert.True(await MitRechten(anna, r => r.HatRolleAsync(team, TeamRolle.Mechaniker, new DateOnly(2026, 6, 14))));
        Assert.True(await MitRechten(anna, r => r.HatRolleAsync(team, TeamRolle.Teamleiter, new DateOnly(2026, 6, 16))));
        // Bis in der Vergangenheit: keine Setup-Rechte mehr
        Assert.False(await MitRechten(anna, r => r.DarfSetupsBearbeitenAsync(team)));
        Assert.False(await MitRechten(anna, r => r.DarfTeamRenndatenSehenAsync(team)));
    }

    [Fact]
    public async Task Bearbeitungsrechte_je_Rolle()
    {
        var org = await _app.OrganisationAnlegenAsync();
        var team = await _app.TeamAnlegenAsync(org);
        var chef = await _app.Benutzer("chef").OrgAdmin(org).AnlegenAsync();
        var tl = await _app.Benutzer("tl").Rolle(team, TeamRolle.Teamleiter).AnlegenAsync();
        var mech = await _app.Benutzer("mech").Rolle(team, TeamRolle.Mechaniker).AnlegenAsync();
        var fahrer = await _app.Benutzer("fahrer").Rolle(team, TeamRolle.Fahrer).AnlegenAsync();
        var nurMitglied = await _app.Benutzer("mitglied").Mitglied(org).AnlegenAsync();

        (Guid Id, bool Sehen, bool Renndaten, bool Setups, bool Admin)[] erwartet =
        [
            (chef, true, true, true, true),
            (tl, true, true, true, false),
            (mech, true, false, true, false),
            (fahrer, false, false, false, false),
            (nurMitglied, false, false, false, false),
        ];
        foreach (var e in erwartet)
        {
            Assert.True(await MitRechten(e.Id, r => r.IstMitgliedAsync(org)));
            Assert.True(await MitRechten(e.Id, r => r.DarfTeamSehenAsync(team)));
            Assert.Equal(e.Sehen, await MitRechten(e.Id, r => r.DarfTeamRenndatenSehenAsync(team)));
            Assert.Equal(e.Renndaten, await MitRechten(e.Id, r => r.DarfTeamRenndatenBearbeitenAsync(team)));
            Assert.Equal(e.Setups, await MitRechten(e.Id, r => r.DarfSetupsBearbeitenAsync(team)));
            Assert.Equal(e.Admin, await MitRechten(e.Id, r => r.IstOrgAdminAsync(org)));
        }
    }

    [Fact]
    public async Task Fremde_Organisation_und_Anonym_haben_keine_Rechte()
    {
        var org = await _app.OrganisationAnlegenAsync("A");
        var andere = await _app.OrganisationAnlegenAsync("B");
        var team = await _app.TeamAnlegenAsync(org);
        var fremder = await _app.Benutzer("fremd").OrgAdmin(andere).AnlegenAsync();

        foreach (var id in new Guid?[] { fremder, null })
        {
            Assert.False(await MitRechten(id, r => r.IstMitgliedAsync(org)));
            Assert.False(await MitRechten(id, r => r.IstOrgAdminAsync(org)));
            Assert.False(await MitRechten(id, r => r.DarfTeamSehenAsync(team)));
            Assert.False(await MitRechten(id, r => r.DarfTeamRenndatenBearbeitenAsync(team)));
            Assert.Empty(await MitRechten(id, r => r.AktiveRollenAsync(team)));
        }
        Assert.False(await MitRechten(null, r => r.IstPlattformAdminAsync()));
        Assert.False(await MitRechten(fremder, r => r.DarfTeamSehenAsync(Guid.NewGuid())));
    }

    [Fact]
    public async Task Gesperrte_Organisation_gibt_keinem_Zugriff()
    {
        var org = await _app.OrganisationAnlegenAsync("Gesperrt", gesperrt: true);
        var team = await _app.TeamAnlegenAsync(org);
        var chef = await _app.Benutzer("chef").OrgAdmin(org).Rolle(team, TeamRolle.Teamleiter).AnlegenAsync();

        Assert.False(await MitRechten(chef, r => r.IstMitgliedAsync(org)));
        Assert.False(await MitRechten(chef, r => r.IstOrgAdminAsync(org)));
        Assert.Empty(await MitRechten(chef, r => r.AktiveRollenAsync(team)));
        Assert.False(await MitRechten(chef, r => r.DarfTeamRenndatenBearbeitenAsync(team)));
        Assert.Empty(await MitRechten(chef, r => r.MeineOrganisationIdsAsync()));
    }

    [Fact]
    public async Task Plattform_Admin_hat_keine_Rechte_in_Organisationen_ausser_als_Mitglied()
    {
        var org = await _app.OrganisationAnlegenAsync("A");
        var eigene = await _app.OrganisationAnlegenAsync("Eigene");
        var team = await _app.TeamAnlegenAsync(org);
        var admin = await _app.Benutzer("admin").PlattformAdmin().Mitglied(eigene).AnlegenAsync();

        Assert.True(await MitRechten(admin, r => r.IstPlattformAdminAsync()));
        Assert.False(await MitRechten(admin, r => r.IstMitgliedAsync(org)));
        Assert.False(await MitRechten(admin, r => r.DarfTeamSehenAsync(team)));
        Assert.False(await MitRechten(admin, r => r.DarfTeamRenndatenSehenAsync(team)));
        Assert.True(await MitRechten(admin, r => r.IstMitgliedAsync(eigene)));
        Assert.False(await MitRechten(admin, r => r.IstOrgAdminAsync(eigene)));
        Assert.Equal([eigene], await MitRechten(admin, r => r.MeineOrganisationIdsAsync()));
    }

    [Fact]
    public async Task Veranstaltungen_sichtbar_je_nach_Rolle_Zeitraum_und_Stint()
    {
        var org = await _app.OrganisationAnlegenAsync();
        var team = await _app.TeamAnlegenAsync(org, "Kart");
        var anderesTeam = await _app.TeamAnlegenAsync(org, "Auto");
        var chef = await _app.Benutzer("chef").OrgAdmin(org).AnlegenAsync();
        var mech = await _app.Benutzer("mech").Rolle(team, TeamRolle.Mechaniker).AnlegenAsync();
        var exMech = await _app.Benutzer("exmech")
            .Rolle(team, TeamRolle.Mechaniker, new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)).AnlegenAsync();
        var fahrer = await _app.Benutzer("fahrer").Rolle(team, TeamRolle.Fahrer).AnlegenAsync();
        var nurMitglied = await _app.Benutzer("mitglied").Mitglied(org).AnlegenAsync();

        var alt = await VeranstaltungAsync(team, new DateOnly(2025, 5, 1), fahrerId: null);
        var neuMitFahrer = await VeranstaltungAsync(team, new DateOnly(2026, 5, 1), fahrerId: fahrer);
        var anderesTeamMitFahrer = await VeranstaltungAsync(anderesTeam, new DateOnly(2026, 5, 2), fahrerId: fahrer);
        var privat = await PrivateVeranstaltungAsync(nurMitglied);

        async Task<Guid[]> Sichtbar(Guid id) =>
            await MitRechten(id, async r => (await r.SichtbareVeranstaltungenAsync(org)).Select(v => v.Id).OrderBy(x => x).ToArray());
        Guid[] Ids(params Guid[] ids) => ids.OrderBy(x => x).ToArray();

        Assert.Equal(Ids(alt, neuMitFahrer, anderesTeamMitFahrer), await Sichtbar(chef));
        Assert.Equal(Ids(alt, neuMitFahrer), await Sichtbar(mech));
        Assert.Equal(Ids(alt), await Sichtbar(exMech));                          // nur aus seiner Zeit
        Assert.Equal(Ids(neuMitFahrer, anderesTeamMitFahrer), await Sichtbar(fahrer)); // nur wo er gefahren ist
        Assert.Empty(await Sichtbar(nurMitglied));

        Assert.True(await MitRechten(fahrer, r => r.IstFahrerInVeranstaltungAsync(neuMitFahrer)));
        Assert.False(await MitRechten(fahrer, r => r.IstFahrerInVeranstaltungAsync(alt)));
        Assert.True(await MitRechten(fahrer, r => r.DarfVeranstaltungSehenAsync(anderesTeamMitFahrer)));
        Assert.False(await MitRechten(fahrer, r => r.DarfVeranstaltungSehenAsync(alt)));
        Assert.False(await MitRechten(fahrer, r => r.DarfVeranstaltungBearbeitenAsync(neuMitFahrer)));
        Assert.True(await MitRechten(mech, r => r.DarfVeranstaltungSetupsBearbeitenAsync(alt)));
        Assert.False(await MitRechten(mech, r => r.DarfVeranstaltungBearbeitenAsync(alt)));
        Assert.False(await MitRechten(exMech, r => r.DarfVeranstaltungSetupsBearbeitenAsync(alt)));
        Assert.True(await MitRechten(chef, r => r.DarfVeranstaltungBearbeitenAsync(alt)));

        // Privates Logbuch: nur der Besitzer, auch der Org-Admin nicht
        Assert.True(await MitRechten(nurMitglied, r => r.DarfVeranstaltungSehenAsync(privat)));
        Assert.False(await MitRechten(chef, r => r.DarfVeranstaltungSehenAsync(privat)));
        Assert.DoesNotContain(privat, await Sichtbar(chef));

        // Gesperrt: auch der Fahrer sieht nichts mehr
        await _app.MitDb(async db => { (await db.Organisationen.SingleAsync(o => o.Id == org)).Gesperrt = true; await db.SaveChangesAsync(); });
        Assert.Empty(await Sichtbar(fahrer));
        Assert.Empty(await Sichtbar(chef));
        Assert.False(await MitRechten(fahrer, r => r.IstFahrerInVeranstaltungAsync(neuMitFahrer)));
    }

    private async Task<Guid> VeranstaltungAsync(Guid teamId, DateOnly datum, Guid? fahrerId)
    {
        var id = Guid.Empty;
        await _app.MitDb(async db =>
        {
            var strecke = new Strecke { Name = "Wachauring", Offiziell = true };
            var fahrzeug = new Fahrzeug { Name = "Kart 1", Typ = FahrzeugTyp.EigenesKart };
            var v = new Veranstaltung { TeamId = teamId, Name = $"Rennen {datum}", Strecke = strecke, Von = datum, Bis = datum.AddDays(1) };
            var s = new Session { Veranstaltung = v, Datum = datum.ToDateTime(TimeOnly.MinValue) };
            var sf = new SessionFahrzeug { Session = s, Fahrzeug = fahrzeug };
            db.AddRange(strecke, fahrzeug, v, s, sf);
            db.Stints.Add(new Stint { SessionFahrzeugId = sf.Id, VonRunde = 1, BisRunde = 10, FahrerBenutzerId = fahrerId });
            await db.SaveChangesAsync();
            id = v.Id;
        });
        return id;
    }

    private async Task<Guid> PrivateVeranstaltungAsync(Guid besitzer)
    {
        var id = Guid.Empty;
        await _app.MitDb(async db =>
        {
            var v = new Veranstaltung { BenutzerId = besitzer, Name = "Privat", Strecke = new Strecke { Name = "Privatbahn" },
                Von = new DateOnly(2026, 1, 1), Bis = new DateOnly(2026, 1, 1) };
            db.Add(v);
            await db.SaveChangesAsync();
            id = v.Id;
        });
        return id;
    }
}
