using Rundenschmiede.Api.Domain;

namespace Rundenschmiede.Tests.Infrastruktur;

/// <summary>
/// Helfer für Auswertungs-Tests (Teil 3C). Beispiel:
/// <code>
/// var fahrt = await app.FahrtAnlegenAsync(sessionId, kartId, fahrerId, 62_000, 61_500, -60_000);  // negativ = ungültig
/// </code>
/// </summary>
public static class TestDatenAuswertung
{
    /// <summary>Ergebnis von <see cref="FahrtAnlegenAsync"/>.</summary>
    public sealed record Fahrt(Guid SessionFahrzeug, Guid Stint);

    /// <summary>
    /// Fahrzeug in die Session (falls noch nicht drin), Runden ab der nächsten freien Nummer und ein Stint über diese Runden
    /// mit dem Fahrer. Negative Zeit = ungültige Runde mit dem Betrag als Zeit.
    /// </summary>
    public static async Task<Fahrt> FahrtAnlegenAsync(this TestApp app, Guid sessionId, Guid fahrzeugId, Guid? fahrerId,
        params int[] zeitenMs)
    {
        Fahrt? ergebnis = null;
        await app.MitDb(async db =>
        {
            var sf = db.SessionFahrzeuge.FirstOrDefault(x => x.SessionId == sessionId && x.FahrzeugId == fahrzeugId);
            if (sf is null)
            {
                sf = new SessionFahrzeug { SessionId = sessionId, FahrzeugId = fahrzeugId };
                db.SessionFahrzeuge.Add(sf);
            }
            var start = db.Runden.Where(r => r.SessionFahrzeugId == sf.Id).Select(r => (int?)r.Nummer).Max() ?? 0;
            for (var i = 0; i < zeitenMs.Length; i++)
                db.Runden.Add(new Runde
                {
                    SessionFahrzeugId = sf.Id, Nummer = start + i + 1, ZeitMs = Math.Abs(zeitenMs[i]), Gueltig = zeitenMs[i] > 0,
                    UngueltigGrund = zeitenMs[i] > 0 ? null : Rundenschmiede.Shared.UngueltigGrund.Sonstiges,
                });
            var st = new Stint { SessionFahrzeugId = sf.Id, VonRunde = start + 1, BisRunde = start + zeitenMs.Length, FahrerBenutzerId = fahrerId };
            db.Stints.Add(st);
            await db.SaveChangesAsync();
            ergebnis = new Fahrt(sf.Id, st.Id);
        });
        return ergebnis!;
    }

    /// <summary>Veranstaltung im privaten Logbuch eines Benutzers.</summary>
    public static async Task<Guid> LogbuchVeranstaltungAnlegenAsync(this TestApp app, Guid benutzerId, Guid streckeId,
        string name = "Logbuch-Training", DateOnly? von = null)
    {
        var tag = von ?? TestDaten.Heute;
        var v = new Veranstaltung { BenutzerId = benutzerId, StreckeId = streckeId, Name = name, Von = tag, Bis = tag };
        await app.MitDb(async db => { db.Veranstaltungen.Add(v); await db.SaveChangesAsync(); });
        return v.Id;
    }

    /// <summary>Fahrzeug im privaten Logbuch eines Benutzers.</summary>
    public static async Task<Guid> LogbuchFahrzeugAnlegenAsync(this TestApp app, Guid benutzerId,
        Rundenschmiede.Shared.FahrzeugTyp typ, string name, string? klasse = null)
    {
        var f = new Fahrzeug { BenutzerId = benutzerId, Typ = typ, Name = name, Klasse = klasse };
        await app.MitDb(async db => { db.Fahrzeuge.Add(f); await db.SaveChangesAsync(); });
        return f.Id;
    }
}
