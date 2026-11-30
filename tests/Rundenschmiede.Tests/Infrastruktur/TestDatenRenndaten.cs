using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;

namespace Rundenschmiede.Tests.Infrastruktur;

/// <summary>
/// Testdaten für Renndaten (Teil 2C): Stammdaten (Strecke, Fahrzeug, Setup-Felder, Vorlagen) und Renndaten direkt in der DB.
/// Beispiel:
/// <code>
/// var r = await app.RennSzenarioAsync();          // Org, Team, Strecke, Kart, Veranstaltung, Session, Session-Fahrzeug, Konten
/// await app.RundenAnlegenAsync(r.SessionFahrzeug, 62_000, 61_500, 61_800);
/// var stint = await app.StintAnlegenAsync(r.SessionFahrzeug, 1, 3, r.Fahrer.Id);
/// var antwort = await r.Teamleiter.Client.GetAsync(r.SessionUrl);
/// </code>
/// </summary>
public static class TestDatenRenndaten
{
    public static async Task<Guid> StreckeAnlegenAsync(this TestApp app, string name = "Wachauring", bool offiziell = true)
    {
        var s = new Strecke { Name = name, Offiziell = offiziell };
        await app.MitDb(async db => { db.Strecken.Add(s); await db.SaveChangesAsync(); });
        return s.Id;
    }

    public static async Task<Guid> FahrzeugAnlegenAsync(this TestApp app, Guid organisationId, FahrzeugTyp typ = FahrzeugTyp.EigenesKart, string name = "Kart 1")
    {
        var f = new Fahrzeug { OrganisationId = organisationId, Typ = typ, Name = name };
        await app.MitDb(async db => { db.Fahrzeuge.Add(f); await db.SaveChangesAsync(); });
        return f.Id;
    }

    public static async Task<Guid> SetupFeldAnlegenAsync(this TestApp app, Guid organisationId, string name,
        FahrzeugTyp typ = FahrzeugTyp.EigenesKart, int reihenfolge = 0)
    {
        var f = new SetupFeld { OrganisationId = organisationId, Fahrzeugtyp = typ, Name = name, Reihenfolge = reihenfolge };
        await app.MitDb(async db => { db.SetupFelder.Add(f); await db.SaveChangesAsync(); });
        return f.Id;
    }

    public static async Task<Guid> SetupVorlageAnlegenAsync(this TestApp app, Guid fahrzeugId, string name, Dictionary<Guid, string?> werte)
    {
        var v = new SetupVorlage { FahrzeugId = fahrzeugId, Name = name };
        foreach (var (feld, wert) in werte)
            v.Werte.Add(new SetupVorlageWert { SetupVorlageId = v.Id, SetupFeldId = feld, Wert = wert });
        await app.MitDb(async db => { db.SetupVorlagen.Add(v); await db.SaveChangesAsync(); });
        return v.Id;
    }

    public static async Task<Guid> VeranstaltungAnlegenAsync(this TestApp app, Guid teamId, Guid streckeId, string name = "Rennwochenende", DateOnly? von = null)
    {
        var tag = von ?? TestDaten.Heute;
        var v = new Veranstaltung { TeamId = teamId, StreckeId = streckeId, Name = name, Von = tag, Bis = tag.AddDays(1) };
        await app.MitDb(async db => { db.Veranstaltungen.Add(v); await db.SaveChangesAsync(); });
        return v.Id;
    }

    public static async Task<Guid> SessionAnlegenAsync(this TestApp app, Guid veranstaltungId, DateTime? datum = null,
        SessionArt art = SessionArt.Training, int? feldBestzeitMs = null)
    {
        var s = new Session { VeranstaltungId = veranstaltungId, Art = art, Datum = datum ?? DateTime.UtcNow, FeldBestzeitMs = feldBestzeitMs };
        await app.MitDb(async db => { db.Sessions.Add(s); await db.SaveChangesAsync(); });
        return s.Id;
    }

