using System.Globalization;
using System.Net.Http.Json;
using Rundenschmiede.Shared.Auswertung;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Auswertung: Vergleich in einer Team-Veranstaltung (Kandidaten, Rangliste, Rundenverlauf), Stint-Vergleich mit
/// Setup-Unterschieden und die persönliche Fahreransicht über <c>/api/ich</c> (Vertrag: Shared/Dtos/AuswertungDtos.cs).
/// </summary>
public sealed class AuswertungApi(HttpClient http)
{
    private static string Basis(Guid orgId) => $"api/organisationen/{orgId}/auswertung";
    private static string Veranstaltung(Guid orgId, Guid vId) => $"{Basis(orgId)}/veranstaltungen/{vId}";

    // ---------- Vergleich in einer Team-Veranstaltung ----------

    /// <summary>Fahrer, Fahrzeuge und Stints, mit denen man sich vergleichen darf.</summary>
    public Task<ApiErgebnis<VergleichsKandidatenDto>> KandidatenAsync(Guid orgId, Guid vId, Guid? sessionId = null, bool andereTeams = true) =>
        ApiAufruf.MitInhaltAsync<VergleichsKandidatenDto>(
            () => http.GetAsync(Veranstaltung(orgId, vId) + "/kandidaten" + Abfrage(
                ("sessionId", sessionId?.ToString()),
                ("andereTeams", andereTeams ? "true" : "false"))),
            "Die Auswahl zum Vergleichen konnte nicht geladen werden.");

    /// <summary>Rangliste aller Einträge der Veranstaltung bzw. Session. 400 beim Auto ohne Fahrzeug.</summary>
    public Task<ApiErgebnis<RanglisteDto>> RanglisteAsync(Guid orgId, Guid vId, AuswertungArt art, Guid? sessionId = null,
        Guid? fahrzeugId = null, bool andereTeams = false, KennzahlOptionen? optionen = null) =>
        ApiAufruf.MitInhaltAsync<RanglisteDto>(
            () => http.GetAsync(Veranstaltung(orgId, vId) + "/rangliste" + Abfrage(
                ("art", art.ToString()),
                ("sessionId", sessionId?.ToString()),
                ("fahrzeugId", fahrzeugId?.ToString()),
                ("andereTeams", andereTeams ? "true" : "false"),
                ("ausreisserProzent", Zahl(optionen?.AusreisserProzent)),
                ("fensterMs", optionen?.FensterMs.ToString(CultureInfo.InvariantCulture)))),
            "Die Rangliste konnte nicht geladen werden.");

    /// <summary>Nur die ausgewählten Einträge: Rangliste und Rundenverläufe.</summary>
    public Task<ApiErgebnis<VergleichDto>> VergleichAsync(Guid orgId, Guid vId, VergleichAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<VergleichDto>(() => http.PostAsJsonAsync(Veranstaltung(orgId, vId) + "/vergleich", anfrage),
            "Der Vergleich konnte nicht geladen werden.");

    /// <summary>Zwei bis 20 Stints mit Kennzahlen, Rundenverlauf und Setup-Unterschieden.</summary>
    public Task<ApiErgebnis<StintVergleichDto>> StintVergleichAsync(Guid orgId, StintVergleichAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<StintVergleichDto>(() => http.PostAsJsonAsync(Basis(orgId) + "/stint-vergleich", anfrage),
            "Der Stint-Vergleich konnte nicht geladen werden.");

    // ---------- Fahreransicht (/api/ich) ----------

    /// <summary>Veranstaltungen, in denen ich gefahren bin (neueste zuerst). Mit <paramref name="orgId"/> nur Teamrennen dieser Org.</summary>
    public Task<ApiErgebnis<List<MeineVeranstaltungDto>>> MeineVeranstaltungenAsync(Guid? orgId = null) =>
        ApiAufruf.MitInhaltAsync<List<MeineVeranstaltungDto>>(
            () => http.GetAsync("api/ich/veranstaltungen" + Abfrage(("orgId", orgId?.ToString()))),
            "Deine Veranstaltungen konnten nicht geladen werden.");

    /// <summary>Beste gültige Runde je Strecke und Fahrzeugklasse. <paramref name="jahr"/> hat Vorrang vor von/bis.</summary>
    public Task<ApiErgebnis<List<MeineStreckeDto>>> MeineStreckenAsync(int? jahr = null, DateOnly? von = null, DateOnly? bis = null) =>
        ApiAufruf.MitInhaltAsync<List<MeineStreckeDto>>(
            () => http.GetAsync("api/ich/strecken" + Abfrage(("jahr", jahr?.ToString(CultureInfo.InvariantCulture)),
                ("von", Datum(von)), ("bis", Datum(bis)))),
            "Deine Bestzeiten konnten nicht geladen werden.");

    /// <summary>Saison-Fortschritt: je Strecke und Fahrzeugklasse eine Reihe.</summary>
    public Task<ApiErgebnis<List<FortschrittReiheDto>>> FortschrittAsync(Guid? streckeId = null, int? jahr = null,
        DateOnly? von = null, DateOnly? bis = null, FortschrittJe je = FortschrittJe.Veranstaltung, KennzahlOptionen? optionen = null) =>
        ApiAufruf.MitInhaltAsync<List<FortschrittReiheDto>>(
            () => http.GetAsync("api/ich/fortschritt" + Abfrage(
                ("streckeId", streckeId?.ToString()),
                ("jahr", jahr?.ToString(CultureInfo.InvariantCulture)),
                ("von", Datum(von)),
                ("bis", Datum(bis)),
                ("je", je.ToString()),
                ("ausreisserProzent", Zahl(optionen?.AusreisserProzent)),
                ("fensterMs", optionen?.FensterMs.ToString(CultureInfo.InvariantCulture)))),
            "Der Fortschritt konnte nicht geladen werden.");

    // ---------- Hilfen ----------

    private static string? Zahl(double? wert) => wert?.ToString(CultureInfo.InvariantCulture);

    private static string? Datum(DateOnly? datum) => datum?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Query-String aus den gesetzten Werten, z. B. <c>?art=Fahrer&amp;sessionId=…</c>.</summary>
    private static string Abfrage(params (string Name, string? Wert)[] teile)
    {
        var gesetzt = teile.Where(t => t.Wert is not null).Select(t => $"{t.Name}={Uri.EscapeDataString(t.Wert!)}").ToList();
        return gesetzt.Count == 0 ? "" : "?" + string.Join("&", gesetzt);
    }
}
