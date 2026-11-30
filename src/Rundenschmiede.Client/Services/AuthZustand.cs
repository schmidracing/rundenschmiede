using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Login-Zustand des Clients. Fragt beim ersten Bedarf <c>/api/auth/ich</c> ab.
/// Claims: Id (NameIdentifier), Benutzername (Name), E-Mail, Plattform-Admin.
/// Organisationen und Rollen stehen im Dienst <see cref="AktuellerBenutzer"/>.
/// </summary>
public sealed class AuthZustand(AuthApi authApi, AktuellerBenutzer aktuellerBenutzer) : AuthenticationStateProvider
{
    public const string PlattformAdminClaim = "rundenschmiede:plattform-admin";
    public const string PlattformAdminRichtlinie = "PlattformAdmin";

    private static readonly AuthenticationState Anonym = new(new ClaimsPrincipal(new ClaimsIdentity()));

    private Task<AuthenticationState>? _zustand;

    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        _zustand ??= LadenAsync();

    /// <summary>Nach erfolgreichem Login oder Annehmen einer Einladung aufrufen.</summary>
    public void Angemeldet(AktuellerBenutzerDto benutzer) => Setzen(benutzer);

    /// <summary>Nach dem Abmelden oder wenn die API 401 meldet.</summary>
    public void Abgemeldet()
    {
        if (_zustand is { IsCompletedSuccessfully: true } && _zustand.Result.User.Identity?.IsAuthenticated != true)
            return; // schon abgemeldet
        Setzen(null);
    }

    /// <summary>Benutzer neu von der API laden (z. B. nachdem sich Rollen geändert haben).</summary>
    public async Task NeuLadenAsync()
    {
        var benutzer = await authApi.IchAsync();
        Setzen(benutzer);
    }

    private async Task<AuthenticationState> LadenAsync()
    {
        var benutzer = await authApi.IchAsync();
        aktuellerBenutzer.Setzen(benutzer);
        return ZustandAus(benutzer);
    }

    private void Setzen(AktuellerBenutzerDto? benutzer)
    {
        aktuellerBenutzer.Setzen(benutzer);
        _zustand = Task.FromResult(ZustandAus(benutzer));
        NotifyAuthenticationStateChanged(_zustand);
    }

    private static AuthenticationState ZustandAus(AktuellerBenutzerDto? benutzer)
    {
        if (benutzer is null)
            return Anonym;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, benutzer.Id.ToString()),
            new(ClaimTypes.Name, benutzer.Benutzername),
            new(ClaimTypes.Email, benutzer.Email),
        };
        if (benutzer.IstPlattformAdmin)
            claims.Add(new Claim(PlattformAdminClaim, "true"));

        return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookie")));
    }
}
