using Rundenschmiede.Shared;

namespace Rundenschmiede.Client.Components.Diagramme;

/// <summary>Beschriftung der Diagrammachsen.</summary>
public static class DiagrammAchse
{
    /// <summary>Millisekunden als Rundenzeit („1:02.345“), auf der Achse ohne Tausendstel-Rauschen.</summary>
    public static string Zeit(double ms) => Zeitformat.Formatieren((int)Math.Round(ms));
}
