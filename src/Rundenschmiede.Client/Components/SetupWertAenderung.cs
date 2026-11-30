namespace Rundenschmiede.Client.Components;

/// <summary>Ein im <see cref="SetupWerteEditor"/> geänderter Wert.</summary>
/// <param name="FeldId">Setup-Feld.</param>
/// <param name="Wert">Neuer Wert, null = Feld geleert.</param>
public sealed record SetupWertAenderung(Guid FeldId, string? Wert);
