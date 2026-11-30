namespace Rundenschmiede.Client.Components.Diagramme;

/// <summary>
/// Farben der Diagrammlinien für hellen und dunklen Hintergrund. Rot (Akzent) zuerst, danach gut unterscheidbare Farben.
/// </summary>
public static class DiagrammFarben
{
    private static readonly string[] Hell =
    [
        "#e10600", "#2f6fb3", "#1e8e3e", "#e08a00", "#7b3fb0", "#00838f", "#c2185b", "#5d6b2f", "#455a64", "#8d6e63",
    ];

    private static readonly string[] Dunkel =
    [
        "#ff5a52", "#6ea8ff", "#4cc76a", "#ffb547", "#b98cff", "#4dd0e1", "#f06292", "#c0ca33", "#90a4ae", "#bcaaa4",
    ];

    public static string[] Palette(bool dunkel) => dunkel ? Dunkel : Hell;
}
