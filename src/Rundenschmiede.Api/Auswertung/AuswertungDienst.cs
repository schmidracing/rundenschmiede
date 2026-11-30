using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Renndaten;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Auswertung;
using Rundenschmiede.Shared.Dtos;
using Rundenschmiede.Shared.Setup;

namespace Rundenschmiede.Api.Auswertung;

/// <summary>
/// Auswertung (Konzept Kap. 7): Rangliste, Vergleich mit Rundenverlauf, Stint-Vergleich mit Setup-Unterschieden,
/// Fahreransicht, persönliche Streckenübersicht und Saison-Fortschritt.
/// Prüft <b>keine</b> Rechte: die Controller bestimmen vorher über den Berechtigungsdienst, welche Veranstaltungen
/// geladen werden dürfen. Alle Kennzahlen kommen aus Shared (<see cref="Kennzahlen"/>, <see cref="Rangliste"/>,
/// <see cref="BestzeitVergleich"/>, <see cref="SetupLogik"/>).
/// Daten werden je Aufruf mit wenigen gesammelten Abfragen geladen (<see cref="LadenAsync"/>) und im Speicher gruppiert.
/// Fehler in der Eingabe werfen <see cref="RenndatenFehler"/>.
/// </summary>
public class AuswertungDienst(AppDbContext db)
{
    public const int MaxAuswahl = 50;
    public const int MaxStints = 20;

    // ================================================================ Optionen

    /// <summary>Kennzahl-Optionen aus optionalen Parametern (Standard laut Konzept). Wirft 400 bei ungültigen Werten.</summary>
    public static KennzahlOptionen Optionen(double? ausreisserProzent, int? fensterMs)
    {
        if (ausreisserProzent is { } a && (double.IsNaN(a) || a < 0 || a > 100))
            throw RenndatenFehler.Ungueltig("Ausreißer-Grenze muss zwischen 0 und 100 % liegen.");
        if (fensterMs is { } f && (f < 0 || f > 60_000))
            throw RenndatenFehler.Ungueltig("Das Fenster muss zwischen 0 und 60 000 ms liegen.");
        var standard = KennzahlOptionen.Standard;
        return standard with
        {
            AusreisserProzent = ausreisserProzent ?? standard.AusreisserProzent,
            FensterMs = fensterMs ?? standard.FensterMs,
        };
    }

    // ================================================================ Laden

