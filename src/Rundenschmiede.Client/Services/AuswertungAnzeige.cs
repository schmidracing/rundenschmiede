using System.Globalization;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Auswertung;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>Anzeigetexte der Auswertung: Optionen, Arten, Quellen, Stints, Prozent-Abstände.</summary>
public static class AuswertungAnzeige
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Fenster als „0,5 s“.</summary>
    public static string Fenster(KennzahlOptionen optionen) =>
        (optionen.FensterMs / 1000m).ToString("0.0##", Invariant).Replace('.', ',') + " s";

    /// <summary>Ausreißer-Grenze als „7 %“.</summary>
    public static string Ausreisser(KennzahlOptionen optionen) =>
        optionen.AusreisserProzent.ToString("0.##", Invariant).Replace('.', ',') + " %";

    public static string Art(AuswertungArt art) => art switch
    {
        AuswertungArt.Fahrer => "Fahrer",
        AuswertungArt.Fahrzeug => "Fahrzeug",
        AuswertungArt.Stint => "Stint",
        _ => art.ToString()
    };

    public static string Quelle(DatenQuelle quelle) => quelle == DatenQuelle.Logbuch ? "Logbuch" : "Teamrennen";

    /// <summary>„Kart · Rotax Max Junior“ bzw. „Leihkart“.</summary>
    public static string Klasse(FahrzeugTyp typ, string? klasse) =>
        string.IsNullOrWhiteSpace(klasse) ? RennAnzeige.Fahrzeugtyp(typ) : $"{RennAnzeige.Fahrzeugtyp(typ)} · {klasse}";

    /// <summary>Abstand in Prozent: „+0,33 %“.</summary>
    public static string Prozent(Abstand? abstand) =>
        abstand is null ? "" : Zeitformat.Prozent(abstand.Prozent, 2, deutsch: true);

    /// <summary>Datum einer Session (UTC) in Ortszeit: „22.11.2026“.</summary>
    public static string Datum(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy", Invariant);

    /// <summary>„Lena · Kart 17 · Rennen · R 1–15“.</summary>
    public static string StintTitel(StintKandidatDto s) =>
        $"{s.FahrerName ?? "ohne Fahrer"} · {s.FahrzeugName} · {RennAnzeige.SessionTitel(s.SessionArt, s.SessionName)} · R {s.VonRunde}–{s.BisRunde}";

    /// <summary>Kurzer Spaltenkopf im Stint-Vergleich: „Lena · R 1–15“.</summary>
    public static string StintKurz(StintVergleichEintragDto s) => $"{s.FahrerName ?? "ohne Fahrer"} · R {s.VonRunde}–{s.BisRunde}";
}
