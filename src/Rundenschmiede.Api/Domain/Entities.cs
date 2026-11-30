using Microsoft.AspNetCore.Identity;
using Rundenschmiede.Shared;

namespace Rundenschmiede.Api.Domain;

/// <summary>
/// Basis für alle Tabellen, die (später offline) synchronisiert werden.
/// Version und GeaendertAm setzt der AppDbContext automatisch beim Speichern.
/// Löschen = nur Geloescht = true (Soft Delete, macht ebenfalls der DbContext).
/// Ids sind Guids, damit der Client offline neue Datensätze anlegen kann.
/// </summary>
public abstract class SyncEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public long Version { get; set; }
    public DateTime GeaendertAm { get; set; }
    public bool Geloescht { get; set; }
}

/// <summary>Konto. UserName = eindeutiger Benutzername, Email = Login.</summary>
public class Benutzer : IdentityUser<Guid>
{
    public bool ProfilOeffentlich { get; set; }
    public bool IstPlattformAdmin { get; set; }
}

public class Organisation : SyncEntity
{
    public required string Name { get; set; }
    public bool Gesperrt { get; set; }
}

public class OrgMitgliedschaft : SyncEntity
{
    public Guid BenutzerId { get; set; }
    public Benutzer? Benutzer { get; set; }
    public Guid OrganisationId { get; set; }
    public Organisation? Organisation { get; set; }
    public bool IstOrgAdmin { get; set; }
}

public class Team : SyncEntity
{
    public Guid OrganisationId { get; set; }
    public Organisation? Organisation { get; set; }
    public required string Name { get; set; }
    /// <summary>Hex-Farbe, z. B. "#E53935".</summary>
    public string? Farbe { get; set; }
}

public class TeamMitglied : SyncEntity
{
    public Guid TeamId { get; set; }
    public Team? Team { get; set; }
    public Guid BenutzerId { get; set; }
    public Benutzer? Benutzer { get; set; }
    public TeamRolle Rolle { get; set; }
    public DateOnly Von { get; set; }
    public DateOnly? Bis { get; set; }
}

/// <summary>Besitzer: entweder OrganisationId (Team-Fahrzeug) oder BenutzerId (privates Logbuch).</summary>
public class Fahrzeug : SyncEntity
{
    public Guid? OrganisationId { get; set; }
    public Guid? BenutzerId { get; set; }
    public FahrzeugTyp Typ { get; set; }
    /// <summary>Leihkart: z. B. "Kart 12"; sonst frei gewählter Name.</summary>
    public string Name { get; set; } = "";
    /// <summary>z. B. "Rotax Max Junior" (EigenesKart/Auto).</summary>
    public string? Klasse { get; set; }
    /// <summary>Leihkart: Bahn.</summary>
    public Guid? StreckeId { get; set; }
    public Strecke? Strecke { get; set; }
    public string? Kartnummer { get; set; }
    /// <summary>EigenesKart.</summary>
    public string? Chassis { get; set; }
    /// <summary>Auto.</summary>
    public string? Modell { get; set; }
}

/// <summary>Erweiterbare Setup-Felder pro Fahrzeugtyp. Besitzer: Organisation oder Benutzer.</summary>
public class SetupFeld : SyncEntity
{
    public Guid? OrganisationId { get; set; }
    public Guid? BenutzerId { get; set; }
    public FahrzeugTyp Fahrzeugtyp { get; set; }
    public required string Name { get; set; }
    public string? Einheit { get; set; }
    /// <summary>Gruppe zur Anzeige, z. B. "Reifen", "Fahrwerk".</summary>
    public string? Gruppe { get; set; }
    public int Reihenfolge { get; set; }
}

public class SetupVorlage : SyncEntity
{
    public Guid FahrzeugId { get; set; }
    public Fahrzeug? Fahrzeug { get; set; }
    public required string Name { get; set; }
    public List<SetupVorlageWert> Werte { get; set; } = [];
}

public class SetupVorlageWert : SyncEntity
{
    public Guid SetupVorlageId { get; set; }
    public Guid SetupFeldId { get; set; }
    public SetupFeld? SetupFeld { get; set; }
    public string? Wert { get; set; }
}

