using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Auswertung;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Auswertung;

// Schlankes Speicher-Modell für die Auswertung. Wird von AuswertungDienst.LadenAsync mit wenigen gesammelten Abfragen
// gefüllt (keine Abfragen pro Runde/Stint) und danach nur noch im Speicher gefiltert und gruppiert.

public sealed record AwVeranstaltung(
    Guid Id, string Name, Guid? TeamId, string? TeamName, string? TeamFarbe, Guid? OrganisationId, Guid? BenutzerId,
    Guid StreckeId, DateOnly Von, DateOnly Bis)
{
    public DatenQuelle Quelle => TeamId is null ? DatenQuelle.Logbuch : DatenQuelle.Teamrennen;
}

public sealed record AwSession(Guid Id, AwVeranstaltung V, SessionArt Art, string? Name, DateTime Datum, int? FeldBestzeitMs);

public sealed record AwFahrzeug(Guid Id, string Name, FahrzeugTyp Typ, string? Klasse, string? Kartnummer)
{
    /// <summary>Leihkart und eigenes Kart gelten beim Vergleich als Kart.</summary>
    public bool IstKart => Typ != FahrzeugTyp.Auto;
}

public sealed record AwSessionFahrzeug(Guid Id, AwSession S, AwFahrzeug F);

public sealed record AwStint(Guid Id, AwSessionFahrzeug Sf, int VonRunde, int BisRunde, Guid? FahrerId, string? FahrerName);

/// <param name="Stint">Stint, in dessen Bereich die Runde liegt (null = keinem Stint zugeordnet).</param>
public sealed record AwRunde(AwSessionFahrzeug Sf, AwStint? Stint, int Nummer, int ZeitMs, bool Gueltig)
{
    public RundenDaten Daten => new(Nummer, ZeitMs, Gueltig);
}

public sealed record AwStrecke(Guid Id, string Name, string? Ort, string? Variante, bool Offiziell);

/// <summary>Geladene Renndaten einer Menge von Veranstaltungen.</summary>
public sealed record AuswertungsDaten(
    IReadOnlyList<AwVeranstaltung> Veranstaltungen,
    IReadOnlyList<AwSession> Sessions,
    IReadOnlyList<AwSessionFahrzeug> SessionFahrzeuge,
    IReadOnlyList<AwStint> Stints,
    IReadOnlyList<AwRunde> Runden,
    IReadOnlyDictionary<Guid, AwStrecke> Strecken)
{
    /// <summary>Behält nur Session-Fahrzeuge (samt Stints und Runden), die die Bedingung erfüllen.</summary>
    public AuswertungsDaten Filtern(Func<AwSessionFahrzeug, bool> bedingung)
    {
        var sfs = SessionFahrzeuge.Where(bedingung).ToList();
        var ids = sfs.Select(sf => sf.Id).ToHashSet();
        return this with
        {
            SessionFahrzeuge = sfs,
            Stints = Stints.Where(st => ids.Contains(st.Sf.Id)).ToList(),
            Runden = Runden.Where(r => ids.Contains(r.Sf.Id)).ToList(),
        };
    }

    public string StreckeName(Guid streckeId) => Strecken.TryGetValue(streckeId, out var s) ? s.Name : "";
}

/// <summary>
/// Alles, womit in einer Bezugs-Veranstaltung verglichen werden darf (schon nach den Vergleichsregeln gefiltert).
/// </summary>
/// <param name="Session">Bezugs-Session, null = ganze Veranstaltung.</param>
/// <param name="HatKart">In der Bezugs-Veranstaltung (bzw. Session) fahren Karts.</param>
/// <param name="HatAuto">In der Bezugs-Veranstaltung (bzw. Session) fahren Autos.</param>
/// <param name="Ich">Eingeloggter Benutzer (für „IchSelbst“).</param>
public sealed record Vergleichsraum(
    AwVeranstaltung Bezug,
    AwSession? Session,
    AuswertungsDaten Daten,
    int? FeldBestzeitMs,
    bool HatKart,
    bool HatAuto,
    Guid Ich);
