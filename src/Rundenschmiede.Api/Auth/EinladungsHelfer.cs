using System.Buffers.Text;
using System.Net.Mail;
using System.Security.Cryptography;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Auth;

/// <summary>Gemeinsame Logik für Einladungen (Plattform-Admin und Org-Admin).</summary>
public static class EinladungsHelfer
{
    /// <summary>Gültigkeit einer Einladung.</summary>
    public static readonly TimeSpan Gueltigkeit = TimeSpan.FromDays(14);

    /// <summary>Kryptografisch zufälliges, URL-sicheres Token (32 Byte, Base64Url, 43 Zeichen).</summary>
    public static string NeuesToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    /// <summary>Relativer Link, den der Client unter /einladung/{token} öffnet.</summary>
    public static string Link(string token) => $"/einladung/{token}";

    public static Einladung Erzeugen(Guid organisationId, string email, bool istOrgAdmin, Guid? teamId,
        TeamRolle? rolle, Guid eingeladenVonId, DateTime jetztUtc) => new()
    {
        OrganisationId = organisationId,
        Email = email.Trim(),
        IstOrgAdmin = istOrgAdmin,
        TeamId = teamId,
        Rolle = rolle,
        Token = NeuesToken(),
        Ablauf = jetztUtc + Gueltigkeit,
        EingeladenVonId = eingeladenVonId,
    };

    public static EinladungStatus Status(Einladung e, DateTime jetztUtc) =>
        e.AngenommenAm is not null ? EinladungStatus.Angenommen
        : e.Ablauf <= jetztUtc ? EinladungStatus.Abgelaufen
        : EinladungStatus.Offen;

    /// <summary>Einfache Prüfung der E-Mail-Adresse (Format name@domain).</summary>
    public static bool IstGueltigeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var e = email.Trim();
        return MailAddress.TryCreate(e, out var adresse) && adresse.Address == e && e.Contains('@');
    }
}
