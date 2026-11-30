using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Betrieb;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;

var builder = WebApplication.CreateBuilder(args);
// Server-Einstellungen (sichere Cookies, HSTS) überall außer beim Entwickeln und in den Tests
var istServer = !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing");

// ---- Datenbank ----
// Datenbank:Anbieter wählt die Datenbank (derzeit nur Sqlite). Hier wird später PostgreSQL (Linux) oder
// SQL Server (Windows) eingehängt, siehe docs/VEROEFFENTLICHEN.md, Abschnitt „Datenbank wechseln“.
// Dafür braucht es ein eigenes NuGet-Paket und eigene Migrationen pro Anbieter.
var dbAnbieter = Datenbank.Anbieter(builder.Configuration);
var dbVerbindung = builder.Configuration.GetConnectionString("Default");
switch (dbAnbieter.ToLowerInvariant())
{
    case "sqlite":
        var sqlite = Datenbank.SqliteVerbindung(dbVerbindung, builder.Environment.ContentRootPath);
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(sqlite));
        break;
    // case "postgresql": builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(dbVerbindung)); break;
    // case "sqlserver":  builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(dbVerbindung)); break;
    default:
        throw new InvalidOperationException(
            $"Datenbank:Anbieter „{dbAnbieter}“ wird nicht unterstützt. Derzeit möglich: {Datenbank.Sqlite}.");
}

// ---- Data Protection ----
// Schlüssel für Login-Cookies, Einladungs- und Passwort-Links. Ohne festen Speicherort wären nach jedem
// Neustart alle Logins und offenen Links ungültig. Der Ordner gehört ins Backup.
if (!builder.Environment.IsEnvironment("Testing"))
{
    var verzeichnis = builder.Configuration["DataProtection:Verzeichnis"];
    var schluessel = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath,
        string.IsNullOrWhiteSpace(verzeichnis) ? Path.Combine("daten", "schluessel") : verzeichnis));
    Directory.CreateDirectory(schluessel);
    builder.Services.AddDataProtection()
        .SetApplicationName("Rundenschmiede")
        .PersistKeysToFileSystem(new DirectoryInfo(schluessel));
}

// ---- Reverse Proxy (Caddy, nginx, IIS) ----
// Übernimmt die echte Client-IP (X-Forwarded-For) und das Schema https (X-Forwarded-Proto), damit
// HTTPS-Umleitung, sichere Cookies und das Rate-Limit pro IP stimmen. Standardmäßig wird nur einem Proxy
// auf demselben Rechner (127.0.0.1/::1) vertraut. Läuft der Proxy woanders:
// ForwardedHeaders:BekannteProxies (IP-Adressen) bzw. ForwardedHeaders:BekannteNetze (z. B. 10.0.0.0/8).
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var ip in builder.Configuration.GetSection("ForwardedHeaders:BekannteProxies").Get<string[]>() ?? [])
        o.KnownProxies.Add(IPAddress.Parse(ip));
    foreach (var netz in builder.Configuration.GetSection("ForwardedHeaders:BekannteNetze").Get<string[]>() ?? [])
        o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(netz));
});
var forwardedHeadersAktiv = builder.Configuration.GetValue("ForwardedHeaders:Aktiv", true);

// Login: ASP.NET Core Identity mit Cookie (Client und API laufen auf derselben Domain).
// Konten gibt es nur per Einladung (EinladungenController), daher kein MapIdentityApi.
builder.Services
    .AddIdentity<Benutzer, IdentityRole<Guid>>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequiredLength = 8;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<DeutscheIdentityFehler>();

// Gültigkeit der Passwort-Zurücksetzen-Links (Org-Admin gibt sie manuell weiter)
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromDays(3));

builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "rundenschmiede.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    // Auf dem Server nur über HTTPS (hinter dem Proxy über X-Forwarded-Proto erkannt)
    o.Cookie.SecurePolicy = istServer ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromDays(30);
    o.SlidingExpiration = true;
    // API: 401/403 statt Redirect auf eine Login-Seite
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
});

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.TryAddSingleton(TimeProvider.System);
// Zentraler Berechtigungsdienst für den eingeloggten Benutzer (pro Anfrage)
builder.Services.AddScoped(Berechtigungen.AusAnfrage);
builder.Services.AddScoped<Rundenschmiede.Api.Renndaten.RenndatenDienst>();
builder.Services.AddScoped<Rundenschmiede.Api.Auswertung.AuswertungDienst>();

// /api/health und Rate-Limit für Login, Einladung annehmen, Passwort zurücksetzen (RateLimit:Aktiv, RateLimit:ProMinute)
builder.Services.AddHealthChecks().AddCheck<DatenbankHealthCheck>("datenbank");
builder.Services.AddAnmeldeLimit();

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
// Deutsche Titel für automatische Fehlerantworten (z. B. NotFound(), Validierung)
builder.Services.Configure<ApiBehaviorOptions>(o =>
{
    o.ClientErrorMapping[400] = new() { Title = "Ungültige Anfrage." };
    o.ClientErrorMapping[401] = new() { Title = "Nicht angemeldet." };
    o.ClientErrorMapping[403] = new() { Title = "Dafür fehlen dir die Rechte." };
    o.ClientErrorMapping[404] = new() { Title = "Nicht gefunden." };
    o.ClientErrorMapping[409] = new() { Title = "Konflikt." };
});
builder.Services.AddOpenApi();

var app = builder.Build();

// Muss als Erstes laufen, damit HTTPS-Erkennung, Cookies und Rate-Limit die echten Werte sehen
if (forwardedHeadersAktiv) app.UseForwardedHeaders();

// Datenbank-Ordner, Migrationen, WAL und Startdaten beim Start (nicht in Tests, die nutzen EnsureCreated)
if (!app.Environment.IsEnvironment("Testing"))
{
    Datenbank.Vorbereiten(app.Services);
    await StartDaten.AusfuehrenAsync(app.Services, app.Configuration, app.Environment);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseWebAssemblyDebugging();
}
if (istServer) app.UseHsts();

app.UseHttpsRedirection();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Für Monitoring und Proxy: 200 „Healthy“, wenn die Datenbank erreichbar ist, sonst 503 „Unhealthy“
app.MapHealthChecks("/api/health").AllowAnonymous();
app.MapControllers();
// Unbekannte API-Routen: 404 statt index.html
app.Map("/api/{**rest}", (HttpContext ctx) => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

/// <summary>Für WebApplicationFactory in den Tests.</summary>
public partial class Program;
