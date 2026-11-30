using System.Net.Http.Json;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Fahrzeuge, Strecken, Setup-Felder und Setup-Vorlagen (Vertrag: Shared/Dtos/StammdatenDtos.cs).
/// Wird von den Stammdaten-Seiten und von den Renndaten-Seiten (Auswahllisten, Setup-Editor) genutzt.
/// </summary>
public sealed class StammdatenApi(HttpClient http)
{
    private static string Org(Guid orgId) => $"api/organisationen/{orgId}";

    // ---------- Fahrzeuge ----------

    public Task<ApiErgebnis<List<FahrzeugDto>>> FahrzeugeAsync(Guid orgId, FahrzeugTyp? typ = null, Guid? streckeId = null)
    {
        var filter = new List<string>();
        if (typ is not null) filter.Add($"typ={typ}");
        if (streckeId is not null) filter.Add($"streckeId={streckeId}");
        var query = filter.Count > 0 ? "?" + string.Join("&", filter) : "";
        return ApiAufruf.MitInhaltAsync<List<FahrzeugDto>>(() => http.GetAsync($"{Org(orgId)}/fahrzeuge{query}"),
            "Die Fahrzeuge konnten nicht geladen werden.");
    }

    public Task<ApiErgebnis<FahrzeugDto>> FahrzeugAsync(Guid orgId, Guid id) =>
        ApiAufruf.MitInhaltAsync<FahrzeugDto>(() => http.GetAsync($"{Org(orgId)}/fahrzeuge/{id}"),
            "Das Fahrzeug konnte nicht geladen werden.");

    public Task<ApiErgebnis<FahrzeugDto>> FahrzeugAnlegenAsync(Guid orgId, FahrzeugSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<FahrzeugDto>(() => http.PostAsJsonAsync($"{Org(orgId)}/fahrzeuge", anfrage),
            "Das Fahrzeug konnte nicht angelegt werden.");

    public Task<ApiErgebnis<FahrzeugDto>> FahrzeugAendernAsync(Guid orgId, Guid id, FahrzeugSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<FahrzeugDto>(() => http.PutAsJsonAsync($"{Org(orgId)}/fahrzeuge/{id}", anfrage),
            "Das Fahrzeug konnte nicht gespeichert werden.");

    /// <summary>409, wenn das Fahrzeug in Sessions eingetragen ist.</summary>
    public Task<ApiErgebnis<Leer>> FahrzeugLoeschenAsync(Guid orgId, Guid id) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"{Org(orgId)}/fahrzeuge/{id}"),
            "Das Fahrzeug konnte nicht gelöscht werden.");

    // ---------- Strecken ----------

    /// <summary>Offizielle Strecken + eigene private Strecken.</summary>
    public Task<ApiErgebnis<List<StreckeDto>>> StreckenAsync() =>
        ApiAufruf.MitInhaltAsync<List<StreckeDto>>(() => http.GetAsync("api/strecken"),
            "Die Strecken konnten nicht geladen werden.");

    public Task<ApiErgebnis<StreckeDto>> StreckeAsync(Guid id) =>
        ApiAufruf.MitInhaltAsync<StreckeDto>(() => http.GetAsync($"api/strecken/{id}"),
            "Die Strecke konnte nicht geladen werden.");

    // Offizielle Strecken (nur Plattform-Admin)

    public Task<ApiErgebnis<List<StreckeDto>>> OffizielleStreckenAsync() =>
        ApiAufruf.MitInhaltAsync<List<StreckeDto>>(() => http.GetAsync("api/admin/strecken"),
            "Die Strecken konnten nicht geladen werden.");

    public Task<ApiErgebnis<StreckeDto>> OffizielleStreckeAnlegenAsync(StreckeSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<StreckeDto>(() => http.PostAsJsonAsync("api/admin/strecken", anfrage),
            "Die Strecke konnte nicht angelegt werden.");

    public Task<ApiErgebnis<StreckeDto>> OffizielleStreckeAendernAsync(Guid id, StreckeSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<StreckeDto>(() => http.PutAsJsonAsync($"api/admin/strecken/{id}", anfrage),
            "Die Strecke konnte nicht gespeichert werden.");

    /// <summary>409, wenn die Strecke noch verwendet wird.</summary>
    public Task<ApiErgebnis<Leer>> OffizielleStreckeLoeschenAsync(Guid id) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"api/admin/strecken/{id}"),
            "Die Strecke konnte nicht gelöscht werden.");

