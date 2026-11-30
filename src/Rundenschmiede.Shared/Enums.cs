namespace Rundenschmiede.Shared;

public enum FahrzeugTyp
{
    Leihkart = 0,
    EigenesKart = 1,
    Auto = 2
}

public enum SessionArt
{
    Training = 0,
    Qualifying = 1,
    Rennen = 2
}

public enum TeamRolle
{
    Teamleiter = 0,
    Mechaniker = 1,
    Fahrer = 2
}

/// <summary>Warum eine Runde ungültig ist (nur gesetzt, wenn Gueltig = false).</summary>
public enum UngueltigGrund
{
    Sonstiges = 0,
    Outlap = 1,
    Box = 2,
    Gelb = 3,
    Dreher = 4
}

public enum FreigabeObjekt
{
    Session = 0,
    Stint = 1
}

public enum FreigabeStatus
{
    Angefragt = 0,
    Aktiv = 1,
    Abgelehnt = 2,
    Zurueckgezogen = 3
}

public enum FolgenStatus
{
    Angefragt = 0,
    Aktiv = 1
}