    /// <summary>
    /// Lädt Veranstaltungen samt Sessions, Fahrzeugen, Stints, Runden und Strecken mit je einer Abfrage pro Tabelle.
    /// Gelöschte Datensätze fehlen (Query-Filter); Fahrzeuge und Strecken auch dann, wenn sie in den Stammdaten gelöscht sind.
    /// </summary>
    public async Task<AuswertungsDaten> LadenAsync(IEnumerable<Guid> veranstaltungIds)
    {
        var ids = veranstaltungIds.Distinct().ToList();
        var vs = (await db.Veranstaltungen.Where(v => ids.Contains(v.Id))
                .Select(v => new
                {
                    v.Id, v.Name, v.TeamId,
                    TeamName = v.Team == null ? null : v.Team.Name,
                    TeamFarbe = v.Team == null ? null : v.Team.Farbe,
                    OrgId = v.Team == null ? (Guid?)null : v.Team.OrganisationId,
                    v.BenutzerId, v.StreckeId, v.Von, v.Bis,
                })
                .ToListAsync())
            .ToDictionary(v => v.Id, v => new AwVeranstaltung(v.Id, v.Name, v.TeamId, v.TeamName, v.TeamFarbe, v.OrgId,
                v.BenutzerId, v.StreckeId, v.Von, v.Bis));

        var vIds = vs.Keys.ToList();
        var sessions = (await db.Sessions.Where(s => vIds.Contains(s.VeranstaltungId))
                .Select(s => new { s.Id, s.VeranstaltungId, s.Art, s.Name, s.Datum, s.FeldBestzeitMs })
                .ToListAsync())
            .ToDictionary(s => s.Id, s => new AwSession(s.Id, vs[s.VeranstaltungId], s.Art, s.Name, s.Datum, s.FeldBestzeitMs));

        var sIds = sessions.Keys.ToList();
        var sfRoh = await db.SessionFahrzeuge.Where(x => sIds.Contains(x.SessionId))
            .Select(x => new { x.Id, x.SessionId, x.FahrzeugId }).ToListAsync();
        var fIds = sfRoh.Select(x => x.FahrzeugId).Distinct().ToList();
        var fahrzeuge = (await db.Fahrzeuge.IgnoreQueryFilters().Where(f => fIds.Contains(f.Id))
                .Select(f => new { f.Id, f.Name, f.Typ, f.Klasse, f.Kartnummer })
                .ToListAsync())
            .ToDictionary(f => f.Id, f => new AwFahrzeug(f.Id, FahrzeugName(f.Name, f.Kartnummer), f.Typ,
                string.IsNullOrWhiteSpace(f.Klasse) ? null : f.Klasse.Trim(), f.Kartnummer));
        var sfs = sfRoh.ToDictionary(x => x.Id, x => new AwSessionFahrzeug(x.Id, sessions[x.SessionId],
            fahrzeuge.GetValueOrDefault(x.FahrzeugId) ?? new AwFahrzeug(x.FahrzeugId, "Unbekanntes Fahrzeug", FahrzeugTyp.Leihkart, null, null)));

        var sfIds = sfs.Keys.ToList();
        var stintRoh = await db.Stints.Where(st => sfIds.Contains(st.SessionFahrzeugId))
            .Select(st => new { st.Id, st.SessionFahrzeugId, st.VonRunde, st.BisRunde, st.FahrerBenutzerId }).ToListAsync();
        var fahrerIds = stintRoh.Where(st => st.FahrerBenutzerId != null).Select(st => st.FahrerBenutzerId!.Value).Distinct().ToList();
        var namen = await db.Users.Where(u => fahrerIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName ?? "");
        var stints = stintRoh
            .Select(st => new AwStint(st.Id, sfs[st.SessionFahrzeugId], st.VonRunde, st.BisRunde, st.FahrerBenutzerId,
                st.FahrerBenutzerId is { } fid ? namen.GetValueOrDefault(fid, "Unbekannt") : null))
            .OrderBy(st => st.Sf.S.Datum).ThenBy(st => st.Sf.Id).ThenBy(st => st.VonRunde)
            .ToList();
        var stintsJeSf = stints.ToLookup(st => st.Sf.Id);

        var runden = (await db.Runden.Where(r => sfIds.Contains(r.SessionFahrzeugId))
                .Select(r => new { r.SessionFahrzeugId, r.Nummer, r.ZeitMs, r.Gueltig })
                .ToListAsync())
            .Select(r => new AwRunde(sfs[r.SessionFahrzeugId],
                stintsJeSf[r.SessionFahrzeugId].FirstOrDefault(st => st.VonRunde <= r.Nummer && r.Nummer <= st.BisRunde),
                r.Nummer, r.ZeitMs, r.Gueltig))
            .OrderBy(r => r.Sf.S.Datum).ThenBy(r => r.Sf.S.Id).ThenBy(r => r.Sf.Id).ThenBy(r => r.Nummer)
            .ToList();

        var streckenIds = vs.Values.Select(v => v.StreckeId).Distinct().ToList();
        var strecken = await db.Strecken.IgnoreQueryFilters().Where(s => streckenIds.Contains(s.Id))
            .Select(s => new AwStrecke(s.Id, s.Name, s.Ort, s.Variante, s.Offiziell))
            .ToDictionaryAsync(s => s.Id);

        return new AuswertungsDaten(vs.Values.ToList(), sessions.Values.OrderBy(s => s.Datum).ToList(), sfs.Values.ToList(),
            stints, runden, strecken);
    }

    // ================================================================ Vergleichsraum

