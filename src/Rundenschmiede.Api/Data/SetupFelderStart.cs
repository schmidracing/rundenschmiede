using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Setup;

namespace Rundenschmiede.Api.Data;

/// <summary>
/// Legt die Startvorlage der Setup-Felder (<see cref="SetupStartvorlage"/>) für einen Besitzer an, wenn er für den
/// Fahrzeugtyp noch nie Felder hatte. Besitzer: Organisation oder (privates Logbuch, Teil 5A) Benutzer.
/// </summary>
public static class SetupFelderStart
{
    // Serialisiert das Prüfen + Anlegen innerhalb des Prozesses, damit gleichzeitige Anfragen
    // (z. B. Client lädt zwei Ansichten parallel) die Vorlage nicht doppelt anlegen.
    private static readonly SemaphoreSlim Sperre = new(1, 1);

    /// <summary>
    /// Idempotent: legt nichts an, wenn es für Besitzer und Typ schon Felder gibt, auch gelöschte
    /// (wer alle Felder gelöscht hat, bekommt die Vorlage nicht zurück). Speichert sofort.
    /// </summary>
    /// <returns>true, wenn die Startvorlage jetzt angelegt wurde.</returns>
    public static async Task<bool> SicherstellenAsync(AppDbContext db, FahrzeugTyp typ, Guid? organisationId, Guid? benutzerId,
        CancellationToken ct = default)
    {
        if (!SetupStartvorlage.HatSetup(typ)) return false;
        if ((organisationId is null) == (benutzerId is null))
            throw new ArgumentException("Genau einer von organisationId und benutzerId muss gesetzt sein.");

        // Schneller Weg ohne Sperre: Felder gibt es schon
        if (await HatFelderAsync(db, typ, organisationId, benutzerId, ct)) return false;

        await Sperre.WaitAsync(ct);
        try
        {
            if (await HatFelderAsync(db, typ, organisationId, benutzerId, ct)) return false;
            var reihenfolge = 0;
            foreach (var f in SetupStartvorlage.Fuer(typ))
            {
                reihenfolge += SetupStartvorlage.ReihenfolgeSchritt;
                db.SetupFelder.Add(new SetupFeld
                {
                    OrganisationId = organisationId,
                    BenutzerId = benutzerId,
                    Fahrzeugtyp = typ,
                    Name = f.Name,
                    Einheit = f.Einheit,
                    Gruppe = f.Gruppe,
                    Reihenfolge = reihenfolge,
                });
            }
            await db.SaveChangesAsync(ct);
            return true;
        }
        finally
        {
            Sperre.Release();
        }
    }

    private static Task<bool> HatFelderAsync(AppDbContext db, FahrzeugTyp typ, Guid? organisationId, Guid? benutzerId,
        CancellationToken ct) =>
        db.SetupFelder.IgnoreQueryFilters().AnyAsync(f => f.Fahrzeugtyp == typ
            && (organisationId == null ? f.BenutzerId == benutzerId && f.OrganisationId == null
                                       : f.OrganisationId == organisationId), ct);
}
