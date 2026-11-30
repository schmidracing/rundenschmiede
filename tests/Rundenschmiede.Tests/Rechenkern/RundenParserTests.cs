using Rundenschmiede.Shared.Import;

namespace Rundenschmiede.Tests.Rechenkern;

public class RundenParserTests
{
    private static (int Nummer, int ZeitMs)[] Runden(ImportErgebnis e) => e.Runden.Select(r => (r.Nummer, r.ZeitMs)).ToArray();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\n\n  \r\n")]
    public void Leere_Eingabe_ergibt_nichts(string? text)
    {
        var e = RundenParser.Parse(text);
        Assert.Empty(e.Runden);
        Assert.Empty(e.Fehler);
        Assert.True(e.OhneFehler);
    }

    [Fact]
    public void Eine_Zeit_pro_Zeile_wird_fortlaufend_nummeriert_leere_Zeilen_ignoriert()
    {
        var e = RundenParser.Parse("1:02.345\n\n1:01,9\r\n  61.500  \n62,001\n");
        Assert.Empty(e.Fehler);
        Assert.Equal([(1, 62_345), (2, 61_900), (3, 61_500), (4, 62_001)], Runden(e));
        Assert.Equal([1, 3, 4, 5], e.Runden.Select(r => r.Zeile));
    }

    [Theory]
    [InlineData("1  1:02.345\n2  1:01.900")]
    [InlineData("1;1:02.345\n2;1:01.900")]
    [InlineData("1;1:02,345\n2;1:01,900")]
    [InlineData("1\t1:02.345\n2\t1:01.900")]
    [InlineData("1,\"1:02,345\"\n2,\"1:01,900\"")]
    [InlineData("1,1:02.345\n2,1:01.900")]
    [InlineData("1,62.345\n2,61.9")]
    [InlineData("1,62,345\n2,61,900")]
    [InlineData("1. 1:02.345\n2. 1:01.900")]
    [InlineData("\"1\";\"1:02.345\"\n\"2\";\"1:01.900\"")]
    public void Zeilen_mit_Rundennummer(string text)
    {
        var e = RundenParser.Parse(text);
        Assert.Empty(e.Fehler);
        Assert.Equal([(1, 62_345), (2, 61_900)], Runden(e));
    }

    [Fact]
    public void Gemischte_Nummern_zaehlen_ab_letzter_Nummer_weiter()
    {
        var e = RundenParser.Parse("5;1:02.000\n1:03.000\n10;1:04.000\n1:05.000");
        Assert.Equal([(5, 62_000), (6, 63_000), (10, 64_000), (11, 65_000)], Runden(e));
    }

    [Fact]
    public void Doppelte_Rundennummer_ist_Fehler()
    {
        var e = RundenParser.Parse("1;1:02.000\n1;1:03.000");
        Assert.Single(e.Runden);
        var f = Assert.Single(e.Fehler);
        Assert.Equal(2, f.Zeile);
        Assert.Contains("doppelt", f.Grund);
    }

    [Fact]
    public void Kaputte_Zeilen_werden_mit_Zeile_Text_und_Grund_gemeldet()
    {
        var e = RundenParser.Parse("1:02.345\nabc\n\n1:99.000\n5.000\nx;1:02.000\n1:03.000");
        Assert.Equal([(1, 62_345), (2, 63_000)], Runden(e));
        Assert.Equal([2, 4, 5, 6], e.Fehler.Select(f => f.Zeile));
        Assert.Equal("abc", e.Fehler[0].Text);
        Assert.All(e.Fehler, f => Assert.False(string.IsNullOrWhiteSpace(f.Grund)));
        Assert.Contains("Rundennummer", e.Fehler[3].Grund);
    }

    [Theory]
    [InlineData("Runde;Zeit\n1;1:02,345\n2;1:01,900")]
    [InlineData("Lap,Lap time\n1,1:02.345\n2,1:01.900")]
    [InlineData("Lap\tTime\n1\t1:02.345\n2\t1:01.900")]
    [InlineData("Rundenzeit;Runde\n1:02,345;1\n1:01,900;2")]
    [InlineData("LAP_NUMBER;LAP_TIME\n1;1:02.345\n2;1:01.900")]
    [InlineData("﻿Runde;Zeit (s)\n1;62,345\n2;61,900")]
    public void Csv_mit_Kopfzeile(string text)
    {
        var e = RundenParser.Parse(text);
        Assert.Empty(e.Fehler);
        Assert.Equal([(1, 62_345), (2, 61_900)], Runden(e));
    }

    [Fact]
    public void Csv_mit_weiteren_Spalten_und_Anfuehrungszeichen()
    {
        var text = "Pos,Fahrer,Lap,\"Lap time\",Speed\n" +
                   "3,\"Muster, Max\",1,\"1:02,345\",85.1\n" +
                   "3,\"Muster, Max\",2,\"1:01,900\",86.0\n";
        var e = RundenParser.Parse(text);
        Assert.Empty(e.Fehler);
        Assert.Equal([(1, 62_345), (2, 61_900)], Runden(e));
    }

    [Fact]
    public void Csv_nur_Zeitspalte_nummeriert_fortlaufend()
    {
        var e = RundenParser.Parse("Zeit\n1:02.345\n1:01.900");
        Assert.Equal([(1, 62_345), (2, 61_900)], Runden(e));
    }

    [Fact]
    public void Csv_mit_kaputten_Zeilen()
    {
        var e = RundenParser.Parse("Runde;Zeit\n1;1:02,345\n2;\n3;kaputt\nx;1:01,000\n4;1:01,900\n5");
        Assert.Equal([(1, 62_345), (4, 61_900)], Runden(e));
        Assert.Equal([3, 4, 5, 7], e.Fehler.Select(f => f.Zeile));
    }

    [Fact]
    public void Kopfzeile_ohne_Zeitspalte_bricht_ab()
    {
        var e = RundenParser.Parse("Fahrer;Kart\nMax;12\n");
        Assert.Empty(e.Runden);
        var f = Assert.Single(e.Fehler);
        Assert.Equal(1, f.Zeile);
        Assert.Contains("Zeit-Spalte", f.Grund);
    }

    [Fact]
    public void Kopfzeile_nur_mit_Rundenspalte_bricht_ab()
    {
        var e = RundenParser.Parse("Runde;Dauer\n1;1:02.000");
        Assert.Empty(e.Runden);
        Assert.Single(e.Fehler);
    }

    [Fact]
    public void Erste_kaputte_Datenzeile_ist_keine_Kopfzeile()
    {
        var e = RundenParser.Parse("abc;1:02.000\n1:03.000");
        Assert.Equal([(1, 63_000)], Runden(e));
        Assert.Equal(1, Assert.Single(e.Fehler).Zeile);
    }
}