    /// <summary>
    /// Lädt den Vergleichsraum einer Bezugs-Veranstaltung nach den Vergleichsregeln:
    /// Bezug komplett (bzw. nur die Session); dazu aus den gleichen Veranstaltungen anderer Teams nur Karts und nur, wenn
    /// im Bezug Karts fahren (mit Session: dort nur Sessions gleicher Art am gleichen Tag). Autos anderer Teams nie.
    /// </summary>
    /// <param name="gleicheVeranstaltungen">Vom Berechtigungsdienst bestimmte gleiche Veranstaltungen anderer Teams (oder leer).</param>
    public async Task<Vergleichsraum> VergleichsraumAsync(Guid bezugId, Guid? sessionId, IReadOnlyCollection<Guid> gleicheVeranstaltungen, Guid ich)
    {
        var daten = await LadenAsync([bezugId, .. gleicheVeranstaltungen]);
        var bezug = daten.Veranstaltungen.FirstOrDefault(v => v.Id == bezugId)
                    ?? throw RenndatenFehler.NichtGefunden("Veranstaltung nicht gefunden.");
        AwSession? session = null;
        if (sessionId is { } sid)
            session = daten.Sessions.FirstOrDefault(s => s.Id == sid && s.V.Id == bezugId)
                      ?? throw RenndatenFehler.NichtGefunden("Session nicht gefunden.");

        var eigene = daten.SessionFahrzeuge.Where(sf => sf.S.V.Id == bezugId && (session is null || sf.S.Id == session.Id)).ToList();
        var hatKart = eigene.Any(sf => sf.F.IstKart);
        var hatAuto = eigene.Any(sf => !sf.F.IstKart);

        var gefiltert = daten.Filtern(sf => sf.S.V.Id == bezugId
            ? session is null || sf.S.Id == session.Id
            : hatKart && sf.F.IstKart
                      && (session is null || (sf.S.Art == session.Art && sf.S.Datum.Date == session.Datum.Date)));
        var genutzt = gefiltert.SessionFahrzeuge.Select(sf => sf.S.V.Id).ToHashSet();
        gefiltert = gefiltert with
        {
            Veranstaltungen = gefiltert.Veranstaltungen.Where(v => v.Id == bezugId || genutzt.Contains(v.Id))
                .OrderBy(v => v.Id != bezugId).ThenBy(v => v.TeamName).ToList(),
        };

        int? feld = session is not null
            ? session.FeldBestzeitMs is > 0 ? session.FeldBestzeitMs : null
            : daten.Sessions.Where(s => s.V.Id == bezugId && s.FeldBestzeitMs is > 0).Min(s => s.FeldBestzeitMs);

        return new Vergleichsraum(bezug, session, gefiltert, feld, hatKart, hatAuto, ich);
    }

    /// <summary>Auswahlliste: alle Fahrer, Fahrzeuge und Stints im Vergleichsraum.</summary>
    public VergleichsKandidatenDto Kandidaten(Vergleichsraum raum)
    {
        var d = raum.Daten;
        var fahrer = Eintraege(raum, AuswertungArt.Fahrer)
            .Select(e => (e, kz: Kennzahlen.Berechne(e.Runden.Select(r => r.Daten))))
            .OrderBy(x => x.kz.SchnellsteMs ?? int.MaxValue).ThenBy(x => x.e.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new FahrerKandidatDto(x.e.Id, x.e.Name, x.e.IchSelbst, x.e.AnderesTeam, x.e.TeamNamen,
                x.e.Sfs.Select(sf => sf.F.Id).Distinct().ToList(), x.kz.SchnellsteMs, x.kz.AnzahlGueltig))
            .ToList();

        var fahrzeugInfo = d.SessionFahrzeuge.Select(sf => sf.F).DistinctBy(f => f.Id).ToDictionary(f => f.Id);
        var fahrzeuge = Eintraege(raum, AuswertungArt.Fahrzeug)
            .Select(e => (e, f: fahrzeugInfo[e.Id], kz: Kennzahlen.Berechne(e.Runden.Select(r => r.Daten))))
            .OrderBy(x => x.e.AnderesTeam).ThenBy(x => x.e.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new FahrzeugKandidatDto(x.e.Id, x.e.Name, x.f.Typ, x.f.Klasse, x.f.Kartnummer, x.e.IchSelbst,
                x.e.AnderesTeam, x.e.TeamNamen, x.kz.SchnellsteMs, x.kz.AnzahlGueltig))
            .ToList();

        var rundenJeStint = d.Runden.Where(r => r.Stint is not null).ToLookup(r => r.Stint!.Id);
        var stints = d.Stints
            .Select(st =>
            {
                var kz = Kennzahlen.Berechne(rundenJeStint[st.Id].Select(r => r.Daten));
                return new StintKandidatDto(st.Id, st.Sf.S.V.Id, st.Sf.S.V.TeamName, st.Sf.S.V.Id != raum.Bezug.Id,
                    st.Sf.S.Id, st.Sf.S.Art, st.Sf.S.Name, st.Sf.S.Datum, st.Sf.F.Id, st.Sf.F.Name, st.Sf.F.Typ,
                    st.FahrerId, st.FahrerName, st.FahrerId == raum.Ich, st.VonRunde, st.BisRunde, kz.SchnellsteMs, kz.AnzahlGueltig);
            })
            .ToList();

        return new VergleichsKandidatenDto(raum.Bezug.Id, raum.Session?.Id, raum.HatKart, raum.HatAuto,
            d.Veranstaltungen.Select(v => VeranstaltungDto(d, v, v.Id == raum.Bezug.Id)).ToList(),
            fahrer, fahrzeuge, stints);
    }

