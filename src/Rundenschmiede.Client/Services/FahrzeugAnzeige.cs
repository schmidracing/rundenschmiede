using System.Globalization;
using MudBlazor;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>Einheitliche Anzeige von Fahrzeugtypen und Strecken.</summary>
public static class FahrzeugAnzeige
{
    public static string Typ(FahrzeugTyp typ) => typ switch
    {
        FahrzeugTyp.Leihkart => "Leihkart",
        FahrzeugTyp.EigenesKart => "Eigenes Kart",
        FahrzeugTyp.Auto => "Auto",
        _ => typ.ToString()
    };

    public static string TypMehrzahl(FahrzeugTyp typ) => typ switch
    {
        FahrzeugTyp.Leihkart => "Leihkarts",
        FahrzeugTyp.EigenesKart => "Eigene Karts",
        FahrzeugTyp.Auto => "Autos",
        _ => typ.ToString()
    };

    public static string Icon(FahrzeugTyp typ) => typ switch
    {
        FahrzeugTyp.Leihkart => Icons.Material.Filled.ConfirmationNumber,
        FahrzeugTyp.EigenesKart => Icons.Material.Filled.SportsMotorsports,
        _ => Icons.Material.Filled.DirectionsCar
    };

    /// <summary>„Wachauring“ oder „Pannoniaring – Grand Prix“.</summary>
    public static string Strecke(StreckeDto strecke) =>
        string.IsNullOrWhiteSpace(strecke.Variante) ? strecke.Name : $"{strecke.Name} – {strecke.Variante}";

    /// <summary>„1.050 m“ oder null, wenn unbekannt.</summary>
    public static string? Laenge(int? meter) =>
        meter is { } m ? m.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.') + " m" : null;
}
