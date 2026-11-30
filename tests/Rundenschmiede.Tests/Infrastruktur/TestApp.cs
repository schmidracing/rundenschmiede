using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rundenschmiede.Api.Data;

namespace Rundenschmiede.Tests.Infrastruktur;

/// <summary>
/// Startet die echte API im Speicher mit einer frischen SQLite-Datenbank in einer temporären Datei.
/// Jede Anfrage bekommt wie in Produktion ihre eigene Verbindung, dadurch sind auch
/// gleichzeitige Aufrufe realistisch testbar (eine gemeinsame In-Memory-Verbindung ist nicht threadsicher).
/// Pro Test neu erzeugen (using var app = new TestApp()), die Datei wird beim Dispose gelöscht.
/// </summary>
public class TestApp : WebApplicationFactory<Program>
{
    private readonly string _datei = Path.Combine(Path.GetTempPath(), $"rundenschmiede-test-{Guid.NewGuid():N}.db");

    private string Verbindung => new SqliteConnectionStringBuilder
    {
        DataSource = _datei,
        Pooling = false, // sonst bleibt die Datei nach dem Test gesperrt
        DefaultTimeout = 30,
    }.ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(Verbindung));

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
            // WAL: Lesen blockiert Schreiben nicht, wie später auf dem Server
            db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
        });
    }

    /// <summary>Direkter DB-Zugriff zum Vorbereiten von Testdaten.</summary>
    public async Task MitDb(Func<AppDbContext, Task> aktion)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await aktion(db);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var endung in new[] { "", "-wal", "-shm" })
        {
            try { File.Delete(_datei + endung); }
            catch (IOException) { /* Aufräumen ist best effort */ }
        }
    }
}

internal static class ServiceCollectionErweiterungen
{
    public static void RemoveAll<T>(this IServiceCollection services)
    {
        foreach (var d in services.Where(d => d.ServiceType == typeof(T)).ToList())
            services.Remove(d);
    }
}
