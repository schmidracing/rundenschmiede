using System.Net.Http.Json;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Renndaten eines Teams: Veranstaltungen, Sessions, Fahrzeuge der Session, Runden, Stints und Setup pro Stint
/// (Vertrag: Shared/Dtos/RenndatenDtos.cs).
/// </summary>
public sealed class RenndatenApi(HttpClient http)
{
    private static string Veranstaltungen(Guid orgId) => $"api/organisationen/{orgId}/veranstaltungen";
    private static string Veranstaltung(Guid orgId, Guid vId) => $"{Veranstaltungen(orgId)}/{vId}";
    private static string Session(Guid orgId, Guid vId, Guid sId) => $"{Veranstaltung(orgId, vId)}/sessions/{sId}";
    private static string Fahrzeug(SessionFahrzeugPfad p) => $"{Session(p.OrgId, p.VeranstaltungId, p.SessionId)}/fahrzeuge/{p.SessionFahrzeugId}";

    // ---------- Veranstaltungen ----------

    /// <summary>Sichtbare Veranstaltungen der Organisation, neueste zuerst. Optional nur eines Teams.</summary>
    public Task<ApiErgebnis<List<VeranstaltungListeDto>>> VeranstaltungenAsync(Guid orgId, Guid? teamId = null) =>
        ApiAufruf.MitInhaltAsync<List<VeranstaltungListeDto>>(
            () => http.GetAsync(Veranstaltungen(orgId) + (teamId is { } t ? $"?teamId={t}" : "")),
            "Die Veranstaltungen konnten nicht geladen werden.");

    public Task<ApiErgebnis<VeranstaltungDto>> VeranstaltungAsync(Guid orgId, Guid vId) =>
        ApiAufruf.MitInhaltAsync<VeranstaltungDto>(() => http.GetAsync(Veranstaltung(orgId, vId)),
            "Die Veranstaltung konnte nicht geladen werden.");

