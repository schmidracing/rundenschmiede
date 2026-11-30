using Rundenschmiede.Shared.Auswertung;

namespace Rundenschmiede.Tests.Rechenkern;

public class KennzahlenTests
{
    internal static List<RundenDaten> Runden(params int[] zeiten)
        => zeiten.Select((z, i) => new RundenDaten(i + 1, z)).ToList();

    [Fact]
    public void Leere_Liste()
    {
        var k = Kennzahlen.Berechne([]);
        Assert.Null(k.SchnellsteMs);
        Assert.Null(k.SchnellsteRunde);
        Assert.Equal(0, k.AnzahlGueltig);
        Assert.Null(k.DurchschnittBesteMs);
        Assert.Null(k.KonstanzMs);
        Assert.Null(k.AnteilImFenster);
        Assert.Null(k.AbstandZu(60_000));
    }

    [Fact]
    public void Alle_ungueltig_wie_leer()
    {
        var k = Kennzahlen.Berechne([new RundenDaten(1, 60_000, false), new RundenDaten(2, 61_000, false)]);
        Assert.Null(k.SchnellsteMs);
        Assert.Equal(0, k.AnzahlGueltig);
    }

    [Fact]
    public void Ungueltige_Runden_zaehlen_nicht()
    {
        var k = Kennzahlen.Berechne([
            new RundenDaten(1, 50_000, false),
            new RundenDaten(2, 60_000),
            new RundenDaten(3, 61_000),
        ]);
        Assert.Equal(60_000, k.SchnellsteMs);
        Assert.Equal(2, k.SchnellsteRunde);
        Assert.Equal(2, k.AnzahlGueltig);
    }

    [Fact]
    public void Schnellste_Runde_bei_Gleichstand_frueheste()
    {
        var k = Kennzahlen.Berechne(Runden(61_000, 60_000, 60_000));
        Assert.Equal(2, k.SchnellsteRunde);
    }

    [Fact]
    public void Genau_5_Runden_Durchschnitt_vollstaendig()
    {
        var k = Kennzahlen.Berechne(Runden(60_000, 60_100, 60_200, 60_300, 60_400));
        Assert.Equal(60_200, k.DurchschnittBesteMs);
        Assert.Equal(5, k.DurchschnittBesteAnzahl);
        Assert.False(k.DurchschnittBesteUnvollstaendig);
    }

    [Fact]
    public void Mehr_als_5_Runden_nimmt_die_besten_5()
    {
        var k = Kennzahlen.Berechne(Runden(70_000, 60_400, 60_000, 60_300, 65_000, 60_100, 60_200));
        Assert.Equal(60_200, k.DurchschnittBesteMs);
        Assert.Equal(5, k.DurchschnittBesteAnzahl);
    }

    [Fact]
    public void Weniger_als_5_Runden_Durchschnitt_aller_und_kenntlich()
    {
        var k = Kennzahlen.Berechne(Runden(60_000, 61_000, 62_000));
        Assert.Equal(61_000, k.DurchschnittBesteMs);
        Assert.Equal(3, k.DurchschnittBesteAnzahl);
        Assert.True(k.DurchschnittBesteUnvollstaendig);
    }

    [Fact]
    public void Konstanz_ist_Standardabweichung()
    {
        // Mittel 61.000, Abweichungen ±1.000 → σ = 1000
        var k = Kennzahlen.Berechne(Runden(60_000, 62_000, 60_000, 62_000));
        Assert.Equal(1000, k.KonstanzMs!.Value, 6);
        Assert.Equal(4, k.KonstanzAnzahl);
        Assert.Equal(0, k.AusreisserAnzahl);
    }

    [Fact]
    public void Konstanz_ignoriert_Ausreisser_Grenze_genau_getroffen_zaehlt_noch()
    {
        // Bestzeit 60.000 → 7 % Grenze = 64.200
        var k = Kennzahlen.Berechne(Runden(60_000, 64_200, 64_201));
        Assert.Equal(2, k.KonstanzAnzahl);
        Assert.Equal(1, k.AusreisserAnzahl);
        Assert.Equal(2100, k.KonstanzMs!.Value, 6);
    }

    [Fact]
    public void Ausreisser_Grenze_einstellbar()
    {
        var k = Kennzahlen.Berechne(Runden(60_000, 61_000, 63_000), new KennzahlOptionen(AusreisserProzent: 2));
        Assert.Equal(2, k.KonstanzAnzahl);
        Assert.Equal(1, k.AusreisserAnzahl);
        Assert.Equal(500, k.KonstanzMs!.Value, 6);
    }

    [Fact]
    public void Konstanz_bei_einer_Runde_null()
    {
        var k = Kennzahlen.Berechne(Runden(60_000));
        Assert.Null(k.KonstanzMs);
        Assert.Equal(1, k.KonstanzAnzahl);
    }

    [Fact]
    public void Runden_im_Fenster_Grenze_inklusive()
    {
        // Fenster 500 ms: 60.000, 60.500 drin; 60.501, 61.000 nicht
        var k = Kennzahlen.Berechne(Runden(60_000, 60_500, 60_501, 61_000));
        Assert.Equal(2, k.RundenImFenster);
        Assert.Equal(0.5, k.AnteilImFenster);
    }

    [Fact]
    public void Runden_im_Fenster_einstellbar()
    {
        var k = Kennzahlen.Berechne(Runden(60_000, 60_500, 61_000), new KennzahlOptionen(FensterMs: 1000));
        Assert.Equal(3, k.RundenImFenster);
        Assert.Equal(1.0, k.AnteilImFenster);
    }

    [Fact]
    public void Beste_N_einstellbar()
    {
        var k = Kennzahlen.Berechne(Runden(60_000, 61_000, 62_000), new KennzahlOptionen(BesteN: 2));
        Assert.Equal(60_500, k.DurchschnittBesteMs);
        Assert.False(k.DurchschnittBesteUnvollstaendig);
    }

    [Fact]
    public void Beste_N_kleiner_1_wirft()
        => Assert.Throws<ArgumentOutOfRangeException>(() => Kennzahlen.Berechne(Runden(60_000), new KennzahlOptionen(BesteN: 0)));

    [Fact]
    public void Abstand_in_ms_und_Prozent()
    {
        var a = Abstand.Zwischen(60_300, 60_000);
        Assert.Equal(300, a.Ms);
        Assert.Equal(0.5, a.Prozent, 10);
        Assert.Equal("+0.300 (+0.50 %)", a.ToString());

        var k = Kennzahlen.Berechne(Runden(59_400));
        Assert.Equal(new Abstand(-600, -1.0), k.AbstandZu(60_000));
    }

    [Fact]
    public void Abstand_Referenz_muss_positiv_sein()
        => Assert.Throws<ArgumentOutOfRangeException>(() => Abstand.Zwischen(60_000, 0));
}
