using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rundenschmiede.Api.Auth;

namespace Rundenschmiede.Api.Controllers;

/// <summary>
/// Basis für Controller unter /api/organisationen/{orgId}/*. Prüft den Zugriff über den Berechtigungsdienst:
/// kein Mitglied (fremd, gesperrt) = 404, Mitglied ohne Org-Admin beim Bearbeiten = 403.
/// </summary>
[Authorize]
public abstract class OrgControllerBasis(Berechtigungen rechte) : ApiControllerBasis
{
    protected Berechtigungen Rechte { get; } = rechte;

    /// <summary>Id des eingeloggten Benutzers (Controller haben [Authorize]).</summary>
    protected Guid Ich => Rechte.BenutzerId!.Value;

    /// <summary>null = Zugriff erlaubt, sonst die Fehlerantwort (404 oder 403).</summary>
    protected async Task<ActionResult?> OrgZugriffAsync(Guid orgId, bool bearbeiten)
    {
        if (!await Rechte.IstMitgliedAsync(orgId)) return NichtGefunden("Organisation nicht gefunden.");
        if (bearbeiten && !await Rechte.IstOrgAdminAsync(orgId)) return Verboten("Das dürfen nur Org-Admins.");
        return null;
    }
}
