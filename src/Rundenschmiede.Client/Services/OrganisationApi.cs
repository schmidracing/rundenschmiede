using System.Net.Http.Json;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Verwaltung einer Organisation: Teams, Team-Mitglieder, Mitglieder, Einladungen, Passwort-Links
/// (Vertrag: Shared/Dtos/OrganisationDtos.cs und AuthDtos.cs).
/// </summary>
public sealed class OrganisationApi(HttpClient http)
{
    private static string Org(Guid orgId) => $"api/organisationen/{orgId}";

    // ---------- Organisation ----------

    public Task<ApiErgebnis<OrganisationDto>> OrganisationAsync(Guid orgId) =>
        ApiAufruf.MitInhaltAsync<OrganisationDto>(() => http.GetAsync(Org(orgId)),
            "Die Organisation konnte nicht geladen werden.");

    // ---------- Teams ----------

    public Task<ApiErgebnis<List<TeamDto>>> TeamsAsync(Guid orgId) =>
        ApiAufruf.MitInhaltAsync<List<TeamDto>>(() => http.GetAsync($"{Org(orgId)}/teams"),
            "Die Teams konnten nicht geladen werden.");

    public Task<ApiErgebnis<TeamDto>> TeamAsync(Guid orgId, Guid teamId) =>
        ApiAufruf.MitInhaltAsync<TeamDto>(() => http.GetAsync($"{Org(orgId)}/teams/{teamId}"),
            "Das Team konnte nicht geladen werden.");

    public Task<ApiErgebnis<TeamDto>> TeamAnlegenAsync(Guid orgId, TeamSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<TeamDto>(() => http.PostAsJsonAsync($"{Org(orgId)}/teams", anfrage),
            "Das Team konnte nicht angelegt werden.");

    public Task<ApiErgebnis<TeamDto>> TeamAendernAsync(Guid orgId, Guid teamId, TeamSpeichernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<TeamDto>(() => http.PutAsJsonAsync($"{Org(orgId)}/teams/{teamId}", anfrage),
            "Das Team konnte nicht gespeichert werden.");

    /// <summary>409, wenn das Team noch Veranstaltungen hat.</summary>
    public Task<ApiErgebnis<Leer>> TeamLoeschenAsync(Guid orgId, Guid teamId) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"{Org(orgId)}/teams/{teamId}"),
            "Das Team konnte nicht gelöscht werden.");

    // ---------- Team-Mitglieder ----------

    public Task<ApiErgebnis<List<TeamMitgliedDto>>> TeamMitgliederAsync(Guid orgId, Guid teamId) =>
        ApiAufruf.MitInhaltAsync<List<TeamMitgliedDto>>(() => http.GetAsync($"{Org(orgId)}/teams/{teamId}/mitglieder"),
            "Die Team-Mitglieder konnten nicht geladen werden.");

    public Task<ApiErgebnis<TeamMitgliedDto>> TeamMitgliedAnlegenAsync(Guid orgId, Guid teamId, TeamMitgliedAnlegenAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<TeamMitgliedDto>(() => http.PostAsJsonAsync($"{Org(orgId)}/teams/{teamId}/mitglieder", anfrage),
            "Das Team-Mitglied konnte nicht hinzugefügt werden.");

    public Task<ApiErgebnis<TeamMitgliedDto>> TeamMitgliedAendernAsync(Guid orgId, Guid teamId, Guid id, TeamMitgliedAendernAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<TeamMitgliedDto>(() => http.PutAsJsonAsync($"{Org(orgId)}/teams/{teamId}/mitglieder/{id}", anfrage),
            "Die Rolle konnte nicht gespeichert werden.");

    public Task<ApiErgebnis<Leer>> TeamMitgliedEntfernenAsync(Guid orgId, Guid teamId, Guid id) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"{Org(orgId)}/teams/{teamId}/mitglieder/{id}"),
            "Die Rolle konnte nicht entfernt werden.");

    // ---------- Mitglieder der Organisation ----------

    public Task<ApiErgebnis<List<MitgliedDto>>> MitgliederAsync(Guid orgId) =>
        ApiAufruf.MitInhaltAsync<List<MitgliedDto>>(() => http.GetAsync($"{Org(orgId)}/mitglieder"),
            "Die Mitglieder konnten nicht geladen werden.");

    /// <summary>409, wenn der letzte Org-Admin entfernt würde.</summary>
    public Task<ApiErgebnis<MitgliedDto>> OrgAdminSetzenAsync(Guid orgId, Guid benutzerId, bool istOrgAdmin) =>
        ApiAufruf.MitInhaltAsync<MitgliedDto>(
            () => http.PutAsJsonAsync($"{Org(orgId)}/mitglieder/{benutzerId}/orgadmin", new OrgAdminSetzenAnfrage(istOrgAdmin)),
            "Das Admin-Recht konnte nicht geändert werden.");

    /// <summary>Entfernt die Person aus der Organisation (mit allen Team-Rollen). 409 beim letzten Org-Admin.</summary>
    public Task<ApiErgebnis<Leer>> MitgliedEntfernenAsync(Guid orgId, Guid benutzerId) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"{Org(orgId)}/mitglieder/{benutzerId}"),
            "Das Mitglied konnte nicht entfernt werden.");

    /// <summary>Erzeugt einen Link zum Zurücksetzen des Passworts, den der Org-Admin selbst weitergibt.</summary>
    public Task<ApiErgebnis<PasswortResetLinkDto>> PasswortLinkAsync(Guid orgId, Guid benutzerId) =>
        ApiAufruf.MitInhaltAsync<PasswortResetLinkDto>(
            () => http.PostAsync($"{Org(orgId)}/mitglieder/{benutzerId}/passwort-zuruecksetzen", null),
            "Der Passwort-Link konnte nicht erzeugt werden.");

    // ---------- Einladungen ----------

    public Task<ApiErgebnis<List<EinladungDto>>> EinladungenAsync(Guid orgId) =>
        ApiAufruf.MitInhaltAsync<List<EinladungDto>>(() => http.GetAsync($"{Org(orgId)}/einladungen"),
            "Die Einladungen konnten nicht geladen werden.");

    public Task<ApiErgebnis<EinladungDto>> EinladungAnlegenAsync(Guid orgId, EinladungAnlegenAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<EinladungDto>(() => http.PostAsJsonAsync($"{Org(orgId)}/einladungen", anfrage),
            "Die Einladung konnte nicht angelegt werden.");

    public Task<ApiErgebnis<Leer>> EinladungWiderrufenAsync(Guid orgId, Guid id) =>
        ApiAufruf.OhneInhaltAsync(() => http.DeleteAsync($"{Org(orgId)}/einladungen/{id}"),
            "Die Einladung konnte nicht widerrufen werden.");
}
