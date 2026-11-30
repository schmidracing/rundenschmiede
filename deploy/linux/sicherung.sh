#!/usr/bin/env bash
# Tägliche Sicherung der Rundenschmiede (Linux). Läuft auch, während die App läuft:
# sqlite3 ".backup" erstellt eine in sich stimmige Kopie, auch im WAL-Modus.
#
# Einrichten:
#   sudo apt install sqlite3
#   sudo cp sicherung.sh /usr/local/bin/rundenschmiede-sicherung && sudo chmod 755 /usr/local/bin/rundenschmiede-sicherung
#   sudo crontab -e   und diese Zeile eintragen (jeden Tag um 3:15 Uhr):
#   15 3 * * * /usr/local/bin/rundenschmiede-sicherung
set -euo pipefail

daten=/var/lib/rundenschmiede
ziel=/var/backups/rundenschmiede
behalten_tage=30

stempel="$(date +%Y-%m-%d_%H%M)"
ordner="$ziel/$stempel"
mkdir -p "$ordner"
chmod 700 "$ziel"

# 1. Datenbank sicher kopieren. sqlite3 läuft als App-Benutzer, damit eventuell neu angelegte
#    -wal/-shm-Dateien ihm gehören (sonst kann die App die Datenbank danach nicht mehr öffnen)
runuser -u rundenschmiede -- sqlite3 "$daten/rundenschmiede.db" ".backup '$daten/sicherung.tmp'"
mv "$daten/sicherung.tmp" "$ordner/rundenschmiede.db"
# 2. Data-Protection-Schlüssel (ohne sie sind Logins und offene Einladungslinks nach einer Wiederherstellung ungültig)
cp -a "$daten/schluessel" "$ordner/schluessel"

# Alte Sicherungen löschen
find "$ziel" -mindepth 1 -maxdepth 1 -type d -mtime +"$behalten_tage" -exec rm -rf {} +

echo "Sicherung fertig: $ordner"
# Tipp: Den Ordner $ziel zusätzlich auf einen anderen Rechner kopieren (z. B. mit rsync oder rclone).
