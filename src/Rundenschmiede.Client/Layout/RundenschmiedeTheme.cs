using MudBlazor;

namespace Rundenschmiede.Client.Layout;

/// <summary>
/// MudBlazor-Theme nach dem Design (docs/design/DESIGN.md, wwwroot/css/rundenschmiede.css).
/// Nur dunkles Design. Farben stehen hier und als CSS-Variablen --rs-* im Stylesheet, bitte beide gleich halten.
/// </summary>
public static class RundenschmiedeTheme
{
    public const string Hintergrund = "#0E0F11";   // --rs-bg
    public const string Menue = "#16181C";         // --rs-nav
    public const string Flaeche = "#1C1F24";       // --rs-surface
    public const string Flaeche2 = "#24282E";      // --rs-surface-2
    public const string Stahl = "#2A2E35";         // --rs-steel
    public const string Rahmen = "#3A3F47";        // --rs-border
    public const string Text = "#F5F6F7";          // --rs-text
    public const string Text2 = "#C9CDD3";         // --rs-text-2
    public const string Gedaempft = "#9BA1AB";     // --rs-muted
    public const string Akzent = "#FF5A1F";        // --rs-accent
    public const string AkzentText = "#FF8A5C";    // --rs-accent-text
    public const string Warnung = "#FFB020";       // --rs-warn
    public const string Bestzeit = "#B57BFF";      // --rs-best
    public const string PersoenlicheBestzeit = "#3DDC84"; // --rs-pb

    private static readonly string[] Inter = ["Inter", "system-ui", "sans-serif"];
    private static readonly string[] Barlow = ["Barlow Condensed", "sans-serif"];

    public static MudTheme Erstellen() => new()
    {
        PaletteDark = new PaletteDark
        {
            Black = Hintergrund,
            Primary = Akzent,
            PrimaryContrastText = Hintergrund,
            Secondary = Akzent,
            SecondaryContrastText = Hintergrund,
            Tertiary = Bestzeit,
            Info = "#5BC0EB",
            Success = PersoenlicheBestzeit,
            SuccessContrastText = Hintergrund,
            Warning = Warnung,
            WarningContrastText = Hintergrund,
            Error = "#FF5C5C",
            Dark = Stahl,
            AppbarBackground = Menue,
            AppbarText = Text,
            Background = Hintergrund,
            BackgroundGray = Flaeche2,
            Surface = Flaeche,
            DrawerBackground = Menue,
            DrawerText = Text2,
            DrawerIcon = Text2,
            TextPrimary = Text,
            TextSecondary = Gedaempft,
            TextDisabled = "#6B717A",
            ActionDefault = Text2,
            ActionDisabled = "#6B717A",
            ActionDisabledBackground = Stahl,
            LinesDefault = Rahmen,
            LinesInputs = Rahmen,
            TableLines = Stahl,
            TableStriped = Flaeche2,
            TableHover = Flaeche2,
            Divider = Stahl,
            DividerLight = Stahl,
            OverlayDark = "rgba(14,15,17,0.7)",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Inter },
            H1 = new H1Typography { FontFamily = Barlow, FontWeight = "800", TextTransform = "uppercase" },
            H2 = new H2Typography { FontFamily = Barlow, FontWeight = "800", TextTransform = "uppercase" },
            H3 = new H3Typography { FontFamily = Barlow, FontWeight = "800", TextTransform = "uppercase" },
            H4 = new H4Typography { FontFamily = Barlow, FontWeight = "800", TextTransform = "uppercase" },
            H5 = new H5Typography { FontFamily = Barlow, FontWeight = "800", TextTransform = "uppercase" },
            H6 = new H6Typography { FontFamily = Barlow, FontWeight = "800", TextTransform = "uppercase" },
            Button = new ButtonTypography { FontFamily = Inter, FontWeight = "600", TextTransform = "none" },
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "10px",
            DrawerWidthLeft = "260px",
        },
    };
}
