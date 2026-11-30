using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Hängt am gemeinsamen HttpClient: meldet die API 401, wird der Benutzer abgemeldet
/// und zur Login-Seite geschickt. Ausgenommen sind Login, Ich und Einladungen,
/// die 401/404 selbst behandeln.
/// </summary>
public sealed class NichtAngemeldetHandler(IServiceProvider dienste, NavigationManager navigation) : DelegatingHandler
{
    private static readonly string[] Ausnahmen = ["api/auth/login", "api/auth/ich", "api/einladungen/"];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var antwort = await base.SendAsync(request, cancellationToken);

        if (antwort.StatusCode == HttpStatusCode.Unauthorized && !IstAusnahme(request.RequestUri))
        {
            // Lazy auflösen, sonst Kreis: AuthZustand -> AuthApi -> HttpClient -> Handler
            if (dienste.GetRequiredService<AuthenticationStateProvider>() is AuthZustand zustand)
                zustand.Abgemeldet();

            var relativ = navigation.ToBaseRelativePath(navigation.Uri);
            if (!relativ.StartsWith("login", StringComparison.OrdinalIgnoreCase))
                navigation.NavigateTo(LoginAdresse.Mit(relativ));
        }

        return antwort;
    }

    private static bool IstAusnahme(Uri? adresse)
    {
        var pfad = adresse?.IsAbsoluteUri == true ? adresse.AbsolutePath.TrimStart('/') : adresse?.OriginalString.TrimStart('/') ?? "";
        return Ausnahmen.Any(a => pfad.StartsWith(a, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Baut die Login-Adresse mit Rücksprung und prüft Rücksprungziele.</summary>
public static class LoginAdresse
{
    public static string Mit(string? zurueck) =>
        string.IsNullOrEmpty(zurueck) ? "login" : $"login?zurueck={Uri.EscapeDataString(zurueck)}";

    /// <summary>Nur relative Ziele innerhalb der App zulassen (kein offener Redirect).</summary>
    public static string SicheresZiel(string? zurueck)
    {
        if (string.IsNullOrWhiteSpace(zurueck)) return "";
        if (zurueck.Contains("://") || zurueck.StartsWith("//") || zurueck.StartsWith('\\')) return "";
        return zurueck.TrimStart('/');
    }
}