    // ---------- Setup-Felder ----------

    /// <summary>Felder eines Fahrzeugtyps (EigenesKart/Auto). Legt beim ersten Aufruf die Startvorlage an.</summary>
    public Task<ApiErgebnis<List<SetupFeldDto>>> SetupFelderAsync(Guid orgId, FahrzeugTyp typ) =>
        ApiAufruf.MitInhaltAsync<List<SetupFeldDto>>(() => http.GetAsync($"{Org(orgId)}/setup-felder?typ={typ}"),
            "Die Setup-Felder konnten nicht geladen werden.");

    public Task<ApiErgebnis<SetupFeldDto>> SetupFeldAnlegenAsync(Guid orgId, SetupFeldAnlegenAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SetupFeldDto>(() => http.PostAsJsonAsync($"{Org(orgId)}/setup-felder", anfrage),
            "Das Setup-Feld konnte nicht angelegt werden.");

    public Task<ApiErgebnis<SetupFeldDto>> SetupFeldAendernAsync(Guid orgId, Guid id, SetupFeldAendernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SetupFeldDto>(() => http.PutAsJsonAsync($"{Org(orgId)}/setup-felder/{id}", anfrage),
            "Das Setup-Feld konnte nicht gespeichert werden.");

    public Task<ApiErgebnis<List<SetupFeldDto>>> SetupFelderSortierenAsync(Guid orgId, SetupFeldReihenfolgeAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<List<SetupFeldDto>>(() => http.PutAsJsonAsync($"{Org(orgId)}/setup-felder/reihenfolge", anfrage),
            "Die Reihenfolge konnte nicht gespeichert werden.");

    public Task<ApiErgebnis<Leer>> SetupFeldLoeschenAsync(Guid orgId, Guid id) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"{Org(orgId)}/setup-felder/{id}"),
            "Das Setup-Feld konnte nicht gelöscht werden.");

    // ---------- Setup-Vorlagen ----------

    private static string Vorlagen(Guid orgId, Guid fahrzeugId) => $"{Org(orgId)}/fahrzeuge/{fahrzeugId}/setup-vorlagen";

    public Task<ApiErgebnis<List<SetupVorlageKurzDto>>> SetupVorlagenAsync(Guid orgId, Guid fahrzeugId) =>
        ApiAufruf.MitInhaltAsync<List<SetupVorlageKurzDto>>(() => http.GetAsync(Vorlagen(orgId, fahrzeugId)),
            "Die Setup-Vorlagen konnten nicht geladen werden.");

    public Task<ApiErgebnis<SetupVorlageDto>> SetupVorlageAsync(Guid orgId, Guid fahrzeugId, Guid id) =>
        ApiAufruf.MitInhaltAsync<SetupVorlageDto>(() => http.GetAsync($"{Vorlagen(orgId, fahrzeugId)}/{id}"),
            "Die Setup-Vorlage konnte nicht geladen werden.");

    public Task<ApiErgebnis<SetupVorlageDto>> SetupVorlageAnlegenAsync(Guid orgId, Guid fahrzeugId, SetupVorlageSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SetupVorlageDto>(() => http.PostAsJsonAsync(Vorlagen(orgId, fahrzeugId), anfrage),
            "Die Setup-Vorlage konnte nicht angelegt werden.");

    public Task<ApiErgebnis<SetupVorlageDto>> SetupVorlageAendernAsync(Guid orgId, Guid fahrzeugId, Guid id, SetupVorlageSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SetupVorlageDto>(() => http.PutAsJsonAsync($"{Vorlagen(orgId, fahrzeugId)}/{id}", anfrage),
            "Die Setup-Vorlage konnte nicht gespeichert werden.");

    public Task<ApiErgebnis<Leer>> SetupVorlageLoeschenAsync(Guid orgId, Guid fahrzeugId, Guid id) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"{Vorlagen(orgId, fahrzeugId)}/{id}"),
            "Die Setup-Vorlage konnte nicht gelöscht werden.");
}
