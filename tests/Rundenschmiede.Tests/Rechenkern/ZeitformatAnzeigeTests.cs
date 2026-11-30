using Rundenschmiede.Shared;

namespace Rundenschmiede.Tests.Rechenkern;

public class ZeitformatAnzeigeTests
{
    [Theory]
    [InlineData(52_184, "52,184")]
    [InlineData(91_820, "1:31,820")]
    [InlineData(60_000, "1:00,000")]
    [InlineData(9_005, "9,005")]
    public void Anzeige_mit_Komma(int ms, string erwartet) => Assert.Equal(erwartet, Zeitformat.Anzeige(ms));

    [Theory]
    [InlineData(-212, "−0,212")]
    [InlineData(282, "+0,282")]
    [InlineData(0, "±0,000")]
    [InlineData(62_345, "+1:02,345")]
    [InlineData(-62_345, "−1:02,345")]
    public void AbstandAnzeige_mit_Vorzeichen(int ms, string erwartet) => Assert.Equal(erwartet, Zeitformat.AbstandAnzeige(ms));

    [Fact]
    public void AbstandAnzeige_extremer_Wert_laeuft_nicht_ueber() =>
        Assert.StartsWith("−", Zeitformat.AbstandAnzeige(int.MinValue));
}
