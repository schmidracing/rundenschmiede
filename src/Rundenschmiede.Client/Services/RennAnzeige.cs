using System.Globalization;
using MudBlazor;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Auswertung;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>Anzeigetexte für Renndaten: Session-Art, Ungültig-Gründe, Kennzahlen, Zeiträume.</summary>
public static class RennAnzeige
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Art(SessionArt art) => art switch
    {
        SessionArt.Training => "Training",
        SessionArt.Qualifying => "Qualifying",
        SessionArt.Rennen => "Rennen",
        _ => art.ToString()
    };

    /// <summary>„Rennen · Lauf 1“ oder nur „Rennen“.</summary>
    public static string SessionTitel(SessionArt art, string? name) =>
        string.IsNullOrWhiteSpace(name) ? Art(art) : $"{Art(art)} · {name}";

    public static string Grund(UngueltigGrund? grund) => grund switch
    {
        UngueltigGrund.Outlap => "Outlap",
        UngueltigGrund.Box => "Box",
        UngueltigGrund.Gelb => "Gelb",
        UngueltigGrund.Dreher => "Dreher",
        _ => "Sonstiges"
    };

    /// <summary>Gründe in der Reihenfolge für Auswahllisten (häufigste zuerst).</summary>
    public static IReadOnlyList<UngueltigGrund> Gruende { get; } =
        [UngueltigGrund.Outlap, UngueltigGrund.Box, UngueltigGrund.Gelb, UngueltigGrund.Dreher, UngueltigGrund.Sonstiges];

    public static string Fahrzeugtyp(FahrzeugTyp typ) => typ switch
    {
        FahrzeugTyp.Leihkart => "Leihkart",
        FahrzeugTyp.EigenesKart => "Kart",
        FahrzeugTyp.Auto => "Auto",
        _ => typ.ToString()
    };

    public static string FahrzeugIcon(FahrzeugTyp typ) => typ switch
    {
        FahrzeugTyp.Auto => Icons.Material.Filled.DirectionsCar,
        _ => Icons.Material.Filled.SportsMotorsports,
    };

    /// <summary>„28.11.2026“ oder „28.–29.11.2026“ bzw. „30.11.–01.12.2026“.</summary>
    public static string Zeitraum(DateOnly von, DateOnly bis)
    {
        if (von == bis) return Anzeige.Datum(von);
        if (von.Year == bis.Year && von.Month == bis.Month) return $"{von.Day:00}.–{Anzeige.Datum(bis)}";
        if (von.Year == bis.Year) return $"{von.ToString("dd.MM.", Invariant)}–{Anzeige.Datum(bis)}";
        return $"{Anzeige.Datum(von)} – {Anzeige.Datum(bis)}";
    }

    public static string Zeit(int? ms) => ms is { } m ? Zeitformat.Formatieren(m) : "–";

    public static string Zeit(double? ms) => ms is { } m ? Zeitformat.Formatieren((int)Math.Round(m)) : "–";

    /// <summary>Abstand in Sekunden mit drei Nachkommastellen: „+0,312 s“.</summary>
    public static string Abstand(int ms) => Zeitformat.AbstandDeutsch(ms, 3);

    /// <summary>„+0,157 s (+0,33 %)“.</summary>
    public static string Abstand(Abstand? abstand) =>
        abstand is null ? "–" : $"{Abstand(abstand.Ms)} ({Zeitformat.Prozent(abstand.Prozent, 2, deutsch: true)})";

    /// <summary>Standardabweichung als „0,451 s“.</summary>
    public static string Konstanz(double? ms) =>
        ms is { } m ? (m / 1000).ToString("0.000", Invariant).Replace('.', ',') + " s" : "–";

    /// <summary>„14 von 17 (82 %)“.</summary>
    public static string ImFenster(KennzahlErgebnis k) =>
        k.AnteilImFenster is { } anteil
            ? $"{k.RundenImFenster} von {k.AnzahlGueltig} ({Math.Round(anteil * 100, MidpointRounding.AwayFromZero).ToString(Invariant)} %)"
            : "–";

    /// <summary>Beschriftung für „Ø beste 5“, bei weniger Runden „Ø beste 3“.</summary>
    public static string BesteNTitel(KennzahlErgebnis k) =>
        k.DurchschnittBesteUnvollstaendig && k.DurchschnittBesteAnzahl > 0 ? $"Ø beste {k.DurchschnittBesteAnzahl}" : "Ø beste 5";

    /// <summary>Dezimalzahl mit Komma, ohne überflüssige Nullen: „9,5“.</summary>
    public static string Zahl(decimal wert) => wert.ToString("0.##", Invariant).Replace('.', ',');

    /// <summary>Runden für die Rechenlogik aus Shared.</summary>
    public static List<RundenDaten> RundenDaten(IEnumerable<RundeDto> runden) =>
        runden.Select(r => new RundenDaten(r.Nummer, r.ZeitMs, r.Gueltig)).ToList();

    /// <summary>Darf der Benutzer in der Organisation Veranstaltungen anlegen (Org-Admin oder Teamleiter)?</summary>
    public static bool DarfVeranstaltungAnlegen(AktuellerBenutzer benutzer, Guid orgId) =>
        benutzer.IstOrgAdmin(orgId) || benutzer.RollenIn(orgId).Any(r => r.Rolle == TeamRolle.Teamleiter);
}
