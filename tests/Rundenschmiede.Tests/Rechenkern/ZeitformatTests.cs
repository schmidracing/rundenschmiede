using Rundenschmiede.Shared;

namespace Rundenschmiede.Tests.Rechenkern;

public class ZeitformatTests
{
    [Theory]
    [InlineData(62_345, "1:02.345")]
    [InlineData(58_123, "58.123")]
    [InlineData(60_000, "1:00.000")]
    [InlineData(59_999, "59.999")]
    [InlineData(5_007, "5.007")]
    [InlineData(0, "0.000")]
    [InlineData(605_010, "10:05.010")]
    [InlineData(-1_500, "-1.500")]
    public void Formatieren(int ms, string erwartet) => Assert.Equal(erwartet, Zeitformat.Formatieren(ms));

    [Theory]
    [InlineData(312, "+0.312")]
    [InlineData(-300, "-0.300")]
    [InlineData(0, "+0.000")]
    [InlineData(62_345, "+1:02.345")]
    [InlineData(-62_345, "-1:02.345")]
    public void Abstand(int ms, string erwartet) => Assert.Equal(erwartet, Zeitformat.Abstand(ms));

    [Theory]
    [InlineData(-300, "−0,3 s")]
    [InlineData(300, "+0,3 s")]
    [InlineData(0, "±0,0 s")]
    [InlineData(-349, "−0,3 s")]
    [InlineData(-350, "−0,4 s")]
    [InlineData(1_250, "+1,3 s")]
    [InlineData(-40, "−0,0 s")]
    public void AbstandDeutsch(int ms, string erwartet) => Assert.Equal(erwartet, Zeitformat.AbstandDeutsch(ms));

    [Fact]
    public void AbstandDeutsch_mit_mehr_Nachkommastellen()
        => Assert.Equal("+0,312 s", Zeitformat.AbstandDeutsch(312, 3));

    [Theory]
    [InlineData(0.5263, false, "+0.53 %")]
    [InlineData(0.5263, true, "+0,53 %")]
    [InlineData(-1.5, false, "-1.50 %")]
    [InlineData(-1.5, true, "−1,50 %")]
    [InlineData(0, false, "+0.00 %")]
    [InlineData(-0.001, false, "+0.00 %")]
    public void Prozent(double wert, bool deutsch, string erwartet) => Assert.Equal(erwartet, Zeitformat.Prozent(wert, 2, deutsch));

    [Theory]
    [InlineData("1:02.345", 62_345)]
    [InlineData("1:02,345", 62_345)]
    [InlineData("62.345", 62_345)]
    [InlineData("62,345", 62_345)]
    [InlineData("1:02.3", 62_300)]
    [InlineData("1:02.34", 62_340)]
    [InlineData("01:02.345", 62_345)]
    [InlineData("  1:02.345  ", 62_345)]
    [InlineData("1 : 02 . 345", 62_345)]
    [InlineData("1:2.345", 62_345)]
    [InlineData("62", 62_000)]
    [InlineData("1:02", 62_000)]
    [InlineData("10.000", 10_000)]
    [InlineData("60:00.000", 3_600_000)]
    [InlineData("8:12.004", 492_004)]
    public void Parse_gueltig(string text, int erwartet)
    {
        Assert.Equal(erwartet, Zeitformat.Parse(text));
        Assert.True(Zeitformat.TryParse(text, out var ms));
        Assert.Equal(erwartet, ms);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1:62.345")]       // Sekunden >= 60
    [InlineData("1:002.345")]      // dreistellige Sekunden mit Minuten
    [InlineData("62.3456")]        // mehr als 3 Nachkommastellen
    [InlineData("9.999")]          // unter 10 s
    [InlineData("60:00.001")]      // über 60 min
    [InlineData("-62.345")]
    [InlineData("1:02:03.000")]
    [InlineData("1:02.345 x")]
    [InlineData("1 1:02.345")]     // Rundennummer + Zeit ist keine Zeit
    [InlineData("62.")]
    public void Parse_ungueltig(string? text)
    {
        Assert.Null(Zeitformat.Parse(text));
        Assert.False(Zeitformat.TryParse(text, out _));
    }

    [Fact]
    public void Formatieren_und_Parse_sind_umkehrbar()
    {
        foreach (var ms in new[] { 10_000, 45_678, 59_999, 60_000, 62_345, 125_001, 3_600_000 })
            Assert.Equal(ms, Zeitformat.Parse(Zeitformat.Formatieren(ms)));
    }
}
