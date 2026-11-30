using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Rundenschmiede.Client.Services;

/// <summary>Kopiert Text in die Zwischenablage und baut aus relativen Links der API vollständige Adressen.</summary>
public sealed class Zwischenablage(IJSRuntime js, NavigationManager navigation)
{
    /// <summary>
    /// true, wenn das Kopieren geklappt hat. Ohne sicheren Kontext (http über LAN-IP) oder ohne Erlaubnis
    /// kommt false: Dann den Text zum Markieren anzeigen.
    /// </summary>
    public async Task<bool> KopierenAsync(string text)
    {
        try
        {
            await js.InvokeVoidAsync("navigator.clipboard.writeText", text);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Relativer Pfad aus der API (z. B. <c>/einladung/abc</c>) → vollständige URL der App.</summary>
    public string VollstaendigeUrl(string relativerPfad) =>
        navigation.BaseUri + relativerPfad.TrimStart('/');
}
