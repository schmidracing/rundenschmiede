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
