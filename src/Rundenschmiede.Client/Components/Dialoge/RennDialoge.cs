using MudBlazor;

namespace Rundenschmiede.Client.Components.Dialoge;

/// <summary>Dialog-Einstellungen für die Renndaten: am Handy (Breakpoint Xs) im Vollbild, sonst wie <see cref="DialogStandard"/>.</summary>
public static class RennDialoge
{
    public static async Task<DialogOptions> OptionenAsync(IBrowserViewportService viewport, MaxWidth breite = MaxWidth.Small)
    {
        var handy = false;
        try
        {
            handy = await viewport.GetCurrentBreakpointAsync() == Breakpoint.Xs;
        }
        catch (Exception)
        {
            // Ohne Fenstergröße normal anzeigen
        }

        return new DialogOptions
        {
            MaxWidth = breite,
            FullWidth = true,
            FullScreen = handy,
            CloseButton = true,
            BackdropClick = false,
        };
    }
}
