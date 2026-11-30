using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Basis für API-Controller: deutsche Fehler als ProblemDetails.</summary>
[ApiController]
public abstract class ApiControllerBasis : ControllerBase
{
    /// <summary>ProblemDetails mit deutscher Meldung (steht in Title und Detail).</summary>
    protected ObjectResult Fehler(int status, string meldung) =>
        Problem(title: meldung, detail: meldung, statusCode: status);

    protected ObjectResult Ungueltig(string meldung) => Fehler(StatusCodes.Status400BadRequest, meldung);
    protected ObjectResult NichtGefunden(string meldung = "Nicht gefunden.") => Fehler(StatusCodes.Status404NotFound, meldung);
    protected ObjectResult Verboten(string meldung = "Dafür fehlen dir die Rechte.") => Fehler(StatusCodes.Status403Forbidden, meldung);
    protected ObjectResult Konflikt(string meldung) => Fehler(StatusCodes.Status409Conflict, meldung);

    /// <summary>Fehler von Identity (z. B. Passwort zu schwach) als 400 mit allen Meldungen.</summary>
    protected ObjectResult IdentityFehler(IdentityResult ergebnis) =>
        Ungueltig(string.Join(" ", ergebnis.Errors.Select(e => e.Description)));
}
