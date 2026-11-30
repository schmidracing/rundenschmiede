using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rundenschmiede.Api.Data;

namespace Rundenschmiede.Api.Betrieb;

/// <summary>Für <c>/api/health</c>: gesund, wenn die Datenbank erreichbar ist.</summary>
public class DatenbankHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(ct)
                ? HealthCheckResult.Healthy("Datenbank erreichbar.")
                : HealthCheckResult.Unhealthy("Datenbank nicht erreichbar.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Datenbank nicht erreichbar.", ex);
        }
    }
}