    public static async Task<Guid> SessionFahrzeugAnlegenAsync(this TestApp app, Guid sessionId, Guid fahrzeugId)
    {
        var sf = new SessionFahrzeug { SessionId = sessionId, FahrzeugId = fahrzeugId };
        await app.MitDb(async db => { db.SessionFahrzeuge.Add(sf); await db.SaveChangesAsync(); });
        return sf.Id;
    }

    /// <summary>Legt Runden 1..n mit den Zeiten an (alle gültig).</summary>
    public static async Task RundenAnlegenAsync(this TestApp app, Guid sessionFahrzeugId, params int[] zeitenMs)
    {
        await app.MitDb(async db =>
        {
            for (var i = 0; i < zeitenMs.Length; i++)
                db.Runden.Add(new Runde { SessionFahrzeugId = sessionFahrzeugId, Nummer = i + 1, ZeitMs = zeitenMs[i] });
            await db.SaveChangesAsync();
        });
    }

    /// <summary>Legt einen Stint direkt an (ohne Setup-Übernahme), optional mit Setup-Werten.</summary>
    public static async Task<Guid> StintAnlegenAsync(this TestApp app, Guid sessionFahrzeugId, int von, int bis, Guid? fahrerId = null,
        Dictionary<Guid, string?>? setup = null)
    {
        var st = new Stint { SessionFahrzeugId = sessionFahrzeugId, VonRunde = von, BisRunde = bis, FahrerBenutzerId = fahrerId };
        foreach (var (feld, wert) in setup ?? [])
            st.SetupWerte.Add(new StintSetupWert { StintId = st.Id, SetupFeldId = feld, Wert = wert });
        await app.MitDb(async db => { db.Stints.Add(st); await db.SaveChangesAsync(); });
        return st.Id;
    }

    /// <summary>
    /// Komplettes Szenario: Organisation mit Team, offizieller Strecke, eigenem Kart, Veranstaltung mit einer Session
    /// (das Kart ist schon in der Session) und Konten Org-Admin, Teamleiter, Mechaniker, Fahrer (Fahrer-Rolle, noch ohne Stint).
    /// </summary>
    public static async Task<RennSzenario> RennSzenarioAsync(this TestApp app, string praefix = "")
    {
        var org = await app.OrganisationAnlegenAsync(praefix + "Org");
        var team = await app.TeamAnlegenAsync(org, praefix + "Team");
        var strecke = await app.StreckeAnlegenAsync();
        var kart = await app.FahrzeugAnlegenAsync(org);
        var v = await app.VeranstaltungAnlegenAsync(team, strecke);
        var s = await app.SessionAnlegenAsync(v);
        var sf = await app.SessionFahrzeugAnlegenAsync(s, kart);
        return new RennSzenario(org, team, strecke, kart, v, s, sf,
            await app.Benutzer(praefix + "admin").OrgAdmin(org).EinloggenAsync(),
            await app.Benutzer(praefix + "tl").Rolle(team, TeamRolle.Teamleiter).EinloggenAsync(),
            await app.Benutzer(praefix + "mech").Rolle(team, TeamRolle.Mechaniker).EinloggenAsync(),
            await app.Benutzer(praefix + "fahrer").Rolle(team, TeamRolle.Fahrer).EinloggenAsync());
    }
}

/// <summary>Ids und Konten aus <see cref="TestDatenRenndaten.RennSzenarioAsync"/> samt fertiger URLs.</summary>
public sealed record RennSzenario(
    Guid Org, Guid Team, Guid Strecke, Guid Kart, Guid Veranstaltung, Guid Session, Guid SessionFahrzeug,
    TestKonto Admin, TestKonto Teamleiter, TestKonto Mechaniker, TestKonto Fahrer)
{
    public string VeranstaltungenUrl => $"/api/organisationen/{Org}/veranstaltungen";
    public string VeranstaltungUrl => $"{VeranstaltungenUrl}/{Veranstaltung}";
    public string SessionUrl => $"{VeranstaltungUrl}/sessions/{Session}";
    public string SfUrl => $"{SessionUrl}/fahrzeuge/{SessionFahrzeug}";
    public string StintUrl(Guid stintId) => $"{SfUrl}/stints/{stintId}";
}
