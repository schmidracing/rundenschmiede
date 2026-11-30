using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Betrieb;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>Login, Logout, aktueller Benutzer, Passwort zurücksetzen. Vertrag: Shared/Dtos/AuthDtos.cs.</summary>
[Route("api/auth")]
public class AuthController(
    SignInManager<Benutzer> signIn,
    UserManager<Benutzer> users,
    AppDbContext db,
    Berechtigungen rechte) : ApiControllerBasis
{
    [HttpPost("login")]
    [EnableRateLimiting(AnmeldeLimit.Richtlinie)]
    [AllowAnonymous]
    public async Task<ActionResult<AktuellerBenutzerDto>> Login(LoginAnfrage anfrage)
    {
        const string falsch = "E-Mail oder Passwort ist falsch.";
        var user = string.IsNullOrWhiteSpace(anfrage.Email) ? null : await users.FindByEmailAsync(anfrage.Email.Trim());
        if (user is null) return Fehler(StatusCodes.Status401Unauthorized, falsch);

        var ergebnis = await signIn.PasswordSignInAsync(user, anfrage.Passwort ?? "", isPersistent: true, lockoutOnFailure: true);
        if (ergebnis.IsLockedOut)
            return Fehler(StatusCodes.Status401Unauthorized, "Zu viele Fehlversuche. Das Konto ist für einige Minuten gesperrt.");
        if (!ergebnis.Succeeded) return Fehler(StatusCodes.Status401Unauthorized, falsch);

        return (await BenutzerInfo.LadenAsync(db, user.Id, rechte.Heute))!;
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpGet("ich")]
    [Authorize]
    public async Task<ActionResult<AktuellerBenutzerDto>> Ich()
    {
        var dto = rechte.BenutzerId is { } id ? await BenutzerInfo.LadenAsync(db, id, rechte.Heute) : null;
        if (dto is null) return Fehler(StatusCodes.Status401Unauthorized, "Nicht angemeldet.");
        return dto;
    }

    /// <summary>Neues Passwort mit dem Link vom Org-Admin setzen (anonym).</summary>
    [HttpPost("passwort-zuruecksetzen")]
    [EnableRateLimiting(AnmeldeLimit.Richtlinie)]
    [AllowAnonymous]
    public async Task<IActionResult> PasswortZuruecksetzen(PasswortZuruecksetzenAnfrage anfrage)
    {
        const string ungueltig = "Der Link ist ungültig oder abgelaufen.";
        if (string.IsNullOrWhiteSpace(anfrage.Email) || string.IsNullOrWhiteSpace(anfrage.Token))
            return Ungueltig(ungueltig);
        var user = await users.FindByEmailAsync(anfrage.Email.Trim());
        if (user is null) return Ungueltig(ungueltig);

        var ergebnis = await users.ResetPasswordAsync(user, anfrage.Token, anfrage.NeuesPasswort ?? "");
        if (!ergebnis.Succeeded) return IdentityFehler(ergebnis);

        // Gesperrtes Konto nach Fehlversuchen wieder freigeben
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        return NoContent();
    }

    /// <summary>Eigenes Passwort ändern. Dieses Gerät bleibt angemeldet.</summary>
    [HttpPost("passwort-aendern")]
    [EnableRateLimiting(AnmeldeLimit.Richtlinie)]
    [Authorize]
    public async Task<IActionResult> PasswortAendern(PasswortAendernAnfrage anfrage)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Fehler(StatusCodes.Status401Unauthorized, "Nicht angemeldet.");
        if (string.IsNullOrEmpty(anfrage.AltesPasswort)) return Ungueltig("Bitte das bisherige Passwort eingeben.");

        var ergebnis = await users.ChangePasswordAsync(user, anfrage.AltesPasswort, anfrage.NeuesPasswort ?? "");
        if (ergebnis.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
            return Ungueltig("Das bisherige Passwort ist falsch.");
        if (!ergebnis.Succeeded) return IdentityFehler(ergebnis);

        // Der Security-Stamp ist neu: Cookie für dieses Gerät erneuern
        await signIn.RefreshSignInAsync(user);
        return NoContent();
    }
}
