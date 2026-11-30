using MudBlazor;

namespace Rundenschmiede.Client.Components.Dialoge;

/// <summary>Gemeinsame Einstellungen und Hilfen für Dialoge.</summary>
public static class DialogStandard
{
    /// <summary>Volle Breite bis "Small": am Handy fast bildschirmfüllend, am PC kompakt.</summary>
    public static DialogOptions Optionen => new()
    {
        MaxWidth = MaxWidth.Small,
        FullWidth = true,
        CloseButton = true,
        BackdropClick = false,
    };

    /// <summary>Ja/Nein-Abfrage. true nur, wenn bestätigt wurde.</summary>
    public static async Task<bool> BestaetigenAsync(IDialogService dialoge, string titel, string text, string jaText)
    {
        var antwort = await dialoge.ShowMessageBoxAsync(titel, text, yesText: jaText, cancelText: "Abbrechen",
            options: new DialogOptions { MaxWidth = MaxWidth.ExtraSmall, FullWidth = true });
        return antwort == true;
    }

    /// <summary>Öffnet einen Dialog und liefert dessen Ergebnis, null bei Abbruch.</summary>
    public static async Task<T?> ErgebnisAsync<T>(IDialogReference dialog) where T : class
    {
        var ergebnis = await dialog.Result;
        return ergebnis is { Canceled: false, Data: T daten } ? daten : null;
    }
}
