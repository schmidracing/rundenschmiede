using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using Rundenschmiede.Client;
using Rundenschmiede.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Gemeinsamer HttpClient (gleiche Domain, Cookie geht automatisch mit). 401 führt global zum Login.
builder.Services.AddScoped(sp => new HttpClient(
    new NichtAngemeldetHandler(sp, sp.GetRequiredService<NavigationManager>()) { InnerHandler = new HttpClientHandler() })
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
});

// Login und Rechte
builder.Services.AddAuthorizationCore(o =>
    o.AddPolicy(AuthZustand.PlattformAdminRichtlinie, p => p.RequireClaim(AuthZustand.PlattformAdminClaim, "true")));
builder.Services.AddScoped<AktuellerBenutzer>();
builder.Services.AddScoped<AuthZustand>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<AuthZustand>());

// API-Dienste
builder.Services.AddScoped<AuthApi>();
builder.Services.AddScoped<AdminApi>();
builder.Services.AddScoped<OrganisationApi>();
builder.Services.AddScoped<StammdatenApi>();
builder.Services.AddScoped<RenndatenApi>();
builder.Services.AddScoped<AuswertungApi>();
builder.Services.AddScoped<Zwischenablage>();

// Zustand der Oberfläche
builder.Services.AddScoped<LokalerSpeicher>();
builder.Services.AddScoped<OrgAuswahl>();
builder.Services.AddScoped<Darstellung>();

builder.Services.AddMudServices();

await builder.Build().RunAsync();
