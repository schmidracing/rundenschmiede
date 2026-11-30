#!/usr/bin/env bash
# Baut die Rundenschmiede (API + Blazor-Client mit Service-Worker) im Release-Modus in einen Ordner.
# Ergebnis braucht auf dem Server die ASP.NET Core Runtime 10 (siehe docs/VEROEFFENTLICHEN.md).
# Der Ordner "daten" (Datenbank, Schlüssel) wird NICHT erzeugt.
#
# Aufruf:  ./scripts/veroeffentlichen.sh [Zielordner] [Runtime-ID, z. B. linux-x64]
set -euo pipefail

skript_ordner="$(cd "$(dirname "$0")" && pwd)"
ziel="${1:-$skript_ordner/../publish}"
laufzeit="${2:-}"
projekt="$skript_ordner/../src/Rundenschmiede.Api/Rundenschmiede.Api.csproj"

argumente=(publish "$projekt" -c Release -o "$ziel")
if [ -n "$laufzeit" ]; then argumente+=(-r "$laufzeit" --self-contained false); fi

echo "Veröffentliche nach $ziel ..."
dotnet "${argumente[@]}"

if [ ! -f "$ziel/wwwroot/service-worker.js" ]; then
  echo "Service-Worker fehlt im Ergebnis ($ziel/wwwroot/service-worker.js)." >&2
  exit 1
fi

echo
echo "Fertig: $(cd "$ziel" && pwd)"
echo "Start zum Ausprobieren:  dotnet Rundenschmiede.Api.dll --urls http://localhost:5161"
