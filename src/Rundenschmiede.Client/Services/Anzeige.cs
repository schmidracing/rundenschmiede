using System.Globalization;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>Einheitliche Anzeige von Datum, Rollen und Status in der Oberfläche.</summary>
public static class Anzeige
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Datum(DateOnly datum) => datum.ToString("dd.MM.yyyy", Invariant);

    /// <summary>UTC-Zeitpunkt aus der API in Ortszeit des Browsers: "14.12.2026 18:30".</summary>
    public static string DatumZeit(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm", Invariant);

    /// <summary>Von/Bis einer Rolle: "seit 01.03.2026" oder "01.03.2026 – 30.06.2026".</summary>
    public static string Zeitraum(DateOnly von, DateOnly? bis) =>
        bis is { } b ? $"{Datum(von)} – {Datum(b)}" : $"seit {Datum(von)}";

    public static string Rolle(TeamRolle rolle) => rolle switch
    {
        TeamRolle.Teamleiter => "Teamleiter",
        TeamRolle.Mechaniker => "Mechaniker",
        TeamRolle.Fahrer => "Fahrer",
        _ => rolle.ToString()
    };

    public static string Status(EinladungStatus status) => status switch
    {
        EinladungStatus.Offen => "Offen",
        EinladungStatus.Angenommen => "Angenommen",
        EinladungStatus.Abgelaufen => "Abgelaufen",
        _ => status.ToString()
    };

    /// <summary>Heute nach Ortszeit des Browsers.</summary>
    public static DateOnly Heute => DateOnly.FromDateTime(DateTime.Now);
}
