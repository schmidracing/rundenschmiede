using System.Net.Http.Json;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>Plattform-Admin: Organisationen anlegen, sperren, Admin einladen (Vertrag: Shared/Dtos/AdminDtos.cs).</summary>
public sealed class AdminApi(HttpClient http)
{
    private const string Basis = "api/admin/organisationen";

    public Task<ApiErgebnis<List<AdminOrganisationDto>>> OrganisationenAsync() =>
        ApiAufruf.MitInhaltAsync<List<AdminOrganisationDto>>(() => http.GetAsync(Basis),
            "Die Organisationen konnten nicht geladen werden.");

    /// <summary>Legt die Organisation an und lädt den ersten Org-Admin ein. 409, wenn der Name schon vergeben ist.</summary>
    public Task<ApiErgebnis<OrganisationAngelegtDto>> OrganisationAnlegenAsync(OrganisationAnlegenAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<OrganisationAngelegtDto>(() => http.PostAsJsonAsync(Basis, anfrage),
            "Die Organisation konnte nicht angelegt werden.");

    public Task<ApiErgebnis<AdminOrganisationDto>> SperrenAsync(Guid id) =>
        ApiAufruf.MitInhaltAsync<AdminOrganisationDto>(() => http.PostAsync($"{Basis}/{id}/sperren", null),
            "Die Organisation konnte nicht gesperrt werden.");

    public Task<ApiErgebnis<AdminOrganisationDto>> EntsperrenAsync(Guid id) =>
        ApiAufruf.MitInhaltAsync<AdminOrganisationDto>(() => http.PostAsync($"{Basis}/{id}/entsperren", null),
            "Die Organisation konnte nicht entsperrt werden.");

    /// <summary>Neue Einladung als Org-Admin (z. B. wenn der erste Link verloren ging).</summary>
    public Task<ApiErgebnis<AdminEinladungDto>> AdminEinladenAsync(Guid id, AdminEinladungAnfrage anfrage) =>
        ApiAufruf.MitInhaltAsync<AdminEinladungDto>(() => http.PostAsJsonAsync($"{Basis}/{id}/admin-einladung", anfrage),
            "Die Einladung konnte nicht erzeugt werden.");
}
