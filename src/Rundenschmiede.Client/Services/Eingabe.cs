using System.ComponentModel.DataAnnotations;

namespace Rundenschmiede.Client.Services;

/// <summary>Einfache Eingabeprüfungen für Dialoge. Gibt die Fehlermeldung zurück oder null, wenn alles passt.</summary>
public static class Eingabe
{
    private static readonly EmailAddressAttribute EmailPruefung = new();

    public static string? Pflicht(string? wert, string meldung) =>
        string.IsNullOrWhiteSpace(wert) ? meldung : null;

    public static string? Email(string? wert) =>
        string.IsNullOrWhiteSpace(wert) ? "Bitte eine E-Mail-Adresse angeben."
        : !EmailPruefung.IsValid(wert.Trim()) ? "Bitte eine gültige E-Mail-Adresse angeben."
        : null;
}
