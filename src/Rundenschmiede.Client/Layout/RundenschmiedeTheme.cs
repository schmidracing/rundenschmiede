using MudBlazor;

namespace Rundenschmiede.Client.Layout;

/// <summary>Sportliches Theme: dunkles Blau und Anthrazit, Rot als Akzent.</summary>
public static class RundenschmiedeTheme
{
    public const string Anthrazit = "#1c2128";
    public const string Dunkelblau = "#0f2a4a";
    public const string Rot = "#e10600";

    public static MudTheme Erstellen() => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = Dunkelblau,
            Secondary = Rot,
            Tertiary = "#2f6fb3",
            AppbarBackground = Anthrazit,
            AppbarText = "#ffffff",
            Background = "#f3f5f8",
            Surface = "#ffffff",
            DrawerBackground = "#ffffff",
            DrawerText = "#1c2128",
            DrawerIcon = Dunkelblau,
            TextPrimary = "#1c2128",
            TextSecondary = "#55606e",
            Success = "#1e8e3e",
            Error = "#c62828",
            TableStriped = "#f6f8fb",
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#5b9be0",
            Secondary = "#ff3b30",
            Tertiary = "#8ab4f8",
            AppbarBackground = "#0d1117",
            AppbarText = "#e6edf3",
            Background = "#11151b",
            BackgroundGray = "#171c23",
            Surface = "#1a2029",
            DrawerBackground = "#151a21",
            DrawerText = "#d0d7de",
            DrawerIcon = "#8ab4f8",
            TextPrimary = "#e6edf3",
            TextSecondary = "#9aa6b2",
            ActionDefault = "#9aa6b2",
            LinesDefault = "#2b333d",
            TableLines = "#2b333d",
            TableStriped = "#1e252f",
            Divider = "#2b333d",
            Success = "#3fb950",
            Error = "#f85149",
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "6px",
            DrawerWidthLeft = "250px",
        },
    };
}