public class Strecke : SyncEntity
{
    public required string Name { get; set; }
    public string? Ort { get; set; }
    public string? Variante { get; set; }
    public int? LaengeMeter { get; set; }
    public bool Offiziell { get; set; }
    public Guid? ErstelltVonId { get; set; }
    /// <summary>Private Strecke wurde als offiziell vorgeschlagen.</summary>
    public bool Vorgeschlagen { get; set; }
}

/// <summary>Besitzer: entweder TeamId (Teamrennen) oder BenutzerId (privates Logbuch).</summary>
public class Veranstaltung : SyncEntity
{
    public Guid? TeamId { get; set; }
    public Team? Team { get; set; }
    public Guid? BenutzerId { get; set; }
    public required string Name { get; set; }
    public Guid StreckeId { get; set; }
    public Strecke? Strecke { get; set; }
    public DateOnly Von { get; set; }
    public DateOnly Bis { get; set; }
    public List<Session> Sessions { get; set; } = [];
}

public class Session : SyncEntity
{
    public Guid VeranstaltungId { get; set; }
    public Veranstaltung? Veranstaltung { get; set; }
    public SessionArt Art { get; set; }
    public string? Name { get; set; }
    public DateTime Datum { get; set; }
    public string? Wetter { get; set; }
    public decimal? LuftTemperatur { get; set; }
    public decimal? AsphaltTemperatur { get; set; }
    public string? Notizen { get; set; }
    /// <summary>Bestzeit des ganzen Feldes als Referenz.</summary>
    public int? FeldBestzeitMs { get; set; }
    /// <summary>Nur bei Sessions aus dem privaten Logbuch erlaubt.</summary>
    public bool Oeffentlich { get; set; }
    public bool SetupsOeffentlich { get; set; }
    public List<SessionFahrzeug> Fahrzeuge { get; set; } = [];
}

public class SessionFahrzeug : SyncEntity
{
    public Guid SessionId { get; set; }
    public Session? Session { get; set; }
    public Guid FahrzeugId { get; set; }
    public Fahrzeug? Fahrzeug { get; set; }
    public List<Runde> Runden { get; set; } = [];
    public List<Stint> Stints { get; set; } = [];
}

public class Runde : SyncEntity
{
    public Guid SessionFahrzeugId { get; set; }
    public int Nummer { get; set; }
    public int ZeitMs { get; set; }
    public bool Gueltig { get; set; } = true;
    public UngueltigGrund? UngueltigGrund { get; set; }
    /// <summary>Vorbereitet für später (Version 1 nutzt keine Sektoren).</summary>
    public List<Sektorzeit> Sektoren { get; set; } = [];
}

public class Sektorzeit : SyncEntity
{
    public Guid RundeId { get; set; }
    public int Nummer { get; set; }
    public int ZeitMs { get; set; }
}

public class Stint : SyncEntity
{
    public Guid SessionFahrzeugId { get; set; }
    public int VonRunde { get; set; }
    public int BisRunde { get; set; }
    public Guid? FahrerBenutzerId { get; set; }
    public Benutzer? Fahrer { get; set; }
    public string? Notizen { get; set; }
    public List<StintSetupWert> SetupWerte { get; set; } = [];
}

public class StintSetupWert : SyncEntity
{
    public Guid StintId { get; set; }
    public Guid SetupFeldId { get; set; }
    public SetupFeld? SetupFeld { get; set; }
    public string? Wert { get; set; }
}

public class Freigabe : SyncEntity
{
    public FreigabeObjekt Objekt { get; set; }
    public Guid ObjektId { get; set; }
    public Guid MitBenutzerId { get; set; }
    public Guid AngefragtVonId { get; set; }
    public FreigabeStatus Status { get; set; }
    public bool OkTeamleiter { get; set; }
    public bool OkOrgAdmin { get; set; }
}

public class Folgen : SyncEntity
{
    public Guid FolgerId { get; set; }
    public Guid GefolgtId { get; set; }
    public FolgenStatus Status { get; set; }
}

public class Einladung : SyncEntity
{
    public required string Email { get; set; }
    public Guid OrganisationId { get; set; }
    public bool IstOrgAdmin { get; set; }
    /// <summary>Optional: direkt einem Team mit Rolle zuordnen.</summary>
    public Guid? TeamId { get; set; }
    public TeamRolle? Rolle { get; set; }
    public required string Token { get; set; }
    public DateTime Ablauf { get; set; }
    public DateTime? AngenommenAm { get; set; }
    public Guid EingeladenVonId { get; set; }
}
