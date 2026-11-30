using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Auswertung;
using static Rundenschmiede.Tests.Rechenkern.KennzahlenTests;

namespace Rundenschmiede.Tests.Rechenkern;

public class StintVorschlagTests
{
    private static (int, UngueltigGrund)[] Markierungen(StintVorschlagErgebnis e)
        => e.Ungueltig.Select(m => (m.Nummer, m.Grund)).ToArray();

    private static (int, int)[] Stints(StintVorschlagErgebnis e)
        => e.Stints.Select(s => (s.VonRunde, s.BisRunde)).ToArray();

    [Fact]
    public void Leere_Liste()
    {
        var e = StintVorschlag.Berechne([]);
        Assert.Empty(e.Stints);
        Assert.Empty(e.Ungueltig);
        Assert.Empty(e.BoxenRunden);
    }

    [Fact]
    public void Ohne_Boxenstopp_ein_Stint_erste_Runde_Outlap()
    {
        var e = StintVorschlag.Berechne(Runden(75_000, 60_000, 60_500, 59_800, 60_200, 61_000));
        Assert.Equal([(1, 6)], Stints(e));
        Assert.Equal([(1, UngueltigGrund.Outlap)], Markierungen(e));
        Assert.Empty(e.BoxenRunden);
        Assert.Equal(60_200, e.MedianMs);
        Assert.Equal(72_240, e.SchwelleMs!.Value, 6);
    }

    [Fact]
    public void Ein_Boxenstopp_teilt_in_zwei_Stints()
    {
        // Runde 4 = Boxen-Einfahrt, Runde 5 = Outlap des neuen Stints
        var e = StintVorschlag.Berechne(Runden(70_000, 60_000, 60_200, 95_000, 61_000, 60_100, 60_300));
        Assert.Equal([(1, 4), (5, 7)], Stints(e));
        Assert.Equal([4], e.BoxenRunden);
        Assert.Equal([(1, UngueltigGrund.Outlap), (4, UngueltigGrund.Box), (5, UngueltigGrund.Outlap)], Markierungen(e));
    }

    [Fact]
    public void Mehrere_Boxenstopps()
    {
        var e = StintVorschlag.Berechne(Runden(
            70_000, 60_000, 60_100, 90_000, 60_200, 60_000, 92_000, 60_300, 60_100));
        Assert.Equal([(1, 4), (5, 7), (8, 9)], Stints(e));
        Assert.Equal([4, 7], e.BoxenRunden);
    }

    [Fact]
    public void Inlap_und_langsame_Outlap_hintereinander()
    {
        var e = StintVorschlag.Berechne(Runden(70_000, 60_000, 60_100, 95_000, 80_000, 60_000, 60_200));
        Assert.Equal([(1, 4), (5, 7)], Stints(e));
        Assert.Equal([(1, UngueltigGrund.Outlap), (4, UngueltigGrund.Box), (5, UngueltigGrund.Outlap)], Markierungen(e));
        Assert.Empty(e.Hinweise);
    }

    [Fact]
    public void Safety_Car_Block_mit_Boxenstopp_langsamste_ist_Box_mit_Hinweis()
    {
        var e = StintVorschlag.Berechne(Runden(
            70_000, 60_000, 60_100, 60_200, 85_000, 86_000, 110_000, 84_000, 85_000, 60_000, 60_100, 60_300));
        Assert.Equal([7], e.BoxenRunden);
        Assert.Equal([(1, 7), (8, 12)], Stints(e));
        Assert.Equal([
            (1, UngueltigGrund.Outlap),
            (5, UngueltigGrund.Gelb), (6, UngueltigGrund.Gelb),
            (7, UngueltigGrund.Box), (8, UngueltigGrund.Outlap),
            (9, UngueltigGrund.Gelb),
        ], Markierungen(e));
        Assert.Single(e.Hinweise);
    }

    [Fact]
    public void Langsame_letzte_Runde_ist_Box_ohne_neuen_Stint()
    {
        var e = StintVorschlag.Berechne(Runden(70_000, 60_000, 60_100, 60_200, 90_000));
        Assert.Equal([(1, 5)], Stints(e));
        Assert.Equal([(1, UngueltigGrund.Outlap), (5, UngueltigGrund.Box)], Markierungen(e));
    }

    [Fact]
    public void Langsame_erste_Runde_ist_nur_Outlap()
    {
        var e = StintVorschlag.Berechne(Runden(120_000, 60_000, 60_100, 60_200));
        Assert.Equal([(1, 4)], Stints(e));
        Assert.Empty(e.BoxenRunden);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Sehr_kurze_Session_keine_Boxenerkennung(int anzahl)
    {
        var zeiten = new[] { 70_000, 60_000, 95_000 }.Take(anzahl).ToArray();
        var e = StintVorschlag.Berechne(Runden(zeiten));
        Assert.Equal([(1, anzahl)], Stints(e));
        Assert.Equal([(1, UngueltigGrund.Outlap)], Markierungen(e));
        Assert.Null(e.MedianMs);
        Assert.Single(e.Hinweise);
    }

    [Fact]
    public void Grenze_genau_auf_Schwelle_ist_nicht_langsam()
    {
        // Median 60.000 × 1,2 = 72.000: genau 72.000 ist keine Boxenrunde, 72.001 schon
        var e1 = StintVorschlag.Berechne(Runden(70_000, 60_000, 60_000, 72_000, 60_000, 60_000));
        Assert.Empty(e1.BoxenRunden);
        var e2 = StintVorschlag.Berechne(Runden(70_000, 60_000, 60_000, 72_001, 60_000, 60_000));
        Assert.Equal([4], e2.BoxenRunden);
    }

    [Fact]
    public void Faktor_einstellbar()
    {
        var runden = Runden(70_000, 60_000, 60_100, 68_000, 60_000, 60_200);
        Assert.Empty(StintVorschlag.Berechne(runden).BoxenRunden);
        Assert.Equal([4], StintVorschlag.Berechne(runden, new StintOptionen(BoxFaktor: 1.1)).BoxenRunden);
    }

    [Fact]
    public void Unsortierte_Eingabe_und_Nummern_mit_Luecken()
    {
        var runden = new List<RundenDaten>
        {
            new(12, 60_100), new(10, 70_000), new(11, 60_000), new(14, 61_000), new(13, 95_000), new(15, 60_200),
        };
        var e = StintVorschlag.Berechne(runden);
        Assert.Equal([(10, 13), (14, 15)], Stints(e));
        Assert.Equal([(10, UngueltigGrund.Outlap), (13, UngueltigGrund.Box), (14, UngueltigGrund.Outlap)], Markierungen(e));
    }
}
