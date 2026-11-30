using Rundenschmiede.Shared.Auswertung;
using static Rundenschmiede.Tests.Rechenkern.KennzahlenTests;

namespace Rundenschmiede.Tests.Rechenkern;

public class RanglisteTests
{
    [Fact]
    public void Leere_Auswahl()
        => Assert.Empty(Rangliste.Erstelle([]));

    [Fact]
    public void Sortiert_nach_Bestzeit_mit_Abstaenden()
    {
        var liste = Rangliste.Erstelle([
            new RanglistenEingabe("b", "Berta", Runden(61_000, 60_600)),
            new RanglistenEingabe("a", "Anton", Runden(60_000, 60_200)),
            new RanglistenEingabe("c", "Carl", Runden(62_000)),
        ], feldBestzeitMs: 59_000);

        Assert.Equal(["a", "b", "c"], liste.Select(z => z.Id));
        Assert.Equal([1, 2, 3], liste.Select(z => z.Platz));
        Assert.Equal([0, 600, 2000], liste.Select(z => z.AbstandZumSchnellsten!.Ms));
        Assert.Equal(1.0, liste[1].AbstandZumSchnellsten!.Prozent, 10);
        Assert.Equal([1000, 1600, 3000], liste.Select(z => z.AbstandZurFeldBestzeit!.Ms));
        Assert.Equal(2, liste[0].Kennzahlen.AnzahlGueltig);
    }

    [Fact]
    public void Ohne_Feld_Bestzeit_kein_Feldabstand()
    {
        var liste = Rangliste.Erstelle([new RanglistenEingabe("a", "Anton", Runden(60_000))]);
        Assert.Null(liste[0].AbstandZurFeldBestzeit);
    }

    [Fact]
    public void Eintraege_ohne_gueltige_Runde_ans_Ende()
    {
        var liste = Rangliste.Erstelle([
            new RanglistenEingabe("z", "Zora", [new RundenDaten(1, 50_000, false)]),
            new RanglistenEingabe("y", "Yann", []),
            new RanglistenEingabe("a", "Anton", Runden(60_000)),
        ], feldBestzeitMs: 59_000);

        Assert.Equal(["a", "y", "z"], liste.Select(z => z.Id));
        Assert.Equal([1, null, null], liste.Select(z => z.Platz));
        Assert.Null(liste[1].AbstandZumSchnellsten);
        Assert.Null(liste[2].AbstandZurFeldBestzeit);
    }

    [Fact]
    public void Gleiche_Bestzeit_gleicher_Platz_Ø_entscheidet_Reihenfolge()
    {
        var liste = Rangliste.Erstelle([
            new RanglistenEingabe("b", "Berta", Runden(60_000, 61_000)),
            new RanglistenEingabe("a", "Anton", Runden(60_000, 60_100)),
            new RanglistenEingabe("c", "Carl", Runden(60_500)),
        ]);
        Assert.Equal(["a", "b", "c"], liste.Select(z => z.Id));
        Assert.Equal([1, 1, 3], liste.Select(z => z.Platz));
    }

    [Fact]
    public void Optionen_werden_an_Kennzahlen_weitergegeben()
    {
        var liste = Rangliste.Erstelle(
            [new RanglistenEingabe("a", "Anton", Runden(60_000, 60_800))],
            optionen: new KennzahlOptionen(FensterMs: 1000));
        Assert.Equal(2, liste[0].Kennzahlen.RundenImFenster);
    }
}