    /// <summary>
    /// Rangliste und Rundenverläufe. Ohne <paramref name="auswahl"/> alle Einträge des Vergleichsraums, sonst nur die
    /// ausgewählten (Reihenfolge der Verläufe wie die Auswahl). Prüft die Auto-Regel (nur Fahrer im selben Auto).
    /// </summary>
    public VergleichDto Vergleichen(Vergleichsraum raum, AuswertungArt art, IReadOnlyList<Guid>? auswahl, Guid? fahrzeugId,
        KennzahlOptionen optionen)
    {
        if (!Enum.IsDefined(art)) throw RenndatenFehler.Ungueltig("Unbekannte Art der Einträge (Fahrer, Fahrzeug oder Stint).");
        if (fahrzeugId is { } fz)
        {
            if (raum.Daten.SessionFahrzeuge.All(sf => sf.F.Id != fz))
                throw RenndatenFehler.NichtGefunden("Fahrzeug in dieser Auswertung nicht gefunden.");
            raum = raum with { Daten = raum.Daten.Filtern(sf => sf.F.Id == fz) };
        }

        var eintraege = Eintraege(raum, art);
        if (auswahl is not null)
        {
            if (auswahl.Count == 0) throw RenndatenFehler.Ungueltig("Bitte mindestens einen Eintrag auswählen.");
            if (auswahl.Count > MaxAuswahl) throw RenndatenFehler.Ungueltig($"Höchstens {MaxAuswahl} Einträge auswählen.");
            var nachId = eintraege.ToDictionary(e => e.Id);
            if (auswahl.Any(id => !nachId.ContainsKey(id)))
                throw RenndatenFehler.NichtGefunden("Mindestens ein ausgewählter Eintrag ist nicht vorhanden oder nicht vergleichbar.");
            eintraege = auswahl.Distinct().Select(id => nachId[id]).ToList();
        }
        AutoRegelPruefen(eintraege, art);

        var zeilen = RanglistenZeilen(eintraege, raum.FeldBestzeitMs, optionen);
        var rangliste = new RanglisteDto(art, raum.Bezug.Id, raum.Session?.Id, fahrzeugId, raum.FeldBestzeitMs, optionen, zeilen);
        var verlaeufe = eintraege.Select(e => new RundenVerlaufDto(e.Id, e.Name, Verlauf(e.Runden))).ToList();
        return new VergleichDto(rangliste, verlaeufe);
    }

    // ================================================================ Stint-Vergleich

