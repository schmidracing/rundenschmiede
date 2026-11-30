using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rundenschmiede.Api.Data;

namespace Rundenschmiede.Tests.Infrastruktur;

/// <summary>
/// Startet die echte API im Speicher mit einer frischen SQLite-In-Memory-Datenbank.
/// Pro Testklasse eine Instanz (IClassFixture) oder pro Test neu erzeugen für volle Isolation.
/// </summary>
public class TestApp : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _verbindung = new("DataSource=:memory:");

    public TestApp()
    {
        _verbindung.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(_verbindung));

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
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
        if (disposing) _verbindung.Dispose();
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
