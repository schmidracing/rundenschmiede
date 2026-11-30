namespace Rundenschmiede.Shared.Auswertung;

/// <summary>Einstellungen für den Stint-Vorschlag.</summary>
/// <param name="BoxFaktor">
/// Eine Runde gilt als Boxenrunde, wenn sie langsamer als Median × Faktor ist. Standard 1,2 (20 % langsamer):
/// Normale Streuung, Verkehr und einzelne Gelbphasen bleiben meist unter 10–15 %, ein Boxenstopp
/// (Boxengasse mit Tempolimit, Fahrerwechsel) kostet beim Kart und Auto typischerweise 20 s und mehr,
/// also deutlich über 20 % einer üblichen Rundenzeit von 40–120 s.
/// </param>
/// <param name="MinRunden">Mindestanzahl Runden (ohne erste Runde) für eine Boxenerkennung; darunter ist der Median nicht belastbar. Standard 3.</param>
public sealed record StintOptionen(double BoxFaktor = 1.2, int MinRunden = 3)
{
    /// <summary>Standardwerte.</summary>
    public static StintOptionen Standard { get; } = new();
}

/// <summary>Vorgeschlagene Stint-Grenzen (Rundennummern, inklusive).</summary>
public sealed record StintGrenze(int VonRunde, int BisRunde);

/// <summary>Vorschlag, eine Runde als ungültig zu markieren.</summary>
public sealed record RundenMarkierung(int Nummer, UngueltigGrund Grund);

/// <summary>Ergebnis des Stint-Vorschlags.</summary>
/// <param name="Stints">Vorgeschlagene Stints in Reihenfolge; leer ohne Runden.</param>
/// <param name="Ungueltig">Vorgeschlagene ungültige Runden mit Grund (erste Runde und Runde nach Box = Outlap, Boxenrunde = Box, weitere langsame Runden = Gelb).</param>
/// <param name="BoxenRunden">Als Boxen-Einfahrt erkannte Rundennummern.</param>
/// <param name="MedianMs">Median der Rundenzeiten (ohne erste Runde); <c>null</c>, wenn nicht berechnet.</param>
/// <param name="SchwelleMs">Ab dieser Zeit (exklusiv) gilt eine Runde als langsam; <c>null</c>, wenn nicht berechnet.</param>
/// <param name="Hinweise">Deutsche Hinweise für die Vorschau, z. B. bei mehrdeutigen Blöcken langsamer Runden.</param>
public sealed record StintVorschlagErgebnis(
    IReadOnlyList<StintGrenze> Stints,
    IReadOnlyList<RundenMarkierung> Ungueltig,
    IReadOnlyList<int> BoxenRunden,
    double? MedianMs,
    double? SchwelleMs,
    IReadOnlyList<string> Hinweise);

/// <summary>Schlägt Stint-Grenzen und ungültige Runden anhand langsamer Boxenrunden vor.</summary>
public static class StintVorschlag
{
    /// <summary>
    /// Erkennt Boxenrunden (langsamer als Median × <see cref="StintOptionen.BoxFaktor"/>) und schlägt Stints vor:
    /// Die Boxen-Einfahrt-Runde beendet einen Stint, ab der nächsten Runde (immer als Outlap vorgeschlagen) beginnt der neue.
    /// Mehrere langsame Runden hintereinander (Gelbphase, Safety Car, In- und Outlap) zählen als ein Block:
    /// Die langsamste Runde des Blocks gilt als Boxenrunde, die direkt folgende als Outlap, die übrigen langsamen als Gelb.
    /// Die erste Runde ist immer Outlap und nie Boxenrunde. Eine langsame letzte Runde wird als Box markiert,
    /// beendet aber keinen Stint. Ob eine Runde bereits ungültig ist, spielt für die Erkennung keine Rolle.
    /// </summary>
    public static StintVorschlagErgebnis Berechne(IEnumerable<RundenDaten> runden, StintOptionen? optionen = null)
    {
        optionen ??= StintOptionen.Standard;
        var liste = runden.OrderBy(r => r.Nummer).ToList();
        var hinweise = new List<string>();

        if (liste.Count == 0)
            return new StintVorschlagErgebnis([], [], [], null, null, hinweise);

        var markierungen = new Dictionary<int, UngueltigGrund> { [liste[0].Nummer] = UngueltigGrund.Outlap };
        var boxen = new List<int>();
        double? median = null;
        double? schwelle = null;

        var rest = liste.Skip(1).Select(r => r.ZeitMs).ToList();
        if (rest.Count < Math.Max(1, optionen.MinRunden))
        {
            hinweise.Add("Zu wenige Runden für eine Boxenerkennung – nur die erste Runde wird als Outlap vorgeschlagen.");
        }
        else
        {
            median = Statistik.Median(rest);
            // decimal, damit z. B. 60.000 × 1,2 exakt 72.000 ergibt (Grenze genau getroffen = nicht langsam)
            schwelle = (double)((decimal)median.Value * (decimal)optionen.BoxFaktor);

            var i = 1;
            while (i < liste.Count)
            {
                if (liste[i].ZeitMs <= schwelle) { i++; continue; }

                // Block aufeinanderfolgender langsamer Runden
                var start = i;
                while (i < liste.Count && liste[i].ZeitMs > schwelle) i++;
                var block = liste.GetRange(start, i - start);

                var box = block.OrderByDescending(r => r.ZeitMs).ThenBy(r => r.Nummer).First();
                boxen.Add(box.Nummer);
                var boxIndex = block.IndexOf(box);
                for (var b = 0; b < block.Count; b++)
                {
                    var grund = b == boxIndex ? UngueltigGrund.Box
                        : b == boxIndex + 1 ? UngueltigGrund.Outlap
                        : UngueltigGrund.Gelb;
                    markierungen[block[b].Nummer] = grund;
                }

                if (block.Count >= 3)
                    hinweise.Add($"Runden {block[0].Nummer}–{block[^1].Nummer} sind alle langsam (Gelbphase/Safety Car?). Runde {box.Nummer} als Boxenrunde vorgeschlagen – bitte prüfen.");
            }
        }

        // Stints: Boxenrunde beendet den Stint, wenn danach noch Runden folgen.
        var stints = new List<StintGrenze>();
        var von = liste[0].Nummer;
        foreach (var box in boxen.Where(b => b != liste[^1].Nummer))
        {
            stints.Add(new StintGrenze(von, box));
            von = liste[liste.FindIndex(r => r.Nummer == box) + 1].Nummer;
            markierungen[von] = UngueltigGrund.Outlap;
        }
        stints.Add(new StintGrenze(von, liste[^1].Nummer));

        var ungueltig = markierungen
            .OrderBy(m => m.Key)
            .Select(m => new RundenMarkierung(m.Key, m.Value))
            .ToList();

        return new StintVorschlagErgebnis(stints, ungueltig, boxen, median, schwelle, hinweise);
    }
}
