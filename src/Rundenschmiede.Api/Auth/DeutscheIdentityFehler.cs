using Microsoft.AspNetCore.Identity;

namespace Rundenschmiede.Api.Auth;

/// <summary>Deutsche Fehlermeldungen für ASP.NET Core Identity (Benutzername, Passwort, E-Mail, Token).</summary>
public class DeutscheIdentityFehler : IdentityErrorDescriber
{
    private static IdentityError F(string code, string text) => new() { Code = code, Description = text };

    public override IdentityError DefaultError() => F(nameof(DefaultError), "Ein unbekannter Fehler ist aufgetreten.");
    public override IdentityError ConcurrencyFailure() => F(nameof(ConcurrencyFailure), "Das Konto wurde gleichzeitig geändert. Bitte erneut versuchen.");
    public override IdentityError PasswordMismatch() => F(nameof(PasswordMismatch), "Das Passwort ist falsch.");
    public override IdentityError InvalidToken() => F(nameof(InvalidToken), "Der Link ist ungültig oder abgelaufen.");
    public override IdentityError LoginAlreadyAssociated() => F(nameof(LoginAlreadyAssociated), "Dieser Login ist bereits einem Konto zugeordnet.");
    public override IdentityError InvalidUserName(string? userName) => F(nameof(InvalidUserName), $"Der Benutzername „{userName}“ ist ungültig. Erlaubt sind Buchstaben ohne Umlaute, Ziffern und - . _");
    public override IdentityError InvalidEmail(string? email) => F(nameof(InvalidEmail), $"Die E-Mail-Adresse „{email}“ ist ungültig.");
    public override IdentityError DuplicateUserName(string userName) => F(nameof(DuplicateUserName), $"Der Benutzername „{userName}“ ist bereits vergeben.");
    public override IdentityError DuplicateEmail(string email) => F(nameof(DuplicateEmail), $"Die E-Mail-Adresse „{email}“ wird bereits verwendet.");
    public override IdentityError InvalidRoleName(string? role) => F(nameof(InvalidRoleName), $"Der Rollenname „{role}“ ist ungültig.");
    public override IdentityError DuplicateRoleName(string role) => F(nameof(DuplicateRoleName), $"Die Rolle „{role}“ gibt es bereits.");
    public override IdentityError UserAlreadyHasPassword() => F(nameof(UserAlreadyHasPassword), "Das Konto hat bereits ein Passwort.");
    public override IdentityError UserLockoutNotEnabled() => F(nameof(UserLockoutNotEnabled), "Sperren ist für dieses Konto nicht aktiviert.");
    public override IdentityError UserAlreadyInRole(string role) => F(nameof(UserAlreadyInRole), $"Das Konto hat bereits die Rolle „{role}“.");
    public override IdentityError UserNotInRole(string role) => F(nameof(UserNotInRole), $"Das Konto hat die Rolle „{role}“ nicht.");
    public override IdentityError PasswordTooShort(int length) => F(nameof(PasswordTooShort), $"Das Passwort ist zu kurz, es braucht mindestens {length} Zeichen.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => F(nameof(PasswordRequiresUniqueChars), $"Das Passwort braucht mindestens {uniqueChars} verschiedene Zeichen.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => F(nameof(PasswordRequiresNonAlphanumeric), "Das Passwort braucht mindestens ein Sonderzeichen.");
    public override IdentityError PasswordRequiresDigit() => F(nameof(PasswordRequiresDigit), "Das Passwort braucht mindestens eine Ziffer.");
    public override IdentityError PasswordRequiresLower() => F(nameof(PasswordRequiresLower), "Das Passwort braucht mindestens einen Kleinbuchstaben.");
    public override IdentityError PasswordRequiresUpper() => F(nameof(PasswordRequiresUpper), "Das Passwort braucht mindestens einen Großbuchstaben.");
    public override IdentityError RecoveryCodeRedemptionFailed() => F(nameof(RecoveryCodeRedemptionFailed), "Der Wiederherstellungscode ist ungültig.");
}