    public Task<ApiErgebnis<VeranstaltungDto>> VeranstaltungAnlegenAsync(Guid orgId, VeranstaltungAnlegenAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<VeranstaltungDto>(() => http.PostAsJsonAsync(Veranstaltungen(orgId), anfrage),
            "Die Veranstaltung konnte nicht angelegt werden.");

    public Task<ApiErgebnis<VeranstaltungDto>> VeranstaltungAendernAsync(Guid orgId, Guid vId, VeranstaltungAendernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<VeranstaltungDto>(() => http.PutAsJsonAsync(Veranstaltung(orgId, vId), anfrage),
            "Die Veranstaltung konnte nicht gespeichert werden.");

    /// <summary>Löscht die Veranstaltung mit allen Sessions, Runden und Stints.</summary>
    public Task<ApiErgebnis<Leer>> VeranstaltungLoeschenAsync(Guid orgId, Guid vId) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync(Veranstaltung(orgId, vId)),
            "Die Veranstaltung konnte nicht gelöscht werden.");

    // ---------- Sessions ----------

    /// <summary>Alles für die Session-Seite: Fahrzeuge, Runden, Stints, Kennzahlen.</summary>
    public Task<ApiErgebnis<SessionDetailDto>> SessionAsync(Guid orgId, Guid vId, Guid sId) =>
        ApiAufruf.MitInhaltAsync<SessionDetailDto>(() => http.GetAsync(Session(orgId, vId, sId)),
            "Die Session konnte nicht geladen werden.");

    public Task<ApiErgebnis<SessionDetailDto>> SessionAnlegenAsync(Guid orgId, Guid vId, SessionSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SessionDetailDto>(() => http.PostAsJsonAsync($"{Veranstaltung(orgId, vId)}/sessions", anfrage),
            "Die Session konnte nicht angelegt werden.");

    public Task<ApiErgebnis<SessionDetailDto>> SessionAendernAsync(Guid orgId, Guid vId, Guid sId, SessionSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SessionDetailDto>(() => http.PutAsJsonAsync(Session(orgId, vId, sId), anfrage),
            "Die Session konnte nicht gespeichert werden.");

    public Task<ApiErgebnis<Leer>> SessionLoeschenAsync(Guid orgId, Guid vId, Guid sId) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync(Session(orgId, vId, sId)),
            "Die Session konnte nicht gelöscht werden.");

    // ---------- Fahrzeuge der Session ----------

    /// <summary>409, wenn das Fahrzeug schon in der Session ist.</summary>
    public Task<ApiErgebnis<SessionFahrzeugDto>> FahrzeugHinzufuegenAsync(Guid orgId, Guid vId, Guid sId, Guid fahrzeugId) =>
        ApiAufruf.MitInhaltAsync<SessionFahrzeugDto>(
            () => http.PostAsJsonAsync($"{Session(orgId, vId, sId)}/fahrzeuge", new SessionFahrzeugAnlegenAnfrage(fahrzeugId)),
            "Das Fahrzeug konnte nicht hinzugefügt werden.");

    /// <summary>Entfernt das Fahrzeug aus der Session samt Runden und Stints.</summary>
    public Task<ApiErgebnis<Leer>> FahrzeugEntfernenAsync(SessionFahrzeugPfad pfad) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync(Fahrzeug(pfad)),
            "Das Fahrzeug konnte nicht entfernt werden.");

    // ---------- Runden ----------

    /// <summary>Liest Text oder eine Rundenliste und schlägt ungültige Runden und Stints vor. Speichert nichts.</summary>
    public Task<ApiErgebnis<RundenVorschauDto>> RundenVorschauAsync(SessionFahrzeugPfad pfad, RundenVorschauAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<RundenVorschauDto>(() => http.PostAsJsonAsync($"{Fahrzeug(pfad)}/runden/vorschau", anfrage),
            "Die Vorschau konnte nicht erstellt werden.");

    /// <summary>Ersetzt alle Runden (optional mit Stints).</summary>
    public Task<ApiErgebnis<SessionFahrzeugDto>> RundenSpeichernAsync(SessionFahrzeugPfad pfad, RundenSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SessionFahrzeugDto>(() => http.PutAsJsonAsync($"{Fahrzeug(pfad)}/runden", anfrage),
            "Die Runden konnten nicht gespeichert werden.");

    public Task<ApiErgebnis<SessionFahrzeugDto>> RundeAendernAsync(SessionFahrzeugPfad pfad, int nummer, RundeAendernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SessionFahrzeugDto>(() => http.PutAsJsonAsync($"{Fahrzeug(pfad)}/runden/{nummer}", anfrage),
            "Die Runde konnte nicht gespeichert werden.");

    // ---------- Stints ----------

    /// <summary>Ersetzt die Stint-Liste (mit Id ändern, ohne Id neu, fehlende löschen).</summary>
    public Task<ApiErgebnis<SessionFahrzeugDto>> StintsSpeichernAsync(SessionFahrzeugPfad pfad, StintsSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<SessionFahrzeugDto>(() => http.PutAsJsonAsync($"{Fahrzeug(pfad)}/stints", anfrage),
            "Die Stints konnten nicht gespeichert werden.");

    public Task<ApiErgebnis<StintDto>> StintAnlegenAsync(SessionFahrzeugPfad pfad, StintSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<StintDto>(() => http.PostAsJsonAsync($"{Fahrzeug(pfad)}/stints", anfrage),
            "Der Stint konnte nicht angelegt werden.");

    public Task<ApiErgebnis<StintDto>> StintAendernAsync(SessionFahrzeugPfad pfad, Guid stintId, StintSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<StintDto>(() => http.PutAsJsonAsync($"{Fahrzeug(pfad)}/stints/{stintId}", anfrage),
            "Der Stint konnte nicht gespeichert werden.");

    public Task<ApiErgebnis<Leer>> StintLoeschenAsync(SessionFahrzeugPfad pfad, Guid stintId) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"{Fahrzeug(pfad)}/stints/{stintId}"),
            "Der Stint konnte nicht gelöscht werden.");

    // ---------- Setup pro Stint ----------

    public Task<ApiErgebnis<StintSetupDto>> StintSetupAsync(SessionFahrzeugPfad pfad, Guid stintId) =>
        ApiAufruf.MitInhaltAsync<StintSetupDto>(() => http.GetAsync($"{Fahrzeug(pfad)}/stints/{stintId}/setup"),
            "Das Setup konnte nicht geladen werden.");

    public Task<ApiErgebnis<StintSetupDto>> StintSetupSpeichernAsync(SessionFahrzeugPfad pfad, Guid stintId, StintSetupSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<StintSetupDto>(() => http.PutAsJsonAsync($"{Fahrzeug(pfad)}/stints/{stintId}/setup", anfrage),
            "Das Setup konnte nicht gespeichert werden.");

    /// <summary>Lädt eine Setup-Vorlage des Fahrzeugs in den Stint und speichert sofort.</summary>
    public Task<ApiErgebnis<StintSetupDto>> StintSetupVorlageLadenAsync(SessionFahrzeugPfad pfad, Guid stintId, Guid vorlageId) =>
        ApiAufruf.MitInhaltAsync<StintSetupDto>(() => http.PostAsync($"{Fahrzeug(pfad)}/stints/{stintId}/setup/vorlage/{vorlageId}", null),
            "Die Vorlage konnte nicht geladen werden.");
}

/// <summary>Adresse eines Fahrzeugs in einer Session ({sf} im Vertrag).</summary>
public sealed record SessionFahrzeugPfad(Guid OrgId, Guid VeranstaltungId, Guid SessionId, Guid SessionFahrzeugId);
