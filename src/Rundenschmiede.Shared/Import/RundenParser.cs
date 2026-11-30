using System.Globalization;
using System.Text;

namespace Rundenschmiede.Shared.Import;

/// <summary>Eine erfolgreich gelesene Runde aus dem Import.</summary>
/// <param name="Nummer">Rundennummer (aus der Eingabe oder fortlaufend vergeben).</param>
/// <param name="ZeitMs">Rundenzeit in Millisekunden.</param>
/// <param name="Zeile">Zeilennummer in der Eingabe (ab 1).</param>
public sealed record GeparsteRunde(int Nummer, int ZeitMs, int Zeile);

/// <summary>Eine Zeile, die nicht gelesen werden konnte.</summary>
/// <param name="Zeile">Zeilennummer in der Eingabe (ab 1).</param>
/// <param name="Text">Originaltext der Zeile.</param>
/// <param name="Grund">Deutsche Fehlerbeschreibung für die Vorschau.</param>
public sealed record ImportFehler(int Zeile, string Text, string Grund);

/// <summary>Ergebnis eines Imports: gelesene Runden und fehlerhafte Zeilen.</summary>
public sealed record ImportErgebnis(IReadOnlyList<GeparsteRunde> Runden, IReadOnlyList<ImportFehler> Fehler)
{
    /// <summary>True, wenn keine Fehler aufgetreten sind.</summary>
    public bool OhneFehler => Fehler.Count == 0;
}

/// <summary>
/// Liest Rundenzeiten aus eingefügtem Text (eine Zeit pro Zeile, optional mit Rundennummer)
/// oder aus CSV-Inhalt mit Kopfzeile.
/// </summary>
public static class RundenParser
{
    private static readonly string[] ZeitSpalten =
        ["zeit", "rundenzeit", "time", "laptime", "lapzeit", "zeitrunde"];

    private static readonly string[] RundenSpalten =
        ["runde", "rundennr", "rundennummer", "nr", "nummer", "lap", "lapnr", "lapno", "lapnumber", "#"];

    private static readonly char[] Trenner = ['\t', ';', ',', ' '];

    /// <summary>
    /// Liest Rundenzeiten. Unterstützt Zeilen wie <c>1:02.345</c>, <c>1  1:02.345</c>, <c>1;1:02.345</c>,
    /// <c>1,"1:02,345"</c>, Tab-getrennt sowie CSV mit Kopfzeile (Spalten Zeit/Rundenzeit/Time/Lap time und Runde/Lap).
    /// Leere Zeilen werden ignoriert. Fehlt die Rundennummer, wird fortlaufend (letzte Nummer + 1) nummeriert.
    /// Doppelte Rundennummern werden als Fehler gemeldet.
    /// </summary>
    public static ImportErgebnis Parse(string? text)
    {
        var runden = new List<GeparsteRunde>();
        var fehler = new List<ImportFehler>();
        if (string.IsNullOrWhiteSpace(text)) return new ImportErgebnis(runden, fehler);

        var zeilen = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        Kopf? kopf = null;
        var ersteDatenzeile = true;
        var letzteNummer = 0;
        var vergeben = new HashSet<int>();

        for (var i = 0; i < zeilen.Length; i++)
        {
            var roh = zeilen[i].TrimStart('﻿');
            var zeileNr = i + 1;
            if (string.IsNullOrWhiteSpace(roh)) continue;

            if (ersteDatenzeile)
            {
                ersteDatenzeile = false;
                if (Zeitformat.TryParse(roh, out _) == false && ErkenneKopf(roh) is { } k)
                {
                    if (k.ZeitIndex < 0)
                    {
                        fehler.Add(new ImportFehler(zeileNr, roh, "Kopfzeile ohne Zeit-Spalte (erwartet z. B. „Zeit“, „Rundenzeit“, „Time“ oder „Lap time“)."));
                        return new ImportErgebnis(runden, fehler);
                    }
                    kopf = k;
                    continue;
                }
            }

            var (nummer, zeitMs, grund) = kopf is null ? LeseZeile(roh) : LeseCsvZeile(roh, kopf);
            if (grund is not null)
            {
                fehler.Add(new ImportFehler(zeileNr, roh, grund));
                continue;
            }

            var nr = nummer ?? letzteNummer + 1;
            if (!vergeben.Add(nr))
            {
                fehler.Add(new ImportFehler(zeileNr, roh, $"Rundennummer {nr} kommt doppelt vor."));
                continue;
            }
            letzteNummer = nr;
            runden.Add(new GeparsteRunde(nr, zeitMs, zeileNr));
        }

        return new ImportErgebnis(runden, fehler);
    }

    private sealed record Kopf(char Trenner, int ZeitIndex, int RundeIndex);

