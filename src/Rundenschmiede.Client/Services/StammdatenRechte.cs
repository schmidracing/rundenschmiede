using Rundenschmiede.Shared;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Rechte für Stammdaten in der Oberfläche (nur zum Ein-/Ausblenden von Knöpfen, die API prüft selbst).
/// Spiegelt den Vertrag in Shared/Dtos/StammdatenDtos.cs. Die Teamrollen in <see cref="AktuellerBenutzer"/>
/// enthalten nur heute gültige Rollen.
/// </summary>
public static class StammdatenRechte
{
    /// <summary>Fahrzeuge anlegen, ändern, löschen und Setup-Felder verwalten: nur Org-Admin.</summary>
    public static bool DarfFahrzeugeVerwalten(this AktuellerBenutzer benutzer, Guid orgId) =>
        benutzer.IstOrgAdmin(orgId);

    /// <summary>Leihkart anlegen: Org-Admin oder aktiver Teamleiter eines Teams der Organisation.</summary>
    public static bool DarfLeihkartAnlegen(this AktuellerBenutzer benutzer, Guid orgId) =>
        benutzer.IstOrgAdmin(orgId) || benutzer.RollenIn(orgId).Any(r => r.Rolle == TeamRolle.Teamleiter);

    /// <summary>Setup-Vorlagen bearbeiten: Org-Admin oder aktiver Teamleiter/Mechaniker eines Teams der Organisation.</summary>
    public static bool DarfSetupVorlagenBearbeiten(this AktuellerBenutzer benutzer, Guid orgId) =>
        benutzer.IstOrgAdmin(orgId)
        || benutzer.RollenIn(orgId).Any(r => r.Rolle is TeamRolle.Teamleiter or TeamRolle.Mechaniker);

    /// <summary>Fahrzeugtypen, die der Benutzer anlegen darf (leer = keine).</summary>
    public static IReadOnlyList<FahrzeugTyp> AnlegbareTypen(this AktuellerBenutzer benutzer, Guid orgId) =>
        benutzer.DarfFahrzeugeVerwalten(orgId) ? [FahrzeugTyp.Leihkart, FahrzeugTyp.EigenesKart, FahrzeugTyp.Auto]
        : benutzer.DarfLeihkartAnlegen(orgId) ? [FahrzeugTyp.Leihkart]
        : [];
}
