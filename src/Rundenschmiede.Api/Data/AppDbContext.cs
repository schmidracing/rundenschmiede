using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Domain;

namespace Rundenschmiede.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<Benutzer, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Organisation> Organisationen => Set<Organisation>();
    public DbSet<OrgMitgliedschaft> OrgMitgliedschaften => Set<OrgMitgliedschaft>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMitglied> TeamMitglieder => Set<TeamMitglied>();
    public DbSet<Fahrzeug> Fahrzeuge => Set<Fahrzeug>();
    public DbSet<SetupFeld> SetupFelder => Set<SetupFeld>();
    public DbSet<SetupVorlage> SetupVorlagen => Set<SetupVorlage>();
    public DbSet<SetupVorlageWert> SetupVorlageWerte => Set<SetupVorlageWert>();
    public DbSet<Strecke> Strecken => Set<Strecke>();
    public DbSet<Veranstaltung> Veranstaltungen => Set<Veranstaltung>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<SessionFahrzeug> SessionFahrzeuge => Set<SessionFahrzeug>();
    public DbSet<Runde> Runden => Set<Runde>();
    public DbSet<Sektorzeit> Sektorzeiten => Set<Sektorzeit>();
    public DbSet<Stint> Stints => Set<Stint>();
    public DbSet<StintSetupWert> StintSetupWerte => Set<StintSetupWert>();
    public DbSet<Freigabe> Freigaben => Set<Freigabe>();
    public DbSet<Folgen> Folgen => Set<Folgen>();
    public DbSet<Einladung> Einladungen => Set<Einladung>();

    /// <summary>
    /// Alle DateTime-Werte werden als UTC gespeichert und als UTC (Kind = Utc) gelesen.
    /// SQLite kennt keine Zeitzonen, ohne das käme Kind = Unspecified zurück.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<DateTime>().HaveConversion<UtcKonverter>();
        c.Properties<DateTime?>().HaveConversion<UtcKonverter>();
    }

    private sealed class UtcKonverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // Soft Delete: gelöschte Datensätze standardmäßig ausblenden.
        // Für Sync/Wiederherstellen: .IgnoreQueryFilters() verwenden.
        foreach (var entityType in b.Model.GetEntityTypes())
        {
            if (typeof(SyncEntity).IsAssignableFrom(entityType.ClrType))
            {
                var p = Expression.Parameter(entityType.ClrType, "e");
                var filter = Expression.Lambda(
                    Expression.Not(Expression.Property(p, nameof(SyncEntity.Geloescht))), p);
                b.Entity(entityType.ClrType).HasQueryFilter(filter);
                b.Entity(entityType.ClrType).Property(nameof(SyncEntity.Version)).IsConcurrencyToken();
            }
        }

        b.Entity<Benutzer>().HasIndex(x => x.NormalizedUserName).IsUnique();
        b.Entity<OrgMitgliedschaft>().HasIndex(x => new { x.BenutzerId, x.OrganisationId });
        b.Entity<TeamMitglied>().HasIndex(x => new { x.TeamId, x.BenutzerId });
        b.Entity<Einladung>().HasIndex(x => x.Token).IsUnique();
        b.Entity<Runde>().HasIndex(x => new { x.SessionFahrzeugId, x.Nummer });
        b.Entity<Folgen>().HasIndex(x => new { x.FolgerId, x.GefolgtId });

        b.Entity<Session>().Property(x => x.LuftTemperatur).HasPrecision(5, 1);
        b.Entity<Session>().Property(x => x.AsphaltTemperatur).HasPrecision(5, 1);

        // Keine Kaskaden über Benutzer, damit Identity-Löschungen nichts mitreißen.
        b.Entity<Stint>().HasOne(x => x.Fahrer).WithMany().HasForeignKey(x => x.FahrerBenutzerId)
            .OnDelete(DeleteBehavior.SetNull);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StempleSyncFelder();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        StempleSyncFelder();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    /// <summary>Setzt Version/GeaendertAm und wandelt Löschen in Soft Delete um.</summary>
    private void StempleSyncFelder()
    {
        var jetzt = DateTime.UtcNow;
        foreach (var e in ChangeTracker.Entries<SyncEntity>())
        {
            switch (e.State)
            {
                case EntityState.Added:
                    e.Entity.Version = 1;
                    e.Entity.GeaendertAm = jetzt;
                    break;
                case EntityState.Modified:
                    e.Entity.Version++;
                    e.Entity.GeaendertAm = jetzt;
                    break;
                case EntityState.Deleted:
                    e.State = EntityState.Modified;
                    e.Entity.Geloescht = true;
                    e.Entity.Version++;
                    e.Entity.GeaendertAm = jetzt;
                    break;
            }
        }
    }
}