    private static Kopf? ErkenneKopf(string zeile)
    {
        foreach (var trenner in Trenner)
        {
            var felder = Teile(zeile, trenner);
            if (trenner == ' ') felder = felder.Where(f => f.Length > 0).ToList();
            var zeit = -1;
            var runde = -1;
            for (var i = 0; i < felder.Count; i++)
            {
                var name = Normalisiere(felder[i]);
                if (zeit < 0 && ZeitSpalten.Contains(name)) zeit = i;
                else if (runde < 0 && RundenSpalten.Contains(name)) runde = i;
            }
            if (zeit >= 0 || runde >= 0)
            {
                // Bei Leerzeichen getrennten Köpfen wie "Lap time" lieber einen anderen Trenner versuchen.
                if (trenner == ' ' && zeit < 0) continue;
                return new Kopf(trenner, zeit, runde);
            }
        }
        // Sieht wie eine Kopfzeile aus (getrennte Felder, nur Text, keine Zahlen), aber ohne bekannte Spalte:
        // als Kopf ohne Zeit melden, damit nicht jede Folgezeile falsch gelesen wird.
        foreach (var trenner in Trenner.Where(t => t != ' ' && zeile.Contains(t)))
        {
            var felder = Teile(zeile, trenner).Where(f => f.Length > 0).ToList();
            if (felder.Count >= 2 && felder.All(f => f.Any(char.IsLetter) && !f.Any(char.IsDigit)))
                return new Kopf(trenner, -1, -1);
        }
        return null;
    }

    private static string Normalisiere(string feld)
    {
        var sb = new StringBuilder();
        foreach (var c in feld.Trim().ToLowerInvariant())
        {
            if (c is ' ' or '_' or '-' or '.' or '(' or ')' or '[' or ']') continue;
            sb.Append(c);
        }
        var s = sb.ToString();
        // Einheitenangaben wie "Zeit (s)" tolerieren
        foreach (var einheit in new[] { "ms", "s", "sek" })
            if (s.Length > einheit.Length && (ZeitSpalten.Contains(s[..^einheit.Length])) && s.EndsWith(einheit, StringComparison.Ordinal))
                return s[..^einheit.Length];
        return s;
    }

    private static (int? Nummer, int ZeitMs, string? Grund) LeseCsvZeile(string zeile, Kopf kopf)
    {
        var felder = Teile(zeile, kopf.Trenner);
        if (kopf.Trenner == ' ') felder = felder.Where(f => f.Length > 0).ToList();
        if (kopf.ZeitIndex >= felder.Count) return (null, 0, "Zeit-Spalte fehlt in dieser Zeile.");

        var zeitText = felder[kopf.ZeitIndex];
        if (zeitText.Length == 0) return (null, 0, "Keine Zeit angegeben.");
        if (!Zeitformat.TryParse(zeitText, out var ms)) return (null, 0, $"Zeit „{zeitText}“ nicht lesbar oder unplausibel.");

        int? nummer = null;
        if (kopf.RundeIndex >= 0 && kopf.RundeIndex < felder.Count && felder[kopf.RundeIndex].Length > 0)
        {
            if (!TryNummer(felder[kopf.RundeIndex], out var nr))
                return (null, 0, $"Rundennummer „{felder[kopf.RundeIndex]}“ nicht lesbar.");
            nummer = nr;
        }
        return (nummer, ms, null);
    }

    private static (int? Nummer, int ZeitMs, string? Grund) LeseZeile(string zeile)
    {
        var ohneAnfuehrung = zeile.Trim().Trim('"').Trim();
        if (Zeitformat.TryParse(ohneAnfuehrung, out var nurZeit)) return (null, nurZeit, null);

        string? letzteZeit = null;
        foreach (var trenner in Trenner)
        {
            if (trenner != ' ' && !zeile.Contains(trenner)) continue;
            var felder = Teile(zeile, trenner).Where(f => f.Length > 0).ToList();
            if (felder.Count < 2) continue;

            // "1,62,345": unquotierte Zeit mit deutschem Komma
            if (trenner == ',' && felder.Count == 3) felder = [felder[0], felder[1] + "," + felder[2]];
            if (felder.Count != 2) continue;

            if (!Zeitformat.TryParse(felder[1], out var ms)) continue;
            if (TryNummer(felder[0], out var nr)) return (nr, ms, null);
            letzteZeit = felder[0];
        }

        return letzteZeit is not null
            ? (null, 0, $"Rundennummer „{letzteZeit}“ nicht lesbar.")
            : (null, 0, "Zeit nicht lesbar oder unplausibel.");
    }

    private static bool TryNummer(string text, out int nummer)
        => int.TryParse(text.Trim().TrimEnd('.'), NumberStyles.None, CultureInfo.InvariantCulture, out nummer) && nummer > 0;

    /// <summary>Teilt eine CSV-Zeile am Trenner, berücksichtigt Anführungszeichen (<c>""</c> als Escape).</summary>
    private static List<string> Teile(string zeile, char trenner)
    {
        var felder = new List<string>();
        var sb = new StringBuilder();
        var inAnfuehrung = false;
        for (var i = 0; i < zeile.Length; i++)
        {
            var c = zeile[i];
            if (c == '"')
            {
                if (inAnfuehrung && i + 1 < zeile.Length && zeile[i + 1] == '"') { sb.Append('"'); i++; }
                else inAnfuehrung = !inAnfuehrung;
            }
            else if (!inAnfuehrung && (c == trenner || (trenner == ' ' && c == '\t')))
            {
                felder.Add(sb.ToString().Trim());
                sb.Clear();
            }
            else sb.Append(c);
        }
        felder.Add(sb.ToString().Trim());
        return felder;
    }
}
