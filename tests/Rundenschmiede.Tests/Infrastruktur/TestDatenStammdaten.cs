using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;

namespace Rundenschmiede.Tests.Infrastruktur;

/// <summary>
/// Helfer für Stammdaten (Strecken, Fahrzeuge, Setup-Felder, Setup-Vorlagen) direkt über die Datenbank. Beispiel:
/// <code>
/// var strecke = await app.StreckeAnlegenAsync("Wachauring");
/// var kart    = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.Leihkart, streckeId: strecke, kartnummer: "12");
/// var auto    = await app.FahrzeugAnlegenAsync(org, FahrzeugTyp.Auto, "Golf");
/// var feld    = await app.SetupFeldAnlegenAsync(org, FahrzeugTyp.Auto, "Luftdruck");
/// var vorlage = await app.SetupVorlageAnlegenAsync(auto, "Standard Regen", (feld, "1,8"));
/// </code>
/// </summary>
public static class TestDatenStammdaten
{
    /// <summary>Strecke anlegen. Standard: offiziell. Private Strecke: offiziell: false, erstelltVonId setzen.</summary>
    public static async Task<Guid> StreckeAnlegenAsync(this TestApp app, string name = "Teststrecke", string? ort = null,
        bool offiziell = true, Guid? erstelltVonId = null, string? variante = null, int? laengeMeter = null)
    {
        var s = new Strecke
        {
            Name = name, Ort = ort, Offiziell = offiziell, ErstelltVonId = erstelltVonId,
            Variante = variante, LaengeMeter = laengeMeter,
        };
        await app.MitDb(async db => { db.Strecken.Add(s); await db.SaveChangesAsync(); });
        return s.Id;
    }

    /// <summary>Fahrzeug der Organisation anlegen (ohne Validierung). Leihkart ohne Name: „Kart {nummer}“.</summary>
    public static async Task<Guid> FahrzeugAnlegenAsync(this TestApp app, Guid organisationId, FahrzeugTyp typ = FahrzeugTyp.EigenesKart,
        string? name = null, Guid? streckeId = null, string? kartnummer = null, string? klasse = null)
    {
        var f = new Fahrzeug
        {
            OrganisationId = organisationId, Typ = typ,
            Name = name ?? (typ == FahrzeugTyp.Leihkart ? $"Kart {kartnummer}" : $"Test-{typ}"),
            StreckeId = streckeId, Kartnummer = kartnummer, Klasse = klasse,
        };
        await app.MitDb(async db => { db.Fahrzeuge.Add(f); await db.SaveChangesAsync(); });
        return f.Id;
    }

    /// <summary>Setup-Feld anlegen. Achtung: Damit hat die Organisation Felder für den Typ, die Startvorlage kommt dann nicht mehr.</summary>
    public static async Task<Guid> SetupFeldAnlegenAsync(this TestApp app, Guid organisationId, FahrzeugTyp typ, string name,
        string? einheit = null, string? gruppe = null, int reihenfolge = 10)
    {
        var f = new SetupFeld
        {
            OrganisationId = organisationId, Fahrzeugtyp = typ, Name = name,
            Einheit = einheit, Gruppe = gruppe, Reihenfolge = reihenfolge,
        };
        await app.MitDb(async db => { db.SetupFelder.Add(f); await db.SaveChangesAsync(); });
        return f.Id;
    }

    /// <summary>Setup-Vorlage für ein Fahrzeug mit Werten (FeldId, Wert) anlegen.</summary>
    public static async Task<Guid> SetupVorlageAnlegenAsync(this TestApp app, Guid fahrzeugId, string name,
        params (Guid FeldId, string Wert)[] werte)
    {
        var v = new SetupVorlage
        {
            FahrzeugId = fahrzeugId, Name = name,
            Werte = werte.Select(w => new SetupVorlageWert { SetupFeldId = w.FeldId, Wert = w.Wert }).ToList(),
        };
        await app.MitDb(async db => { db.SetupVorlagen.Add(v); await db.SaveChangesAsync(); });
        return v.Id;
    }
}