    /// <summary>
    /// Kennzahlen je Stint und Setup-Unterschiede. <paramref name="daten"/> muss die Veranstaltungen aller Stints enthalten.
    /// </summary>
    public async Task<StintVergleichDto> StintVergleichAsync(AuswertungsDaten daten, IReadOnlyList<Guid> stintIds, bool alleFelder,
        KennzahlOptionen optionen)
    {
        var nachId = daten.Stints.ToDictionary(st => st.Id);
        var stints = stintIds.Select(id => nachId.TryGetValue(id, out var st) ? st : throw RenndatenFehler.NichtGefunden("Stint nicht gefunden."))
            .ToList();
        var rundenJeStint = daten.Runden.Where(r => r.Stint is not null).ToLookup(r => r.Stint!.Id);

        var rangliste = Rangliste.Erstelle(
                stints.Select(st => new RanglistenEingabe(st.Id.ToString(), StintName(st), rundenJeStint[st.Id].Select(r => r.Daten).ToList())),
                null, optionen)
            .ToDictionary(z => Guid.Parse(z.Id));

        var eintraege = stints.Select(st =>
        {
            var z = rangliste[st.Id];
            return new StintVergleichEintragDto(st.Id, st.Sf.S.V.Id, st.Sf.S.V.Name, st.Sf.S.Id, st.Sf.S.Art, st.Sf.S.Name,
                st.Sf.S.Datum, st.Sf.F.Id, st.Sf.F.Name, st.Sf.F.Typ, st.FahrerId, st.FahrerName, st.VonRunde, st.BisRunde,
                z.Platz, z.Kennzahlen, z.AbstandZumSchnellsten, Verlauf(rundenJeStint[st.Id]));
        }).ToList();

        // Setup-Werte aller Stints mit einer Abfrage
        var ids = stints.Select(st => st.Id).ToList();
        var werteRoh = await db.StintSetupWerte.Where(w => ids.Contains(w.StintId))
            .Select(w => new { w.StintId, w.SetupFeldId, w.Wert }).ToListAsync();
        var werte = stints.Select(st => (IReadOnlyDictionary<Guid, string?>)werteRoh
                .Where(w => w.StintId == st.Id && !string.IsNullOrWhiteSpace(w.Wert))
                .GroupBy(w => w.SetupFeldId)
                .ToDictionary(g => g.Key, g => (string?)g.First().Wert!.Trim()))
            .ToList();

        // Unterschiedlich ist ein Feld, wenn sich ein Stint vom ersten unterscheidet (dann sind nicht alle gleich).
        var unterschiedlich = werte.Skip(1).SelectMany(w => SetupLogik.Unterschiede(werte[0], w)).Select(u => u.FeldId).ToHashSet();
        var feldIds = werte.SelectMany(w => w.Keys).Distinct().Where(id => alleFelder || unterschiedlich.Contains(id)).ToList();
        var felder = await db.SetupFelder.IgnoreQueryFilters().Where(f => feldIds.Contains(f.Id))
            .Select(f => new { f.Id, f.Name, f.Einheit, f.Gruppe, f.Reihenfolge }).ToDictionaryAsync(f => f.Id);

        var setup = feldIds
            .Select(id => (id, f: felder.GetValueOrDefault(id)))
            .OrderBy(x => x.f?.Reihenfolge ?? int.MaxValue).ThenBy(x => x.f?.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new SetupVergleichZeileDto(x.id, x.f?.Name ?? "Unbekanntes Feld", x.f?.Einheit, x.f?.Gruppe,
                werte.Select(w => w.GetValueOrDefault(x.id)).ToList(), unterschiedlich.Contains(x.id)))
            .ToList();

        return new StintVergleichDto(eintraege, setup, optionen);
    }

    // ================================================================ Fahreransicht

    /// <summary>
    /// Meine Runden: in Teamrennen die Runden meiner Stints; im eigenen Logbuch alle Runden außer in Stints mit anderem Fahrer.
    /// Teamrennen und Logbuch laufen hier zusammen.
    /// </summary>
    public static IEnumerable<AwRunde> MeineRunden(AuswertungsDaten d, Guid ich) =>
        d.Runden.Where(r => r.Sf.S.V.TeamId is not null
            ? r.Stint?.FahrerId == ich
            : r.Sf.S.V.BenutzerId == ich && (r.Stint?.FahrerId is null || r.Stint.FahrerId == ich));

