using Microsoft.JSInterop;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Kleine Einstellungen im localStorage des Browsers (z. B. gewählte Organisation, Hell/Dunkel).
/// Fehler (privater Modus, gesperrt) werden geschluckt: Dann gibt es eben keinen gespeicherten Wert.
/// </summary>
public sealed class LokalerSpeicher(IJSRuntime js)
{
    private const string Praefix = "rundenschmiede.";

    public async Task<string?> LesenAsync(string schluessel)
    {
        try
        {
            return await js.InvokeAsync<string?>("localStorage.getItem", Praefix + schluessel);
        }
        catch
        {
            return null;
        }
    }

    public async Task SchreibenAsync(string schluessel, string? wert)
    {
        try
        {
            if (wert is null)
                await js.InvokeVoidAsync("localStorage.removeItem", Praefix + schluessel);
            else
                await js.InvokeVoidAsync("localStorage.setItem", Praefix + schluessel, wert);
        }
        catch
        {
            // Speichern ist nur Komfort
        }
    }
}
