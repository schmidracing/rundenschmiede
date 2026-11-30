using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Data;
using Rundenschmiede.Api.Domain;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default")));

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

// Datenbank-Migrationen und Startdaten beim Start (nicht in Tests, die nutzen EnsureCreated)
if (!app.Environment.IsEnvironment("Testing"))
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();
    }
    await StartDaten.AusfuehrenAsync(app.Services, app.Configuration, app.Environment);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseWebAssemblyDebugging();
}

app.UseHttpsRedirection();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
// Unbekannte API-Routen: 404 statt index.html
app.Map("/api/{**rest}", (HttpContext ctx) => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

/// <summary>Für WebApplicationFactory in den Tests.</summary>
public partial class Program;
