using System.Net;
using System.Net.Http.Json;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>Zugriff auf Login und Einladungen (Vertrag: Shared/Dtos/AuthDtos.cs).</summary>
public sealed class AuthApi(HttpClient http)
{
    public async Task<ApiErgebnis<AktuellerBenutzerDto>> LoginAsync(LoginAnfrage anfrage)
    {
        try
        {
            using var antwort = await http.PostAsJsonAsync("api/auth/login", anfrage);
            if (antwort.StatusCode == HttpStatusCode.Unauthorized)
                return ApiErgebnis<AktuellerBenutzerDto>.Fehlgeschlagen("E-Mail oder Passwort ist falsch.", antwort.StatusCode);
            if (!antwort.IsSuccessStatusCode)
                return ApiErgebnis<AktuellerBenutzerDto>.Fehlgeschlagen(
                    await ApiFehler.MeldungLesenAsync(antwort, "Anmelden ist fehlgeschlagen."), antwort.StatusCode);

            var benutzer = await antwort.Content.ReadFromJsonAsync<AktuellerBenutzerDto>();
            return benutzer is null
                ? ApiErgebnis<AktuellerBenutzerDto>.Fehlgeschlagen("Unerwartete Antwort vom Server.")
                : ApiErgebnis<AktuellerBenutzerDto>.Ok(benutzer);
        }
        catch (HttpRequestException)
        {
            return ApiErgebnis<AktuellerBenutzerDto>.Fehlgeschlagen(ApiFehler.KeineVerbindung);
        }
    }

    public async Task LogoutAsync()
    {
        try
        {
            using var antwort = await http.PostAsync("api/auth/logout", null);
        }
        catch (HttpRequestException)
        {
            // Abmelden im Client trotzdem durchführen
        }
    }

    /// <summary>Aktuell angemeldeter Benutzer oder null (nicht angemeldet oder Server nicht erreichbar).</summary>
    public async Task<AktuellerBenutzerDto?> IchAsync()
    {
        try
        {
            using var antwort = await http.GetAsync("api/auth/ich");
            if (!antwort.IsSuccessStatusCode)
                return null;
            return await antwort.Content.ReadFromJsonAsync<AktuellerBenutzerDto>();
        }
        catch (Exception e) when (e is HttpRequestException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>Einladung lesen. Fehler, wenn unbekannt, abgelaufen oder schon angenommen (404).</summary>
    public async Task<ApiErgebnis<EinladungInfoDto>> EinladungLesenAsync(string token)
    {
        try
        {
            using var antwort = await http.GetAsync($"api/einladungen/{Uri.EscapeDataString(token)}");
            if (antwort.StatusCode == HttpStatusCode.NotFound)
                return ApiErgebnis<EinladungInfoDto>.Fehlgeschlagen(
                    "Diese Einladung ist ungültig, abgelaufen oder wurde schon angenommen.", antwort.StatusCode);
            if (!antwort.IsSuccessStatusCode)
                return ApiErgebnis<EinladungInfoDto>.Fehlgeschlagen(
                    await ApiFehler.MeldungLesenAsync(antwort, "Die Einladung konnte nicht geladen werden."), antwort.StatusCode);

            var info = await antwort.Content.ReadFromJsonAsync<EinladungInfoDto>();
            return info is null
                ? ApiErgebnis<EinladungInfoDto>.Fehlgeschlagen("Unerwartete Antwort vom Server.")
                : ApiErgebnis<EinladungInfoDto>.Ok(info);
        }
        catch (HttpRequestException)
        {
            return ApiErgebnis<EinladungInfoDto>.Fehlgeschlagen(ApiFehler.KeineVerbindung);
        }
    }

    /// <summary>Einladung annehmen. Bei Erfolg ist der Benutzer danach angemeldet (Cookie gesetzt).</summary>
    public async Task<ApiErgebnis<AktuellerBenutzerDto>> EinladungAnnehmenAsync(EinladungAnnehmenAnfrage anfrage)
    {
        try
        {
            using var antwort = await http.PostAsJsonAsync("api/einladungen/annehmen", anfrage);
            if (antwort.StatusCode == HttpStatusCode.NotFound)
                return ApiErgebnis<AktuellerBenutzerDto>.Fehlgeschlagen(
                    "Diese Einladung ist ungültig, abgelaufen oder wurde schon angenommen.", antwort.StatusCode);
            if (!antwort.IsSuccessStatusCode)
                return ApiErgebnis<AktuellerBenutzerDto>.Fehlgeschlagen(
                    await ApiFehler.MeldungLesenAsync(antwort, "Die Einladung konnte nicht angenommen werden."), antwort.StatusCode);

            var benutzer = await antwort.Content.ReadFromJsonAsync<AktuellerBenutzerDto>();
            return benutzer is null
                ? ApiErgebnis<AktuellerBenutzerDto>.Fehlgeschlagen("Unerwartete Antwort vom Server.")
                : ApiErgebnis<AktuellerBenutzerDto>.Ok(benutzer);
        }
        catch (HttpRequestException)
        {
            return ApiErgebnis<AktuellerBenutzerDto>.Fehlgeschlagen(ApiFehler.KeineVerbindung);
        }
    }

    /// <summary>
    /// Neues Passwort über den Link vom Org-Admin setzen (anonym).
    /// 400 bei ungültigem/abgelaufenem Link oder zu schwachem Passwort, die Meldung kommt vom Server.
    /// </summary>
    public Task<ApiErgebnis<Leer>> PasswortZuruecksetzenAsync(PasswortZuruecksetzenAnfrage anfrage) =>
        ApiAufruf.OhneInhaltAsync(() => http.PostAsJsonAsync("api/auth/passwort-zuruecksetzen", anfrage),
            "Das Passwort konnte nicht geändert werden.");

    /// <summary>Eigenes Passwort ändern. 400, wenn das bisherige Passwort falsch oder das neue zu schwach ist.</summary>
    public Task<ApiErgebnis<Leer>> PasswortAendernAsync(PasswortAendernAnfrage anfrage) =>
        ApiAufruf.OhneInhaltAsync(() => http.PostAsJsonAsync("api/auth/passwort-aendern", anfrage),
            "Das Passwort konnte nicht geändert werden.");
}
