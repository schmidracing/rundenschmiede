using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Data;

namespace Rundenschmiede.Api.Betrieb;

/// <summary>
/// Datenbank-Anbieter und Verbindung. Konfiguration:
/// <list type="bullet">
/// <item><c>Datenbank:Anbieter</c>: derzeit nur <c>Sqlite</c> (Standard). PostgreSQL/SQL Server kommen später,
///       siehe <c>docs/VEROEFFENTLICHEN.md</c>, Abschnitt „Datenbank wechseln“.</item>
/// <item><c>ConnectionStrings:Default</c>: bei SQLite z. B. <c>Data Source=daten/rundenschmiede.db</c>.
///       Relative Pfade gelten ab dem Content-Root (Ordner der App), nicht ab dem aktuellen Arbeitsverzeichnis.</item>
/// </list>
/// </summary>
public static class Datenbank
{
    public const string Sqlite = "Sqlite";

    /// <summary>Gewählter Anbieter aus <c>Datenbank:Anbieter</c> (Standard: Sqlite).</summary>
    public static string Anbieter(IConfiguration config) =>
        string.IsNullOrWhiteSpace(config["Datenbank:Anbieter"]) ? Sqlite : config["Datenbank:Anbieter"]!.Trim();

    /// <summary>
    /// SQLite-Verbindung mit absolutem Dateipfad: relative <c>Data Source</c> wird gegen den Content-Root aufgelöst.
    /// Ohne Connection-String: <c>daten/rundenschmiede.db</c>.
    /// </summary>
    public static string SqliteVerbindung(string? connectionString, string contentRoot)
    {
        var b = new SqliteConnectionStringBuilder(string.IsNullOrWhiteSpace(connectionString)
            ? "Data Source=daten/rundenschmiede.db"
            : connectionString);
        var quelle = b.DataSource;
        if (!string.IsNullOrEmpty(quelle) && quelle != ":memory:" && !quelle.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            && !Path.IsPathRooted(quelle))
            b.DataSource = Path.GetFullPath(Path.Combine(contentRoot, quelle));
        return b.ToString();
    }

    /// <summary>Legt den Ordner der SQLite-Datei an, falls er fehlt.</summary>
    public static void SqliteOrdnerAnlegen(string verbindung)
    {
        var quelle = new SqliteConnectionStringBuilder(verbindung).DataSource;
        if (string.IsNullOrEmpty(quelle) || quelle == ":memory:" || quelle.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return;
        var ordner = Path.GetDirectoryName(Path.GetFullPath(quelle));
        if (!string.IsNullOrEmpty(ordner)) Directory.CreateDirectory(ordner);
    }

    /// <summary>
    /// Beim Start (nicht in Tests): Ordner anlegen, Migrationen ausführen, bei SQLite WAL einschalten
    /// (Lesen blockiert Schreiben nicht, verträgt gleichzeitige Zugriffe besser; die Einstellung bleibt in der Datei).
    /// </summary>
    public static void Vorbereiten(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (db.Database.IsSqlite())
            SqliteOrdnerAnlegen(db.Database.GetConnectionString()!);

        db.Database.Migrate();

        if (db.Database.IsSqlite())
            db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
    }
}
