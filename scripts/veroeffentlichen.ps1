<#
.SYNOPSIS
    Baut die Rundenschmiede (API + Blazor-Client mit Service-Worker) im Release-Modus in einen Ordner.

.DESCRIPTION
    Ergebnis ist ein "framework-dependent" Paket: Auf dem Server muss die ASP.NET Core Runtime 10 installiert sein.
    Den Ordner danach auf den Server kopieren (siehe docs/VEROEFFENTLICHEN.md).
    Der Ordner "daten" (Datenbank, Schlüssel) wird NICHT erzeugt und beim Kopieren nicht überschrieben.

.PARAMETER Ziel
    Zielordner. Standard: ./publish (ist in .gitignore).

.PARAMETER Laufzeit
    Optional eine Runtime-ID, z. B. linux-x64 oder win-x64. Leer = läuft auf jedem Betriebssystem mit .NET 10.

.EXAMPLE
    ./scripts/veroeffentlichen.ps1
    ./scripts/veroeffentlichen.ps1 -Ziel C:\temp\rundenschmiede -Laufzeit linux-x64
#>
param(
    [string]$Ziel = (Join-Path $PSScriptRoot '..\publish'),
    [string]$Laufzeit = ''
)

$ErrorActionPreference = 'Stop'
$projekt = Join-Path $PSScriptRoot '..\src\Rundenschmiede.Api\Rundenschmiede.Api.csproj'

$argumente = @('publish', $projekt, '-c', 'Release', '-o', $Ziel)
if ($Laufzeit) { $argumente += @('-r', $Laufzeit, '--self-contained', 'false') }

Write-Host "Veröffentliche nach $Ziel ..."
& dotnet @argumente
if ($LASTEXITCODE -ne 0) { throw "dotnet publish ist fehlgeschlagen (Exit-Code $LASTEXITCODE)." }

$sw = Join-Path $Ziel 'wwwroot\service-worker.js'
if (-not (Test-Path $sw)) { throw "Service-Worker fehlt im Ergebnis ($sw)." }

Write-Host ''
Write-Host "Fertig: $((Resolve-Path $Ziel).Path)"
Write-Host 'Start zum Ausprobieren:  dotnet Rundenschmiede.Api.dll --urls http://localhost:5161'
