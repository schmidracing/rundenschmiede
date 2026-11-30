using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Services;

/// <summary>
/// Die oben in der AppBar gewählte Organisation. Seiten mit Organisationsdaten nutzen
/// <see cref="AktuelleId"/> für <c>/api/organisationen/{orgId}/...</c> und laden bei
/// <see cref="Geaendert"/> neu. Die letzte Auswahl wird pro Benutzer im localStorage gemerkt.
/// </summary>
/// <example>
/// <code>
/// protected override async Task OnInitializedAsync()
/// {
///     OrgAuswahl.Geaendert += BeiOrgWechsel;
///     await OrgAuswahl.BereitAsync();
///     await LadenAsync();
/// }
/// private async void BeiOrgWechsel() { await LadenAsync(); await InvokeAsync(StateHasChanged); }
/// public void Dispose() => OrgAuswahl.Geaendert -= BeiOrgWechsel;
/// </code>
/// </example>
public sealed class OrgAuswahl
{
    private readonly AktuellerBenutzer _benutzer;
    private readonly LokalerSpeicher _speicher;
    private Task _abgleich = Task.CompletedTask;

    public OrgAuswahl(AktuellerBenutzer benutzer, LokalerSpeicher speicher)
    {
        _benutzer = benutzer;
        _speicher = speicher;
        _benutzer.Geaendert += () => _abgleich = AbgleichenAsync();
        if (_benutzer.IstAngemeldet)
            _abgleich = AbgleichenAsync();
    }

    /// <summary>Gewählte Organisation oder null (nicht angemeldet oder in keiner Organisation).</summary>
    public OrgKurzDto? Aktuelle { get; private set; }

    public Guid? AktuelleId => Aktuelle?.Id;

    /// <summary>Org-Admin der gewählten Organisation.</summary>
    public bool IstOrgAdmin => Aktuelle?.IstOrgAdmin ?? false;

    public IReadOnlyList<OrgKurzDto> Organisationen => _benutzer.Organisationen;

    /// <summary>Mehr als eine Organisation: dann wird das Auswahl-Menü angezeigt.</summary>
    public bool HatMehrere => Organisationen.Count > 1;

    /// <summary>Wird nach jedem Wechsel der Organisation ausgelöst.</summary>
    public event Action? Geaendert;

    /// <summary>Wartet, bis die gespeicherte Auswahl wiederhergestellt ist.</summary>
    public Task BereitAsync() => _abgleich;

    public async Task WaehlenAsync(Guid organisationId)
    {
        var org = Organisationen.FirstOrDefault(o => o.Id == organisationId);
        if (org is null || org.Id == Aktuelle?.Id)
            return;

        Aktuelle = org;
        Geaendert?.Invoke();
        if (_benutzer.Daten is { } daten)
            await _speicher.SchreibenAsync(Schluessel(daten.Id), org.Id.ToString());
    }

    private async Task AbgleichenAsync()
    {
        var daten = _benutzer.Daten;
        OrgKurzDto? neu = null;

        if (daten is not null && daten.Organisationen.Count > 0)
        {
            // Bisherige Auswahl behalten, wenn noch gültig (Daten aber neu übernehmen, z. B. IstOrgAdmin)
            neu = daten.Organisationen.FirstOrDefault(o => o.Id == Aktuelle?.Id);
            if (neu is null)
            {
                var gespeichert = await _speicher.LesenAsync(Schluessel(daten.Id));
                neu = Guid.TryParse(gespeichert, out var id)
                    ? daten.Organisationen.FirstOrDefault(o => o.Id == id)
                    : null;
                neu ??= daten.Organisationen.OrderBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).First();
            }
        }

        if (neu == Aktuelle)
            return;
        Aktuelle = neu;
        Geaendert?.Invoke();
    }

    private static string Schluessel(Guid benutzerId) => $"organisation.{benutzerId}";
}
