using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Auswertung;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Shared.Import;
using Rundenschmiede.Shared.Setup;

namespace Rundenschmiede.Api.Renndaten;

/// <summary>
/// Besitzer der Renndaten: Organisation (Teamrennen) oder Benutzer (privates Logbuch).
/// Bestimmt, welche Fahrer bei Stints erlaubt sind und welche Setup-Felder verwendet werden dürfen.
/// </summary>
public sealed record RenndatenBesitzer(Guid? OrganisationId, Guid? BenutzerId)
{
    public static RenndatenBesitzer Organisation(Guid organisationId) => new(organisationId, null);
    public static RenndatenBesitzer Benutzer(Guid benutzerId) => new(null, benutzerId);
}

/// <summary>
/// Fachlogik für Sessions, Runden, Stints und Setups, unabhängig vom Besitzer (Team oder privates Logbuch).
/// Prüft <b>keine</b> Rechte: das machen die Controller vorher über den Berechtigungsdienst.
/// Fehler in der Eingabe werfen <see cref="RenndatenFehler"/> (400/404/409).
/// Rechenlogik kommt aus Shared (RundenParser, StintVorschlag, Kennzahlen, SetupLogik).
/// </summary>
public class RenndatenDienst(AppDbContext db)
{
    // ================================================================ Vorschau

    /// <summary>Vorschau aus eingefügtem Text oder CSV-Inhalt (<see cref="RundenParser"/>). Speichert nichts.</summary>
    public static RundenVorschauDto VorschauAusText(string? text)
    {
        var ergebnis = RundenParser.Parse(text);
        return Vorschau(ergebnis.Runden.Select(r => new VorschauEingabe(r.Nummer, r.ZeitMs, r.Zeile, true, null)).ToList(),
            ergebnis.Fehler);
    }

    /// <summary>
    /// Vorschau aus einer fertigen Rundenliste (für Import-Wege wie Speedhive oder OCR). Unplausible Zeiten und doppelte
    /// Nummern landen in der Fehlerliste. Bereits ungültig markierte Runden bleiben ungültig. Speichert nichts.
    /// </summary>
    public static RundenVorschauDto VorschauAusListe(IReadOnlyList<RundeEingabeDto> runden)
    {
        var fehler = new List<ImportFehler>();
        var gelesen = new List<VorschauEingabe>();
        var nummern = new HashSet<int>();
        for (var i = 0; i < runden.Count; i++)
        {
            var r = runden[i];
            var text = $"{r.Nummer}: {Zeitformat.Formatieren(r.ZeitMs)}";
            if (r.Nummer < 1) fehler.Add(new ImportFehler(i + 1, text, "Rundennummer muss mindestens 1 sein."));
            else if (r.ZeitMs is < Zeitformat.MinMs or > Zeitformat.MaxMs) fehler.Add(new ImportFehler(i + 1, text, "Zeit unplausibel (10 s bis 60 min)."));
            else if (!nummern.Add(r.Nummer)) fehler.Add(new ImportFehler(i + 1, text, $"Rundennummer {r.Nummer} kommt doppelt vor."));
            else gelesen.Add(new VorschauEingabe(r.Nummer, r.ZeitMs, i + 1, r.Gueltig, r.Gueltig ? null : r.Grund ?? UngueltigGrund.Sonstiges));
        }
        return Vorschau(gelesen, fehler);
    }

    private sealed record VorschauEingabe(int Nummer, int ZeitMs, int Zeile, bool Gueltig, UngueltigGrund? Grund);

