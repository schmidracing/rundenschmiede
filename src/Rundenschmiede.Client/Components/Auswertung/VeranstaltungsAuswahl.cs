using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Components.Auswertung;

/// <summary>Gewählte Veranstaltung und optional Session (null = ganze Veranstaltung).</summary>
public sealed record VeranstaltungsAuswahl(VeranstaltungListeDto Veranstaltung, SessionKurzDto? Session)
{
    public Guid VeranstaltungId => Veranstaltung.Id;
    public Guid? SessionId => Session?.Id;
}
