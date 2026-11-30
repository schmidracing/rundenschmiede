using Rundenschmiede.Shared.Auswertung;
using Rundenschmiede.Shared.Setup;

namespace Rundenschmiede.Tests.Rechenkern;

public class SetupLogikTests
{
    private static readonly Guid Druck = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Ritzel = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Reifen = Guid.Parse("00000000-0000-0000-0000-000000000003");

    [Fact]
    public void Uebernehmen_kopiert_vorherigen_Stint()
    {
        var vorher = new Dictionary<Guid, string?> { [Druck] = "0.8", [Ritzel] = "11" };
        var neu = SetupLogik.Uebernehmen(vorher);
        Assert.Equal(vorher, neu);
        neu[Druck] = "0.9";
        Assert.Equal("0.8", vorher[Druck]); // echte Kopie
    }

    [Fact]
    public void Uebernehmen_ohne_vorherigen_Stint_ist_leer()
        => Assert.Empty(SetupLogik.Uebernehmen(null));

    [Fact]
    public void Vorlage_ueberschreibt_nur_ihre_Felder()
    {
        var aktuell = new Dictionary<Guid, string?> { [Druck] = "0.8", [Ritzel] = "11" };
        var vorlage = new Dictionary<Guid, string?> { [Druck] = "0.6", [Reifen] = "Regen", [Ritzel] = " " };
        var ergebnis = SetupLogik.VorlageLaden(aktuell, vorlage);
        Assert.Equal("0.6", ergebnis[Druck]);
        Assert.Equal("11", ergebnis[Ritzel]);   // leerer Vorlagenwert überschreibt nicht
        Assert.Equal("Regen", ergebnis[Reifen]);
        Assert.Equal("0.8", aktuell[Druck]);    // Eingabe unverändert
    }

    [Fact]
    public void Unterschiede_zwischen_zwei_Setups()
    {
        var alt = new Dictionary<Guid, string?> { [Druck] = "0.8", [Ritzel] = "11", [Reifen] = "Slick" };
        var neu = new Dictionary<Guid, string?> { [Druck] = " 0.8 ", [Ritzel] = "12" };
        var u = SetupLogik.Unterschiede(alt, neu);
        Assert.Equal([new SetupUnterschied(Ritzel, "11", "12"), new SetupUnterschied(Reifen, "Slick", null)], u);
    }

    [Fact]
    public void Unterschiede_null_und_leer_sind_gleich_neues_Feld_erkannt()
    {
        var alt = new Dictionary<Guid, string?> { [Druck] = null, [Ritzel] = "" };
        var neu = new Dictionary<Guid, string?> { [Ritzel] = "  ", [Reifen] = "Regen" };
        Assert.Equal([new SetupUnterschied(Reifen, null, "Regen")], SetupLogik.Unterschiede(alt, neu));
    }

    [Fact]
    public void Unterschiede_in_vorgegebener_Reihenfolge()
    {
        var alt = new Dictionary<Guid, string?> { [Druck] = "1", [Ritzel] = "1", [Reifen] = "1" };
        var neu = new Dictionary<Guid, string?> { [Druck] = "2", [Ritzel] = "2", [Reifen] = "2" };
        var u = SetupLogik.Unterschiede(alt, neu, [Reifen, Druck]);
        Assert.Equal([Reifen, Druck, Ritzel], u.Select(x => x.FeldId));
    }

    [Fact]
    public void Gleiche_oder_leere_Setups_ohne_Unterschied()
    {
        Assert.Empty(SetupLogik.Unterschiede(null, null));
        var s = new Dictionary<Guid, string?> { [Druck] = "0.8" };
        Assert.Empty(SetupLogik.Unterschiede(s, s));
    }
}

public class BestzeitVergleichTests
{
    [Fact]
    public void Schneller_als_Bestzeit()
    {
        var e = BestzeitVergleich.Vergleiche(59_700, 60_000);
        Assert.Equal(-300, e.AbstandMs);
        Assert.True(e.NeueBestzeit);
        Assert.Equal("−0,3 s zur Bestzeit", e.Text);
    }

    [Fact]
    public void Langsamer_als_Bestzeit()
    {
        var e = BestzeitVergleich.Vergleiche(61_234, 60_000);
        Assert.Equal(1_234, e.AbstandMs);
        Assert.False(e.NeueBestzeit);
        Assert.Equal("+1,2 s zur Bestzeit", e.Text);
    }

    [Fact]
    public void Gleich_Bestzeit_ist_keine_neue()
    {
        var e = BestzeitVergleich.Vergleiche(60_000, 60_000);
        Assert.False(e.NeueBestzeit);
        Assert.Equal("±0,0 s zur Bestzeit", e.Text);
    }

    [Fact]
    public void Ohne_bisherige_Bestzeit()
    {
        var e = BestzeitVergleich.Vergleiche(60_000, null);
        Assert.Null(e.AbstandMs);
        Assert.True(e.NeueBestzeit);
    }

    [Fact]
    public void Mehr_Nachkommastellen()
        => Assert.Equal("−0,30 s zur Bestzeit", BestzeitVergleich.Vergleiche(59_700, 60_000, 2).Text);

    [Theory]
    [InlineData(null, 60_000, 60_000)]
    [InlineData(61_000, 60_000, 60_000)]
    [InlineData(59_000, 60_000, 59_000)]
    public void Neue_Bestzeit(int? bisher, int zeit, int erwartet)
        => Assert.Equal(erwartet, BestzeitVergleich.NeueBestzeitMs(bisher, zeit));
}
