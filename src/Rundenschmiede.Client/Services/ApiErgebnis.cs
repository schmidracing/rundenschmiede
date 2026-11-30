using System.Net;
using System.Net.Http.Json;

namespace Rundenschmiede.Client.Services;

/// <summary>Ergebnis eines API-Aufrufs: entweder Wert oder deutsche Fehlermeldung.</summary>
public sealed record ApiErgebnis<T>(T? Wert, string? Fehler, HttpStatusCode? Status)
{
    public bool Erfolgreich => Fehler is null;

    public static ApiErgebnis<T> Ok(T wert) => new(wert, null, HttpStatusCode.OK);
    public static ApiErgebnis<T> Fehlgeschlagen(string fehler, HttpStatusCode? status = null) => new(default, fehler, status);
}

/// <summary>Hilfen zum Auslesen von ProblemDetails-Antworten der API.</summary>
public static class ApiFehler
{
    public const string KeineVerbindung = "Keine Verbindung zum Server. Bitte später erneut versuchen.";

    private sealed record ProblemInfo(string? Title, string? Detail, Dictionary<string, string[]>? Errors);

    /// <summary>Liest die Fehlermeldung aus ProblemDetails (Detail, sonst Validierungsfehler, sonst Titel).</summary>
    public static async Task<string> MeldungLesenAsync(HttpResponseMessage antwort, string standard)
    {
        try
        {
            var problem = await antwort.Content.ReadFromJsonAsync<ProblemInfo>();
            if (!string.IsNullOrWhiteSpace(problem?.Detail))
                return problem.Detail;
            if (problem?.Errors is { Count: > 0 } fehler)
                return string.Join(" ", fehler.Values.SelectMany(f => f));
            if (!string.IsNullOrWhiteSpace(problem?.Title))
                return problem.Title;
        }
        catch
        {
            // Kein ProblemDetails im Body: Standardmeldung verwenden
        }
        return standard;
    }
}

/// <summary>Kein Rückgabewert (z. B. bei 204 No Content).</summary>
public readonly record struct Leer;

/// <summary>
/// Gemeinsamer Ablauf für typisierte API-Dienste: Aufruf ausführen, Erfolg lesen,
/// Fehler als deutsche Meldung aus ProblemDetails übernehmen.
/// </summary>
internal static class ApiAufruf
{
    /// <summary>Führt den Aufruf aus und liest bei Erfolg den Inhalt als <typeparamref name="T"/>.</summary>
    public static async Task<ApiErgebnis<T>> MitInhaltAsync<T>(Func<Task<HttpResponseMessage>> aufruf, string standardFehler)
    {
        try
        {
            using var antwort = await aufruf();
            if (!antwort.IsSuccessStatusCode)
                return ApiErgebnis<T>.Fehlgeschlagen(await FehlerAsync(antwort, standardFehler), antwort.StatusCode);

            var wert = await antwort.Content.ReadFromJsonAsync<T>();
            return wert is null
                ? ApiErgebnis<T>.Fehlgeschlagen("Unerwartete Antwort vom Server.", antwort.StatusCode)
                : new ApiErgebnis<T>(wert, null, antwort.StatusCode);
        }
        catch (HttpRequestException)
        {
            return ApiErgebnis<T>.Fehlgeschlagen(ApiFehler.KeineVerbindung);
        }
        catch (System.Text.Json.JsonException)
        {
            return ApiErgebnis<T>.Fehlgeschlagen("Unerwartete Antwort vom Server.");
        }
    }

    /// <summary>Führt einen Aufruf ohne Rückgabeinhalt aus (z. B. 204 bei DELETE).</summary>
    public static async Task<ApiErgebnis<Leer>> OhneInhaltAsync(Func<Task<HttpResponseMessage>> aufruf, string standardFehler)
    {
        try
        {
            using var antwort = await aufruf();
            return antwort.IsSuccessStatusCode
                ? new ApiErgebnis<Leer>(default, null, antwort.StatusCode)
                : ApiErgebnis<Leer>.Fehlgeschlagen(await FehlerAsync(antwort, standardFehler), antwort.StatusCode);
        }
        catch (HttpRequestException)
        {
            return ApiErgebnis<Leer>.Fehlgeschlagen(ApiFehler.KeineVerbindung);
        }
    }

    // 401 leitet der NichtAngemeldetHandler zum Login weiter, die Meldung ist nur der Vollständigkeit halber da.
    private static Task<string> FehlerAsync(HttpResponseMessage antwort, string standardFehler) =>
        antwort.StatusCode == HttpStatusCode.Unauthorized
            ? Task.FromResult("Bitte melde dich erneut an.")
            : ApiFehler.MeldungLesenAsync(antwort, standardFehler);
}