    /// <summary>Gemeinsamer Kern aller Import-Wege: Stint-Vorschlag, vorgeschlagene ungültige Runden, Kennzahlen.</summary>
    private static RundenVorschauDto Vorschau(IReadOnlyList<VorschauEingabe> runden, IReadOnlyList<ImportFehler> fehler)
    {
        var sortiert = runden.OrderBy(r => r.Nummer).ToList();
        var vorschlag = StintVorschlag.Berechne(sortiert.Select(r => new RundenDaten(r.Nummer, r.ZeitMs, r.Gueltig)));
        var markiert = vorschlag.Ungueltig.ToDictionary(m => m.Nummer, m => m.Grund);

        var ergebnis = sortiert.Select(r => markiert.TryGetValue(r.Nummer, out var grund) && r.Gueltig
                ? new VorschauRundeDto(r.Nummer, r.ZeitMs, r.Zeile, false, grund, true)
                : new VorschauRundeDto(r.Nummer, r.ZeitMs, r.Zeile, r.Gueltig, r.Grund, false))
            .ToList();
        var kennzahlen = Kennzahlen.Berechne(ergebnis.Select(r => new RundenDaten(r.Nummer, r.ZeitMs, r.Gueltig)));
        return new RundenVorschauDto(ergebnis, fehler, vorschlag.Stints, vorschlag.BoxenRunden, vorschlag.Hinweise, kennzahlen);
    }

    // ================================================================ Session

    /// <summary>Übernimmt die Felder der Anfrage in die Session (Oeffentlich wird nicht verändert).</summary>
    public static void SessionUebernehmen(Session s, SessionSpeichernAnfrage a)
    {
        if (!Enum.IsDefined(a.Art)) throw RenndatenFehler.Ungueltig("Unbekannte Session-Art.");
        if (a.Datum == default) throw RenndatenFehler.Ungueltig("Bitte ein Datum angeben.");
        int? feld = a.FeldBestzeitMs;
        if (!string.IsNullOrWhiteSpace(a.FeldBestzeit))
            feld = Zeitformat.Parse(a.FeldBestzeit)
                   ?? throw RenndatenFehler.Ungueltig($"Feld-Bestzeit „{a.FeldBestzeit}“ ist nicht lesbar (z. B. 1:02.345).");
        if (feld is { } f && f is < Zeitformat.MinMs or > Zeitformat.MaxMs)
            throw RenndatenFehler.Ungueltig("Feld-Bestzeit ist unplausibel (10 s bis 60 min).");

        s.Art = a.Art;
        s.Name = Leer(a.Name);
        s.Datum = a.Datum;
        s.Wetter = Leer(a.Wetter);
        s.LuftTemperatur = a.LuftTemperatur;
        s.AsphaltTemperatur = a.AsphaltTemperatur;
        s.Notizen = Leer(a.Notizen);
        s.FeldBestzeitMs = feld;
    }

    /// <summary>Alles für die Session-Seite: Session, Fahrzeuge, Runden, Stints, Kennzahlen.</summary>
    public async Task<SessionDetailDto> SessionDetailAsync(Guid sessionId, bool darfBearbeiten, bool darfSetupsBearbeiten)
    {
        var s = await db.Sessions.FirstOrDefaultAsync(x => x.Id == sessionId)
                ?? throw RenndatenFehler.NichtGefunden("Session nicht gefunden.");
        var sfIds = await db.SessionFahrzeuge.Where(x => x.SessionId == sessionId).Select(x => x.Id).ToListAsync();
        var fahrzeuge = await SessionFahrzeugDtosAsync(sfIds, s.FeldBestzeitMs);
        return new SessionDetailDto(s.Id, s.VeranstaltungId, s.Art, s.Name, s.Datum, s.Wetter, s.LuftTemperatur,
            s.AsphaltTemperatur, s.Notizen, s.FeldBestzeitMs, fahrzeuge, darfBearbeiten, darfSetupsBearbeiten);
    }

    /// <summary>Ein Session-Fahrzeug mit Runden, Stints und Kennzahlen.</summary>
    public async Task<SessionFahrzeugDto> SessionFahrzeugDtoAsync(Guid sessionFahrzeugId)
    {
        var feld = await db.SessionFahrzeuge.Where(x => x.Id == sessionFahrzeugId)
            .Select(x => db.Sessions.Where(s => s.Id == x.SessionId).Select(s => s.FeldBestzeitMs).FirstOrDefault())
            .FirstOrDefaultAsync();
        return (await SessionFahrzeugDtosAsync([sessionFahrzeugId], feld)).Single();
    }

