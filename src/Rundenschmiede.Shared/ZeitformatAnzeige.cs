namespace Rundenschmiede.Shared;

/// <summary>Rundenzeiten für die Oberfläche nach Design: deutsches Komma, typografisches Minus.</summary>
public static partial class Zeitformat
{
    /// <summary>Rundenzeit für die Anzeige: <c>52,184</c>, ab einer Minute <c>1:31,820</c>.</summary>
    public static string Anzeige(int ms) => MitKomma(Formatieren(ms)).Replace("-", Minus);

    /// <summary>
    /// Abstand für die Anzeige mit Vorzeichen: <c>−0,212</c>, <c>+0,282</c>, ab einer Minute <c>+1:02,345</c>, gleich: <c>±0,000</c>.
    /// </summary>
    public static string AbstandAnzeige(int differenzMs)
    {
        var vorzeichen = differenzMs < 0 ? Minus : differenzMs > 0 ? "+" : "±";
        return vorzeichen + Anzeige((int)Math.Min(Math.Abs((long)differenzMs), int.MaxValue));
    }
}
