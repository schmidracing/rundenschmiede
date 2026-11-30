using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Rundenschmiede.Api.Betrieb;

/// <summary>
/// Begrenzt Login, Einladung annehmen und Passwort zurücksetzen pro IP-Adresse (Schutz gegen Passwort-Raten).
/// Konfiguration:
/// <list type="bullet">
/// <item><c>RateLimit:Aktiv</c>: Standard <c>true</c>, in der Testumgebung <c>false</c>.</item>
/// <item><c>RateLimit:ProMinute</c>: erlaubte Anfragen pro IP und Minute (Standard 10).</item>
/// </list>
/// Hinter einem Reverse Proxy kommt die echte IP über die Forwarded-Header (siehe Program.cs).
/// </summary>
public static class AnmeldeLimit
{
    /// <summary>Name der Richtlinie für <c>[EnableRateLimiting(AnmeldeLimit.Richtlinie)]</c>.</summary>
    public const string Richtlinie = "anmeldung";

    /// <summary>Meldung bei 429 (steht wie bei allen Fehlern in Title und Detail).</summary>
    public const string Meldung = "Zu viele Versuche. Bitte warte eine Minute und versuche es dann erneut.";

    public static IServiceCollection AddAnmeldeLimit(this IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, ct) =>
            {
                var antwort = ctx.HttpContext.Response;
                antwort.StatusCode = StatusCodes.Status429TooManyRequests;
                antwort.Headers.RetryAfter = "60";
                await antwort.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = Meldung,
                    Detail = Meldung,
                }, options: null, contentType: "application/problem+json", cancellationToken: ct);
            };

            // Konfiguration erst pro Anfrage lesen, damit Tests sie über UseSetting ändern können
            o.AddPolicy(Richtlinie, http =>
            {
                var config = http.RequestServices.GetRequiredService<IConfiguration>();
                var umgebung = http.RequestServices.GetRequiredService<IHostEnvironment>();
                var aktiv = config.GetValue<bool?>("RateLimit:Aktiv") ?? !umgebung.IsEnvironment("Testing");
                if (!aktiv) return RateLimitPartition.GetNoLimiter("aus");

                var proMinute = Math.Max(1, config.GetValue<int?>("RateLimit:ProMinute") ?? 10);
                var ip = http.Connection.RemoteIpAddress?.ToString() ?? "unbekannt";
                return RateLimitPartition.GetFixedWindowLimiter($"{ip}|{proMinute}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = proMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                });
            });
        });
        return services;
    }
}