    /// <summary>Ein Stint mit Kennzahlen.</summary>
    public async Task<StintDto> StintDtoAsync(Guid stintId)
    {
        var st = await db.Stints.FirstAsync(x => x.Id == stintId);
        return (await SessionFahrzeugDtoAsync(st.SessionFahrzeugId)).Stints.Single(x => x.Id == stintId);
    }

    private async Task<List<SessionFahrzeugDto>> SessionFahrzeugDtosAsync(IReadOnlyCollection<Guid> sfIds, int? feldBestzeitMs)
    {
        var sfs = await db.SessionFahrzeuge.Where(x => sfIds.Contains(x.Id)).ToListAsync();
        var fahrzeugIds = sfs.Select(x => x.FahrzeugId).Distinct().ToList();
        // Fahrzeuge auch dann anzeigen, wenn sie in den Stammdaten inzwischen gelöscht sind
        var fahrzeuge = await db.Fahrzeuge.IgnoreQueryFilters().Where(f => fahrzeugIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id);
        var runden = await db.Runden.Where(r => sfIds.Contains(r.SessionFahrzeugId)).OrderBy(r => r.Nummer).ToListAsync();
        var stints = await db.Stints.Where(st => sfIds.Contains(st.SessionFahrzeugId)).OrderBy(st => st.VonRunde).ToListAsync();
        var fahrerIds = stints.Where(st => st.FahrerBenutzerId != null).Select(st => st.FahrerBenutzerId!.Value).Distinct().ToList();
        var namen = await db.Users.Where(u => fahrerIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName ?? "");

        return sfs
            .Select(sf =>
            {
                var f = fahrzeuge.GetValueOrDefault(sf.FahrzeugId);
                var eigeneRunden = runden.Where(r => r.SessionFahrzeugId == sf.Id).ToList();
                var daten = eigeneRunden.Select(r => new RundenDaten(r.Nummer, r.ZeitMs, r.Gueltig)).ToList();
                var kz = Kennzahlen.Berechne(daten);
                return new SessionFahrzeugDto(
                    sf.Id, sf.FahrzeugId, FahrzeugName(f), f?.Typ ?? FahrzeugTyp.Leihkart, f?.Kartnummer,
                    eigeneRunden.Select(r => new RundeDto(r.Id, r.Nummer, r.ZeitMs, r.Gueltig, r.Gueltig ? null : r.UngueltigGrund)).ToList(),
                    stints.Where(st => st.SessionFahrzeugId == sf.Id)
                        .Select(st => new StintDto(st.Id, st.VonRunde, st.BisRunde, st.FahrerBenutzerId,
                            st.FahrerBenutzerId is { } fid ? namen.GetValueOrDefault(fid) : null, st.Notizen,
                            Kennzahlen.Berechne(daten.Where(r => r.Nummer >= st.VonRunde && r.Nummer <= st.BisRunde))))
                        .ToList(),
                    kz,
                    feldBestzeitMs is > 0 ? kz.AbstandZu(feldBestzeitMs.Value) : null);
            })
            .OrderBy(x => x.FahrzeugName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static string FahrzeugName(Fahrzeug? f)
    {
        if (f is null) return "Unbekanntes Fahrzeug";
        if (!string.IsNullOrWhiteSpace(f.Name)) return f.Name;
        return f.Kartnummer is { Length: > 0 } nr ? $"Kart {nr}" : "Fahrzeug";
    }

    // ================================================================ Löschen (Soft Delete samt Unterdaten)

    /// <summary>Löscht die Veranstaltung samt Sessions, Fahrzeugen, Runden, Stints und Setup-Werten (ohne SaveChanges).</summary>
    public async Task VeranstaltungLoeschenAsync(Veranstaltung v)
    {
        foreach (var sId in await db.Sessions.Where(s => s.VeranstaltungId == v.Id).Select(s => s.Id).ToListAsync())
            await SessionLoeschenAsync(sId);
        db.Veranstaltungen.Remove(v);
    }

    /// <summary>Löscht die Session samt Unterdaten (ohne SaveChanges).</summary>
    public async Task SessionLoeschenAsync(Guid sessionId)
    {
        foreach (var sfId in await db.SessionFahrzeuge.Where(x => x.SessionId == sessionId).Select(x => x.Id).ToListAsync())
            await SessionFahrzeugLoeschenAsync(sfId);
        db.Sessions.RemoveRange(await db.Sessions.Where(s => s.Id == sessionId).ToListAsync());
    }

    /// <summary>Löscht das Session-Fahrzeug samt Runden, Stints und Setup-Werten (ohne SaveChanges).</summary>
    public async Task SessionFahrzeugLoeschenAsync(Guid sessionFahrzeugId)
    {
        var stintIds = await db.Stints.Where(st => st.SessionFahrzeugId == sessionFahrzeugId).Select(st => st.Id).ToListAsync();
        db.StintSetupWerte.RemoveRange(await db.StintSetupWerte.Where(w => stintIds.Contains(w.StintId)).ToListAsync());
        db.Stints.RemoveRange(await db.Stints.Where(st => st.SessionFahrzeugId == sessionFahrzeugId).ToListAsync());
        db.Runden.RemoveRange(await db.Runden.Where(r => r.SessionFahrzeugId == sessionFahrzeugId).ToListAsync());
        db.SessionFahrzeuge.RemoveRange(await db.SessionFahrzeuge.Where(x => x.Id == sessionFahrzeugId).ToListAsync());
    }

    // ================================================================ Runden

    /// <summary>
    /// Ersetzt alle Runden des Session-Fahrzeugs (alte per Soft Delete). Mit <paramref name="stints"/> werden die Stints
    /// gleich mit ersetzt (wie <see cref="StintsErsetzenAsync"/>), sonst müssen die bisherigen Stints zu den neuen Runden passen.
    /// Speichert alles in einem SaveChanges.
    /// </summary>
    public async Task RundenErsetzenAsync(SessionFahrzeug sf, RenndatenBesitzer besitzer,
        IReadOnlyList<RundeEingabeDto> runden, IReadOnlyList<StintEingabeDto>? stints)
    {
        var nummern = new HashSet<int>();
        foreach (var r in runden)
        {
            if (r.Nummer < 1) throw RenndatenFehler.Ungueltig("Rundennummern müssen mindestens 1 sein.");
            if (!nummern.Add(r.Nummer)) throw RenndatenFehler.Ungueltig($"Rundennummer {r.Nummer} kommt doppelt vor.");
            if (r.ZeitMs is < Zeitformat.MinMs or > Zeitformat.MaxMs)
                throw RenndatenFehler.Ungueltig($"Zeit von Runde {r.Nummer} ist unplausibel (10 s bis 60 min).");
            if (r.Grund is { } g && !Enum.IsDefined(g)) throw RenndatenFehler.Ungueltig("Unbekannter Grund für eine ungültige Runde.");
        }

        if (stints is not null)
            await StintsAnwendenAsync(sf, besitzer, nummern, stints);
        else
        {
            var bisher = await db.Stints.Where(st => st.SessionFahrzeugId == sf.Id)
                .Select(st => new StintEingabeDto(st.Id, st.VonRunde, st.BisRunde, st.FahrerBenutzerId, st.Notizen)).ToListAsync();
            if (PruefeBereiche(bisher, nummern) is { } meldung)
                throw RenndatenFehler.Ungueltig($"Die bisherigen Stints passen nicht zu den neuen Runden ({meldung}) Bitte Stints mitschicken.");
        }

        db.Runden.RemoveRange(await db.Runden.Where(r => r.SessionFahrzeugId == sf.Id).ToListAsync());
        db.Runden.AddRange(runden.OrderBy(r => r.Nummer).Select(r => new Runde
        {
            SessionFahrzeugId = sf.Id,
            Nummer = r.Nummer,
            ZeitMs = r.ZeitMs,
            Gueltig = r.Gueltig,
            UngueltigGrund = r.Gueltig ? null : r.Grund ?? UngueltigGrund.Sonstiges,
        }));
        await db.SaveChangesAsync();
    }

    /// <summary>Einzelne Runde: gültig/ungültig umschalten, Grund setzen oder Zeit korrigieren.</summary>
    public async Task RundeAendernAsync(SessionFahrzeug sf, int nummer, RundeAendernAnfrage a)
    {
        var r = await db.Runden.FirstOrDefaultAsync(x => x.SessionFahrzeugId == sf.Id && x.Nummer == nummer)
                ?? throw RenndatenFehler.NichtGefunden("Runde nicht gefunden.");
        if (a.Grund is { } g && !Enum.IsDefined(g)) throw RenndatenFehler.Ungueltig("Unbekannter Grund für eine ungültige Runde.");

        int? zeit = a.ZeitMs;
        if (!string.IsNullOrWhiteSpace(a.Zeit))
            zeit = Zeitformat.Parse(a.Zeit) ?? throw RenndatenFehler.Ungueltig($"Zeit „{a.Zeit}“ ist nicht lesbar (z. B. 1:02.345).");
        if (zeit is { } z)
        {
            if (z is < Zeitformat.MinMs or > Zeitformat.MaxMs) throw RenndatenFehler.Ungueltig("Zeit ist unplausibel (10 s bis 60 min).");
            r.ZeitMs = z;
        }

        var gueltig = a.Gueltig ?? (a.Grund is not null ? false : r.Gueltig);
        r.Gueltig = gueltig;
        r.UngueltigGrund = gueltig ? null : a.Grund ?? r.UngueltigGrund ?? UngueltigGrund.Sonstiges;
        await db.SaveChangesAsync();
    }

    // ================================================================ Stints

    /// <summary>
    /// Ersetzt die Stints des Session-Fahrzeugs: Einträge mit Id werden geändert, ohne Id neu angelegt (mit
    /// Setup-Übernahme vom vorherigen Stint), fehlende gelöscht. Prüft Bereiche, Überlappung und Fahrer. Speichert.
    /// </summary>
    /// <returns>Die Stints in Reihenfolge der Eingabe (neue mit vergebener Id).</returns>
    public async Task<List<Stint>> StintsErsetzenAsync(SessionFahrzeug sf, RenndatenBesitzer besitzer, IReadOnlyList<StintEingabeDto> eingaben)
    {
        var nummern = (await db.Runden.Where(r => r.SessionFahrzeugId == sf.Id).Select(r => r.Nummer).ToListAsync()).ToHashSet();
        var ergebnis = await StintsAnwendenAsync(sf, besitzer, nummern, eingaben);
        await db.SaveChangesAsync();
        return ergebnis;
    }

    /// <summary>Aktuelle Stints als Eingabeliste (für Einzeländerungen über <see cref="StintsErsetzenAsync"/>).</summary>
    public async Task<List<StintEingabeDto>> StintEingabenAsync(Guid sessionFahrzeugId) =>
        await db.Stints.Where(st => st.SessionFahrzeugId == sessionFahrzeugId).OrderBy(st => st.VonRunde)
            .Select(st => new StintEingabeDto(st.Id, st.VonRunde, st.BisRunde, st.FahrerBenutzerId, st.Notizen))
            .ToListAsync();

    private async Task<List<Stint>> StintsAnwendenAsync(SessionFahrzeug sf, RenndatenBesitzer besitzer,
        IReadOnlySet<int> rundenNummern, IReadOnlyList<StintEingabeDto> eingaben)
    {
        var bestehend = await db.Stints.Where(st => st.SessionFahrzeugId == sf.Id).Include(st => st.SetupWerte).ToListAsync();

        var ids = eingaben.Where(e => e.Id is not null).Select(e => e.Id!.Value).ToList();
        if (ids.Count != ids.Distinct().Count()) throw RenndatenFehler.Ungueltig("Ein Stint kommt doppelt vor.");
        if (ids.Any(id => bestehend.All(b => b.Id != id))) throw RenndatenFehler.NichtGefunden("Stint nicht gefunden.");
        if (PruefeBereiche(eingaben, rundenNummern) is { } meldung) throw RenndatenFehler.Ungueltig(meldung);
        await PruefeFahrerAsync(besitzer, eingaben.Where(e => e.FahrerBenutzerId is not null).Select(e => e.FahrerBenutzerId!.Value));

        var fahrzeug = await db.Fahrzeuge.IgnoreQueryFilters().FirstAsync(f => f.Id == sf.FahrzeugId);
        var mitSetup = fahrzeug.Typ != FahrzeugTyp.Leihkart;

        foreach (var weg in bestehend.Where(b => !ids.Contains(b.Id)))
        {
            db.StintSetupWerte.RemoveRange(weg.SetupWerte);
            db.Stints.Remove(weg);
        }

        // In Reihenfolge der Runden, damit ein neuer Stint die Werte des (evtl. ebenfalls neuen) Stints davor übernimmt.
        var ergebnis = new Dictionary<StintEingabeDto, Stint>();
        IReadOnlyDictionary<Guid, string?>? werteDavor = null;
        foreach (var e in eingaben.OrderBy(e => e.VonRunde))
        {
            Stint st;
            if (e.Id is { } id)
            {
                st = bestehend.First(b => b.Id == id);
            }
            else
            {
                st = new Stint { SessionFahrzeugId = sf.Id };
                db.Stints.Add(st);
                if (mitSetup)
                {
                    werteDavor ??= (await FruehererStintAsync(sf))?.Werte;
                    foreach (var (feld, wert) in SetupLogik.Uebernehmen(werteDavor))
                        if (!string.IsNullOrWhiteSpace(wert))
                            st.SetupWerte.Add(new StintSetupWert { StintId = st.Id, SetupFeldId = feld, Wert = wert });
                }
            }
            st.VonRunde = e.VonRunde;
            st.BisRunde = e.BisRunde;
            st.FahrerBenutzerId = e.FahrerBenutzerId;
            st.Notizen = Leer(e.Notizen);
            werteDavor = Werte(st.SetupWerte);
            ergebnis[e] = st;
        }
        return eingaben.Select(e => ergebnis[e]).ToList();
    }

    /// <summary>Prüft Von/Bis, Lage in den Runden und Überlappung. null = in Ordnung, sonst deutsche Meldung.</summary>
    public static string? PruefeBereiche(IEnumerable<StintEingabeDto> stints, IReadOnlySet<int> rundenNummern)
    {
        var liste = stints.OrderBy(s => s.VonRunde).ToList();
        if (liste.Count == 0) return null;
        if (rundenNummern.Count == 0) return "Stints brauchen Runden. Bitte zuerst Runden eintragen.";
        var min = rundenNummern.Min();
        var max = rundenNummern.Max();
        StintEingabeDto? davor = null;
        foreach (var s in liste)
        {
            if (s.VonRunde > s.BisRunde) return $"Stint {s.VonRunde}–{s.BisRunde}: „Von“ liegt nach „Bis“.";
            if (s.VonRunde < min || s.BisRunde > max)
                return $"Stint {s.VonRunde}–{s.BisRunde} liegt außerhalb der Runden {min}–{max}.";
            if (davor is not null && s.VonRunde <= davor.BisRunde)
                return $"Die Stints {davor.VonRunde}–{davor.BisRunde} und {s.VonRunde}–{s.BisRunde} überlappen sich.";
            davor = s;
        }
        return null;
    }

    /// <summary>
    /// Fahrer eines Stints: bei Teamrennen ein Mitglied der Organisation (eine Fahrer-Rolle im Team ist bewusst nicht
    /// nötig, siehe Bericht 2C), im privaten Logbuch nur der Besitzer selbst.
    /// </summary>
    private async Task PruefeFahrerAsync(RenndatenBesitzer besitzer, IEnumerable<Guid> fahrerIds)
    {
        var ids = fahrerIds.Distinct().ToList();
        if (ids.Count == 0) return;
        int erlaubt;
        if (besitzer.OrganisationId is { } org)
            erlaubt = await db.OrgMitgliedschaften.Where(m => m.OrganisationId == org && ids.Contains(m.BenutzerId))
                .Select(m => m.BenutzerId).Distinct().CountAsync();
        else
            erlaubt = ids.Count(id => id == besitzer.BenutzerId);
        if (erlaubt != ids.Count) throw RenndatenFehler.Ungueltig("Der Fahrer ist kein Mitglied der Organisation.");
    }

    // ================================================================ Setup

    /// <summary>Wirft 400, wenn das Fahrzeug ein Leihkart ist (kein Setup).</summary>
    public async Task SetupMoeglichAsync(SessionFahrzeug sf)
    {
        var typ = await db.Fahrzeuge.IgnoreQueryFilters().Where(f => f.Id == sf.FahrzeugId).Select(f => f.Typ).FirstAsync();
        if (typ == FahrzeugTyp.Leihkart) throw RenndatenFehler.Ungueltig("Leihkarts haben kein Setup.");
    }

    /// <summary>Setup des Stints mit vorherigem Stint und Unterschieden dazu.</summary>
    public async Task<StintSetupDto> SetupAsync(Stint st)
    {
        var werte = Werte(await db.StintSetupWerte.Where(w => w.StintId == st.Id).ToListAsync());
        var vorher = await VorherigerStintAsync(st);
        var unterschiede = SetupLogik.Unterschiede(vorher?.Werte, werte);

        var feldIds = unterschiede.Select(u => u.FeldId).ToList();
        var felder = await db.SetupFelder.IgnoreQueryFilters().Where(f => feldIds.Contains(f.Id))
            .Select(f => new { f.Id, f.Name, f.Reihenfolge }).ToDictionaryAsync(f => f.Id);
        var sortiert = unterschiede
            .OrderBy(u => felder.TryGetValue(u.FeldId, out var f) ? f.Reihenfolge : int.MaxValue)
            .ThenBy(u => felder.TryGetValue(u.FeldId, out var f) ? f.Name : "")
            .Select(u => new SetupUnterschiedDto(u.FeldId, felder.TryGetValue(u.FeldId, out var f) ? f.Name : "Unbekanntes Feld", u.Alt, u.Neu))
            .ToList();
        return new StintSetupDto(st.Id, werte, vorher?.StintId, sortiert);
    }

    /// <summary>
    /// Setzt alle Setup-Werte des Stints (leere oder fehlende Felder werden entfernt). Felder müssen dem Besitzer gehören
    /// (oder global sein) und zum Fahrzeugtyp passen. Speichert.
    /// </summary>
    public async Task SetupSetzenAsync(Stint st, SessionFahrzeug sf, RenndatenBesitzer besitzer, IReadOnlyDictionary<Guid, string?> werte)
    {
        var typ = await db.Fahrzeuge.IgnoreQueryFilters().Where(f => f.Id == sf.FahrzeugId).Select(f => f.Typ).FirstAsync();
        var ids = werte.Where(w => !string.IsNullOrWhiteSpace(w.Value)).Select(w => w.Key).ToList();
        var erlaubt = await db.SetupFelder
            .Where(f => ids.Contains(f.Id) && f.Fahrzeugtyp == typ
                        && ((besitzer.OrganisationId != null && f.OrganisationId == besitzer.OrganisationId)
                            || (besitzer.BenutzerId != null && f.BenutzerId == besitzer.BenutzerId)
                            || (f.OrganisationId == null && f.BenutzerId == null)))
            .CountAsync();
        if (erlaubt != ids.Count) throw RenndatenFehler.Ungueltig("Unbekanntes Setup-Feld oder Feld für einen anderen Fahrzeugtyp.");
        await WerteSchreibenAsync(st, werte);
        await db.SaveChangesAsync();
    }

    /// <summary>Lädt eine Vorlage des Fahrzeugs in den Stint (<see cref="SetupLogik.VorlageLaden"/>). Speichert.</summary>
    public async Task VorlageLadenAsync(Stint st, SessionFahrzeug sf, Guid vorlageId)
    {
        var vorlage = await db.SetupVorlagen.Include(v => v.Werte).FirstOrDefaultAsync(v => v.Id == vorlageId)
                      ?? throw RenndatenFehler.NichtGefunden("Setup-Vorlage nicht gefunden.");
        if (vorlage.FahrzeugId != sf.FahrzeugId) throw RenndatenFehler.Ungueltig("Die Vorlage gehört zu einem anderen Fahrzeug.");

        var aktuell = Werte(await db.StintSetupWerte.Where(w => w.StintId == st.Id).ToListAsync());
        var neu = SetupLogik.VorlageLaden(aktuell, Werte(vorlage.Werte.Select(w => (w.SetupFeldId, w.Wert))));
        await WerteSchreibenAsync(st, neu);
        await db.SaveChangesAsync();
    }

    private async Task WerteSchreibenAsync(Stint st, IReadOnlyDictionary<Guid, string?> werte)
    {
        var bestehend = await db.StintSetupWerte.Where(w => w.StintId == st.Id).ToListAsync();
        foreach (var w in bestehend)
        {
            var neu = werte.GetValueOrDefault(w.SetupFeldId);
            if (string.IsNullOrWhiteSpace(neu)) db.StintSetupWerte.Remove(w);
            else if (w.Wert != neu.Trim()) w.Wert = neu.Trim();
        }
        foreach (var (feld, wert) in werte)
            if (!string.IsNullOrWhiteSpace(wert) && bestehend.All(b => b.SetupFeldId != feld))
                db.StintSetupWerte.Add(new StintSetupWert { StintId = st.Id, SetupFeldId = feld, Wert = wert.Trim() });
    }

    private sealed record StintWerte(Guid StintId, IReadOnlyDictionary<Guid, string?> Werte);

    /// <summary>
    /// Vorheriger Stint: der Stint mit der nächstkleineren VonRunde im selben Session-Fahrzeug, sonst
    /// <see cref="FruehererStintAsync"/>.
    /// </summary>
    private async Task<StintWerte?> VorherigerStintAsync(Stint st)
    {
        var davor = await db.Stints.Where(x => x.SessionFahrzeugId == st.SessionFahrzeugId && x.VonRunde < st.VonRunde && x.Id != st.Id)
            .OrderByDescending(x => x.VonRunde).Select(x => x.Id).FirstOrDefaultAsync();
        if (davor != Guid.Empty) return new StintWerte(davor, await WerteVonAsync(davor));
        var sf = await db.SessionFahrzeuge.FirstAsync(x => x.Id == st.SessionFahrzeugId);
        return await FruehererStintAsync(sf);
    }

    /// <summary>
    /// Letzter Stint desselben Fahrzeugs in einer früheren Session (Session-Datum davor; innerhalb der Session der Stint
    /// mit der höchsten Runde). null, wenn das Fahrzeug vorher nie gefahren ist.
    /// </summary>
    private async Task<StintWerte?> FruehererStintAsync(SessionFahrzeug sf)
    {
        var datum = await db.Sessions.Where(s => s.Id == sf.SessionId).Select(s => s.Datum).FirstAsync();
        var id = await (
                from st in db.Stints
                join x in db.SessionFahrzeuge on st.SessionFahrzeugId equals x.Id
                join s in db.Sessions on x.SessionId equals s.Id
                join v in db.Veranstaltungen on s.VeranstaltungId equals v.Id
                where x.FahrzeugId == sf.FahrzeugId && s.Datum < datum
                orderby s.Datum descending, st.VonRunde descending
                select st.Id)
            .FirstOrDefaultAsync();
        return id == Guid.Empty ? null : new StintWerte(id, await WerteVonAsync(id));
    }

    private async Task<IReadOnlyDictionary<Guid, string?>> WerteVonAsync(Guid stintId) =>
        Werte(await db.StintSetupWerte.Where(w => w.StintId == stintId).ToListAsync());

    private static Dictionary<Guid, string?> Werte(IEnumerable<StintSetupWert> werte) =>
        Werte(werte.Select(w => (w.SetupFeldId, w.Wert)));

    private static Dictionary<Guid, string?> Werte(IEnumerable<(Guid FeldId, string? Wert)> werte)
    {
        var d = new Dictionary<Guid, string?>();
        foreach (var (feld, wert) in werte)
            if (!string.IsNullOrWhiteSpace(wert)) d[feld] = wert;
        return d;
    }

    private static string? Leer(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