    /// <summary>Meine Veranstaltungen mit Bestzeit und Platz in der Fahrer-Rangliste (neueste zuerst).</summary>
    public List<MeineVeranstaltungDto> MeineVeranstaltungen(AuswertungsDaten d, Guid ich, IReadOnlyDictionary<Guid, string> orgNamen)
    {
        var meine = MeineRunden(d, ich).ToLookup(r => r.Sf.S.V.Id);
        var alleJeV = d.Runden.ToLookup(r => r.Sf.S.V.Id);
        var stintsJeV = d.Stints.ToLookup(st => st.Sf.S.V.Id);

        return d.Veranstaltungen
            .Select(v =>
            {
                var runden = meine[v.Id].ToList();
                var kz = Kennzahlen.Berechne(runden.Select(r => r.Daten));
                int? platz = null;
                var anzahl = 0;
                if (v.TeamId is not null && kz.SchnellsteMs is { } best)
                {
                    // Vergleichsgruppe: Kart = alle Karts der Veranstaltung, Auto = das Auto meiner Bestzeit
                    var auto = runden.First(r => r.Gueltig && r.ZeitMs == best).Sf.F;
                    bool InGruppe(AwSessionFahrzeug sf) => auto.IstKart ? sf.F.IstKart : sf.F.Id == auto.Id;
                    var eingaben = stintsJeV[v.Id].Where(st => st.FahrerId is not null && InGruppe(st.Sf))
                        .GroupBy(st => st.FahrerId!.Value)
                        .Select(g =>
                        {
                            var stintIds = g.Select(st => st.Id).ToHashSet();
                            return new RanglistenEingabe(g.Key.ToString(), g.First().FahrerName ?? "",
                                alleJeV[v.Id].Where(r => r.Stint is not null && stintIds.Contains(r.Stint.Id)).Select(r => r.Daten).ToList());
                        });
                    var zeilen = Rangliste.Erstelle(eingaben);
                    platz = zeilen.FirstOrDefault(z => z.Id == ich.ToString())?.Platz;
                    anzahl = zeilen.Count(z => z.Platz is not null);
                }
                return new MeineVeranstaltungDto(v.Id, v.Name, v.Quelle, v.OrganisationId,
                    v.OrganisationId is { } o ? orgNamen.GetValueOrDefault(o) : null, v.TeamId, v.TeamName,
                    v.StreckeId, d.StreckeName(v.StreckeId), v.Von, v.Bis,
                    kz.SchnellsteMs, kz.DurchschnittBesteMs, kz.AnzahlGueltig, platz, anzahl);
            })
            .OrderByDescending(x => x.Von).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Persönliche Streckenübersicht: je Strecke und Fahrzeugklasse (Typ + Klasse) die beste gültige Runde.
    /// </summary>
    /// <param name="von">Nur Sessions ab diesem Datum (einschließlich).</param>
    /// <param name="bis">Nur Sessions bis zu diesem Datum (einschließlich).</param>
    public List<MeineStreckeDto> MeineStrecken(AuswertungsDaten d, Guid ich, DateOnly? von, DateOnly? bis)
    {
        var runden = ImZeitraum(MeineRunden(d, ich), von, bis);
        return runden
            .GroupBy(r => (r.Sf.S.V.StreckeId, r.Sf.F.Typ, Klasse: KlassenSchluessel(r.Sf.F.Klasse)))
            .Select(g =>
            {
                // Bestzeit je Session über die Shared-Kennzahlen, dann die schnellste Session (bei Gleichstand die frühere)
                var beste = g.GroupBy(r => r.Sf.S.Id)
                    .Select(s => (Runden: s.ToList(), Kz: Kennzahlen.Berechne(s.Select(r => r.Daten))))
                    .Where(s => s.Kz.SchnellsteMs is not null)
                    .OrderBy(s => s.Kz.SchnellsteMs).ThenBy(s => s.Runden[0].Sf.S.Datum)
                    .FirstOrDefault();
                if (beste.Runden is null) return null;
                var runde = beste.Runden.First(r => r.Gueltig && r.ZeitMs == beste.Kz.SchnellsteMs);
                var s = runde.Sf.S;
                return new
                {
                    g.Key.StreckeId,
                    Dto = new StreckenKlasseDto(g.Key.Typ, g.First().Sf.F.Klasse, beste.Kz.SchnellsteMs!.Value, s.Datum, s.V.Quelle,
                        s.V.Id, s.V.Name, s.Id, runde.Sf.F.Id, runde.Sf.F.Name,
                        g.Where(r => r.Gueltig).Select(r => r.Sf.S.V.Id).Distinct().Count(), g.Count(r => r.Gueltig)),
                };
            })
            .Where(x => x is not null)
            .GroupBy(x => x!.StreckeId)
            .Select(g =>
            {
                var strecke = d.Strecken.GetValueOrDefault(g.Key);
                var klassen = g.Select(x => x!.Dto).OrderBy(k => k.BestzeitMs).ToList();
                return new MeineStreckeDto(g.Key, strecke?.Name ?? "", strecke?.Ort, strecke?.Variante, strecke?.Offiziell ?? false,
                    klassen[0].BestzeitMs, klassen);
            })
            .OrderBy(s => s.StreckeName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Saison-Fortschritt: je Strecke und Fahrzeugklasse eine Reihe, je Veranstaltung bzw. Session ein Punkt mit Bestzeit,
    /// Ø beste 5 und laufender persönlicher Bestzeit.
    /// </summary>
    public List<FortschrittReiheDto> Fortschritt(AuswertungsDaten d, Guid ich, Guid? streckeId, DateOnly? von, DateOnly? bis,
        FortschrittJe je, KennzahlOptionen optionen)
    {
        var runden = ImZeitraum(MeineRunden(d, ich), von, bis).Where(r => streckeId is null || r.Sf.S.V.StreckeId == streckeId);
        return runden
            .GroupBy(r => (r.Sf.S.V.StreckeId, r.Sf.F.Typ, Klasse: KlassenSchluessel(r.Sf.F.Klasse)))
            .Select(g =>
            {
                var punkte = new List<FortschrittPunktDto>();
                int? bisher = null;
                var gruppen = je == FortschrittJe.Session
                    ? g.GroupBy(r => r.Sf.S.Id).Select(x => x.ToList())
                    : g.GroupBy(r => r.Sf.S.V.Id).Select(x => x.ToList());
                foreach (var (liste, kz) in gruppen
                             .Select(liste => (liste, kz: Kennzahlen.Berechne(liste.Select(r => r.Daten), optionen)))
                             .Where(x => x.kz.SchnellsteMs is not null)
                             .OrderBy(x => x.liste.Where(r => r.Gueltig).Min(r => r.Sf.S.Datum)))
                {
                    var best = kz.SchnellsteMs!.Value;
                    var neu = bisher is null || best < bisher;
                    bisher = BestzeitVergleich.NeueBestzeitMs(bisher, best);
                    var erste = liste.Where(r => r.Gueltig).MinBy(r => r.Sf.S.Datum)!.Sf.S;
                    punkte.Add(new FortschrittPunktDto(erste.Datum, erste.V.Id, erste.V.Name,
                        je == FortschrittJe.Session ? erste.Id : null, je == FortschrittJe.Session ? erste.Art : null, erste.V.Quelle,
                        best, kz.DurchschnittBesteMs, kz.DurchschnittBesteUnvollstaendig, kz.KonstanzMs, kz.AnzahlGueltig,
                        bisher.Value, neu));
                }
                return new FortschrittReiheDto(g.Key.StreckeId, d.StreckeName(g.Key.StreckeId), g.Key.Typ, g.First().Sf.F.Klasse, punkte);
            })
            .Where(r => r.Punkte.Count > 0)
            .OrderBy(r => r.StreckeName, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.FahrzeugTyp).ThenBy(r => r.Klasse)
            .ToList();
    }

    // ================================================================ Hilfen

    /// <summary>Ein Eintrag der Rangliste mit seinen Runden (und Session-Fahrzeugen für die Auto-Regel).</summary>
    private sealed record Eintrag(Guid Id, string Name, IReadOnlyList<AwRunde> Runden, IReadOnlyList<AwSessionFahrzeug> Sfs,
        IReadOnlyList<string> TeamNamen, bool IchSelbst, bool AnderesTeam);

    private static List<Eintrag> Eintraege(Vergleichsraum raum, AuswertungArt art)
    {
        var d = raum.Daten;
        var bezug = raum.Bezug.Id;
        var rundenJeStint = d.Runden.Where(r => r.Stint is not null).ToLookup(r => r.Stint!.Id);
        var rundenJeSf = d.Runden.ToLookup(r => r.Sf.Id);

        IReadOnlyList<string> Teams(IEnumerable<AwSessionFahrzeug> sfs) =>
            sfs.Select(sf => sf.S.V.TeamName).OfType<string>().Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToList();

        return art switch
        {
            AuswertungArt.Fahrer => d.Stints.Where(st => st.FahrerId is not null)
                .GroupBy(st => st.FahrerId!.Value)
                .Select(g =>
                {
                    var sfs = g.Select(st => st.Sf).DistinctBy(sf => sf.Id).ToList();
                    return new Eintrag(g.Key, g.First().FahrerName ?? "Unbekannt",
                        g.SelectMany(st => rundenJeStint[st.Id]).ToList(), sfs, Teams(sfs), g.Key == raum.Ich,
                        sfs.All(sf => sf.S.V.Id != bezug));
                })
                .ToList(),
            AuswertungArt.Fahrzeug => d.SessionFahrzeuge
                .GroupBy(sf => sf.F.Id)
                .Select(g =>
                {
                    var sfIds = g.Select(sf => sf.Id).ToHashSet();
                    return new Eintrag(g.Key, g.First().F.Name, g.SelectMany(sf => rundenJeSf[sf.Id]).ToList(), g.ToList(),
                        Teams(g), d.Stints.Any(st => st.FahrerId == raum.Ich && sfIds.Contains(st.Sf.Id)),
                        g.All(sf => sf.S.V.Id != bezug));
                })
                .ToList(),
            _ => d.Stints
                .Select(st => new Eintrag(st.Id, StintName(st), rundenJeStint[st.Id].ToList(), [st.Sf], Teams([st.Sf]),
                    st.FahrerId == raum.Ich, st.Sf.S.V.Id != bezug))
                .ToList(),
        };
    }

    /// <summary>
    /// Kart und Auto nie mischen. Beim Auto Fahrer und Stints nur im selben Auto vergleichen
    /// (Fahrzeuge dürfen untereinander verglichen werden).
    /// </summary>
    private static void AutoRegelPruefen(IEnumerable<Eintrag> eintraege, AuswertungArt art)
    {
        var fahrzeuge = eintraege.SelectMany(e => e.Sfs).Select(sf => sf.F).DistinctBy(f => f.Id).ToList();
        if (fahrzeuge.Any(f => f.IstKart) && fahrzeuge.Any(f => !f.IstKart))
            throw RenndatenFehler.Ungueltig("Kart und Auto lassen sich nicht miteinander vergleichen. Bitte ein Fahrzeug wählen.");
        if (art != AuswertungArt.Fahrzeug && fahrzeuge.Count(f => !f.IstKart) > 1)
            throw RenndatenFehler.Ungueltig("Beim Auto vergleichst du nur Fahrer im selben Auto. Bitte ein Fahrzeug wählen.");
    }

    private static List<RanglistenZeileDto> RanglistenZeilen(IReadOnlyList<Eintrag> eintraege, int? feldBestzeitMs, KennzahlOptionen optionen)
    {
        var nachId = eintraege.ToDictionary(e => e.Id.ToString());
        return Rangliste.Erstelle(
                eintraege.Select(e => new RanglistenEingabe(e.Id.ToString(), e.Name, e.Runden.Select(r => r.Daten).ToList())),
                feldBestzeitMs, optionen)
            .Select(z =>
            {
                var e = nachId[z.Id];
                return new RanglistenZeileDto(z.Platz, e.Id, e.Name, e.TeamNamen, e.IchSelbst, e.AnderesTeam, z.Kennzahlen,
                    z.AbstandZumSchnellsten, z.AbstandZurFeldBestzeit);
            })
            .ToList();
    }

    private static List<RundenPunktDto> Verlauf(IEnumerable<AwRunde> runden) =>
        runden.OrderBy(r => r.Sf.S.Datum).ThenBy(r => r.Sf.S.Id).ThenBy(r => r.Sf.Id).ThenBy(r => r.Nummer)
            .Select((r, i) => new RundenPunktDto(i + 1, r.Nummer, r.ZeitMs, r.Gueltig, r.Sf.S.Id))
            .ToList();

    private static AuswertungVeranstaltungDto VeranstaltungDto(AuswertungsDaten d, AwVeranstaltung v, bool istBezug) =>
        new(v.Id, v.Name, v.TeamId, v.TeamName, v.TeamFarbe, v.StreckeId, d.StreckeName(v.StreckeId), v.Von, v.Bis, istBezug);

    private static string StintName(AwStint st) =>
        $"{st.FahrerName ?? "Ohne Fahrer"} · {st.Sf.F.Name} · {st.Sf.S.Name ?? st.Sf.S.Art.ToString()} · R{st.VonRunde}–{st.BisRunde}";

    private static string FahrzeugName(string? name, string? kartnummer)
    {
        if (!string.IsNullOrWhiteSpace(name)) return name;
        return kartnummer is { Length: > 0 } nr ? $"Kart {nr}" : "Fahrzeug";
    }

    private static string KlassenSchluessel(string? klasse) => klasse?.Trim().ToUpperInvariant() ?? "";

    private static IEnumerable<AwRunde> ImZeitraum(IEnumerable<AwRunde> runden, DateOnly? von, DateOnly? bis) =>
        runden.Where(r =>
        {
            var tag = DateOnly.FromDateTime(r.Sf.S.Datum);
            return (von is null || tag >= von) && (bis is null || tag <= bis);
        });
}
