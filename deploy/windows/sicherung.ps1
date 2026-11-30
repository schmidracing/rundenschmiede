<#
.SYNOPSIS
    Sicherung der Rundenschmiede auf Windows Server (IIS).

.DESCRIPTION
    Stoppt den Anwendungspool kurz (wenige Sekunden), kopiert Datenbank und Schlüssel und startet wieder.
    So ist die SQLite-Datei sicher vollständig. Als geplante Aufgabe täglich nachts ausführen (siehe docs/VEROEFFENTLICHEN.md).
    Muss als Administrator laufen.
#>
param(
    [string]$Daten = 'C:\RundenschmiedeDaten',
    [string]$Ziel = 'D:\Sicherung\Rundenschmiede',
    [string]$AppPool = 'Rundenschmiede',
    [int]$BehaltenTage = 30
)

$ErrorActionPreference = 'Stop'
Import-Module WebAdministration

$ordner = Join-Path $Ziel (Get-Date -Format 'yyyy-MM-dd_HHmm')
New-Item -ItemType Directory -Force $ordner | Out-Null

Stop-WebAppPool -Name $AppPool
try {
    # Warten, bis der Pool wirklich gestoppt ist
    while ((Get-WebAppPoolState -Name $AppPool).Value -ne 'Stopped') { Start-Sleep -Milliseconds 500 }
    # Datenbank (inkl. -wal/-shm, falls vorhanden) und Schlüssel kopieren
    Copy-Item (Join-Path $Daten 'rundenschmiede.db*') $ordner
    Copy-Item (Join-Path $Daten 'schluessel') $ordner -Recurse
}
finally {
    Start-WebAppPool -Name $AppPool
}

# Alte Sicherungen löschen
Get-ChildItem $Ziel -Directory |
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$BehaltenTage) } |
    Remove-Item -Recurse -Force

Write-Host "Sicherung fertig: $ordner"
