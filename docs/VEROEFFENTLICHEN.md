# Rundenschmiede veröffentlichen

Diese Anleitung bringt die Rundenschmiede auf einen eigenen Server im Internet. Sie ist für zwei Personen gedacht: den Entwickler (baut die App) und den Admin des Servers (installiert sie). Ob der Server mit **Linux** oder **Windows** läuft, ist noch offen. Deshalb gibt es beide Wege. Man braucht nur einen davon.

Platzhalter in dieser Anleitung, die du durch echte Werte ersetzt:

| Platzhalter | Bedeutung |
|---|---|
| `rundenschmiede.example.com` | eure Domain (Adresse der Website) |
| `admin@rundenschmiede.example.com` | E-Mail-Adresse des ersten Plattform-Admins |
| `<SicheresPasswort>` | Passwort des ersten Admins (mind. 8 Zeichen, Groß-/Kleinbuchstaben und Ziffer) |
| `benutzer@server` | SSH-Login auf dem Linux-Server |

## 1. Wie das Ganze aufgebaut ist

```
Browser/Handy ──HTTPS (443)──▶ Reverse Proxy ──http, nur lokal──▶ Rundenschmiede-App ──▶ Datenordner
                               (Caddy, nginx                       (ASP.NET Core,          (SQLite-Datenbank,
                                oder IIS)                            Port 5000)              Schlüssel)
```

- Die **App** ist ein einziges Programm: Sie liefert die Website (Blazor-Client, PWA) und die API aus. Sie lauscht nur auf dem Server selbst (`127.0.0.1:5000`) und ist von außen nicht direkt erreichbar.
- Der **Reverse Proxy** nimmt die Anfragen aus dem Internet an, kümmert sich um das **HTTPS-Zertifikat** und reicht alles an die App weiter. Er sagt der App über die Header `X-Forwarded-For` und `X-Forwarded-Proto`, wer anfragt und dass die Verbindung verschlüsselt war.
- Der **Datenordner** enthält alles, was nicht verloren gehen darf: die Datenbank (`rundenschmiede.db`) und die Schlüssel (`schluessel/`), mit denen Login-Cookies, Einladungs- und Passwort-Links unterschrieben werden. Er liegt **außerhalb** des Programmordners, damit ein Update ihn nie überschreibt.

## 2. Vorher klären: Domain und HTTPS

HTTPS ist **Pflicht**, nicht nur „schöner“:

- Das Login-Cookie wird auf dem Server nur über HTTPS verschickt (`Secure`). Ohne HTTPS kann sich niemand anmelden.
- Die App am Handy installieren (PWA) und offline nutzen funktioniert im Browser nur mit HTTPS.

Dafür braucht ihr eine **Domain** (z. B. bei einem Domain-Anbieter gekauft oder eine Subdomain einer vorhandenen Domain). Beim Domain-Anbieter einen DNS-Eintrag anlegen:

| Typ | Name | Wert |
|---|---|---|
| `A` | `rundenschmiede` (bzw. `@` für die Hauptdomain) | öffentliche IPv4-Adresse des Servers |
| `AAAA` (falls der Server IPv6 hat) | wie oben | öffentliche IPv6-Adresse |

Prüfen (am eigenen PC, kann bis zu ein paar Stunden dauern): `nslookup rundenschmiede.example.com` muss die Server-IP zeigen. Erst dann kann Caddy bzw. win-acme ein Zertifikat von Let's Encrypt holen (kostenlos, wird automatisch verlängert).

In der Firewall des Servers (und ggf. beim Hoster) müssen **Port 80 und 443** offen sein. Port 80 braucht Let's Encrypt zum Bestätigen der Domain, danach leitet er nur auf HTTPS um. Port 5000 der App bleibt **zu**.

## 3. App bauen (Entwickler)

Auf dem Entwickler-PC im Repo:

```powershell
./scripts/veroeffentlichen.ps1                    # Windows (PowerShell), Ergebnis in ./publish
```
```bash
./scripts/veroeffentlichen.sh                     # Linux/macOS, Ergebnis in ./publish
```

Das ruft `dotnet publish src/Rundenschmiede.Api -c Release` auf. Der Ordner `publish/` enthält die App samt Blazor-Client (`wwwroot/`, inkl. `service-worker.js` für Offline). Auf dem Server muss die **ASP.NET Core Runtime 10** installiert sein (siehe unten), das SDK braucht es dort nicht.

`appsettings.Development.json` (mit dem Dev-Passwort) wird absichtlich **nicht** mit veröffentlicht.

Kurz lokal ausprobieren (optional):

```powershell
cd publish
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:Seed__AdminEmail = "admin@rundenschmiede.example.com"
$env:Seed__AdminBenutzername = "admin"
$env:Seed__AdminPasswort = "<SicheresPasswort>"
dotnet Rundenschmiede.Api.dll --urls http://localhost:5161
# Im zweiten Fenster: curl.exe http://localhost:5161/api/health   ->  Healthy
```

Im Browser klappt das Login so nicht, weil das Cookie nur über HTTPS gilt. Das ist auf dem Server mit Proxy kein Problem.

## 4. Einstellungen

Alle Einstellungen stehen in `appsettings.json` (Standardwerte) und können auf dem Server überschrieben werden, am besten über **Umgebungsvariablen**. Dabei wird aus dem Doppelpunkt ein doppelter Unterstrich: `Seed:AdminEmail` → `Seed__AdminEmail`.

| Schlüssel | Standard | Bedeutung |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Auf dem Server immer `Production` (sichere Cookies, HSTS, keine Demo-Daten) |
| `ASPNETCORE_URLS` | `http://localhost:5000` | Wo die App lauscht. Auf dem Server `http://127.0.0.1:5000` |
| `ConnectionStrings:Default` | `Data Source=daten/rundenschmiede.db` | Datenbankdatei. Relative Pfade gelten ab dem Programmordner. Auf dem Server einen absoluten Pfad im Datenordner setzen. Der Ordner wird beim Start angelegt |
| `Datenbank:Anbieter` | `Sqlite` | Derzeit nur `Sqlite`. Siehe Abschnitt 11 |
| `DataProtection:Verzeichnis` | `daten/schluessel` | Ordner für die Schlüssel (Login-Cookies, Einladungs- und Reset-Links). Muss bei Neustart und Update erhalten bleiben |
| `Seed:AdminEmail`, `Seed:AdminBenutzername`, `Seed:AdminPasswort` | leer | Legt beim Start den **ersten Plattform-Admin** an, solange es noch keinen gibt. Nach dem ersten Start entfernen |
| `ForwardedHeaders:Aktiv` | `true` | Header vom Reverse Proxy übernehmen |
| `ForwardedHeaders:BekannteProxies` / `BekannteNetze` | leer | Nur nötig, wenn der Proxy auf **einem anderen Rechner** läuft (IP bzw. Netz wie `10.0.0.0/8`). Proxy auf demselben Server: nichts eintragen |
| `RateLimit:ProMinute` | `10` | Erlaubte Versuche pro IP und Minute für Login, Einladung annehmen und Passwort zurücksetzen (zusammen). Danach Fehler 429 „Zu viele Versuche…“ |
| `RateLimit:Aktiv` | `true` | Nur zum Abschalten (z. B. bei Fehlersuche) |
| `AllowedHosts` | `*` | Auf dem Server die eigene Domain eintragen, mehrere mit `;` getrennt, z. B. `rundenschmiede.example.com;localhost;127.0.0.1` |
| `Logging:LogLevel:Default` | `Information` | Wie viel ins Log geschrieben wird. Passwörter und Tokens werden nicht geloggt |

Gesundheits-Check: `GET /api/health` liefert `200 Healthy`, wenn die App läuft und die Datenbank erreichbar ist, sonst `503 Unhealthy`. Ohne Login aufrufbar, gut für Monitoring.

## 5. Linux-Server (z. B. Ubuntu 24.04 oder 26.04)

Alle Befehle per SSH auf dem Server. Die Beispieldateien liegen im Repo unter `deploy/linux/`.

### 5.1 .NET-Runtime installieren

```bash
sudo apt update && sudo apt upgrade -y
sudo apt install -y aspnetcore-runtime-10.0
dotnet --list-runtimes          # muss Microsoft.AspNetCore.App 10.x zeigen
```

Findet `apt` das Paket nicht (ältere Ubuntu-Version), vorher die Backports-Quelle von Ubuntu hinzufügen: `sudo add-apt-repository ppa:dotnet/backports` und nochmal installieren. Andere Distributionen: Anleitung auf <https://learn.microsoft.com/dotnet/core/install/linux>.

### 5.2 Benutzer und Ordner anlegen

Die App läuft unter einem eigenen Benutzer **ohne** Admin-Rechte. Er darf das Programm nur lesen und nur in den Datenordner schreiben.

```bash
sudo useradd --system --no-create-home --shell /usr/sbin/nologin rundenschmiede
sudo mkdir -p /opt/rundenschmiede
```

| Ordner | Inhalt | Besitzer / Rechte |
|---|---|---|
| `/opt/rundenschmiede` | Programm (Inhalt von `publish/`) | `root`, für alle lesbar |
| `/var/lib/rundenschmiede` | Datenbank und `schluessel/` | `rundenschmiede`, nur der darf rein (`0700`). Legt systemd selbst an (`StateDirectory`) |
| `/etc/rundenschmiede/seed.env` | Zugangsdaten des ersten Admins | `root`, `0600`. Nach dem ersten Start löschen |

### 5.3 App kopieren

Vom Entwickler-PC aus (im Repo, nach `veroeffentlichen`):

```bash
scp -r publish/* benutzer@server:/tmp/rundenschmiede/
```

Auf dem Server:

```bash
sudo rsync -a --delete /tmp/rundenschmiede/ /opt/rundenschmiede/
sudo chown -R root:root /opt/rundenschmiede
sudo chmod -R a+rX /opt/rundenschmiede
rm -rf /tmp/rundenschmiede
```

### 5.4 Erster Admin (Seed)

```bash
sudo mkdir -p /etc/rundenschmiede
sudo nano /etc/rundenschmiede/seed.env
```

Inhalt:

```
Seed__AdminEmail=admin@rundenschmiede.example.com
Seed__AdminBenutzername=admin
Seed__AdminPasswort=<SicheresPasswort>
```

Im Passwort am besten keine Leerzeichen, `$`, `\`, `"` oder `'` verwenden, sonst muss man es in dieser Datei in Anführungszeichen setzen.

```bash
sudo chmod 600 /etc/rundenschmiede/seed.env
```

### 5.5 systemd-Dienst

Die Datei `deploy/linux/rundenschmiede.service` aus dem Repo auf den Server kopieren und darin `rundenschmiede.example.com` bei `AllowedHosts` ersetzen (`localhost;127.0.0.1` dahinter stehen lassen, damit `curl` auf dem Server selbst funktioniert). Sie startet die App beim Hochfahren, startet sie nach einem Absturz neu und setzt alle Einstellungen (Datenordner, Port, `Production`).

```bash
sudo cp rundenschmiede.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now rundenschmiede
sudo systemctl status rundenschmiede        # muss "active (running)" zeigen
curl http://127.0.0.1:5000/api/health        # Healthy
journalctl -u rundenschmiede -n 50           # Log: "Plattform-Admin ... angelegt"
```

### 5.6 Caddy (Reverse Proxy mit automatischem HTTPS)

Caddy ist am einfachsten: Es holt und verlängert das Let's-Encrypt-Zertifikat von selbst.

```bash
sudo apt install -y caddy
```

(Falls das Paket fehlt: Installationsanleitung auf <https://caddyserver.com/docs/install>.)

Die Datei `deploy/linux/Caddyfile` nach `/etc/caddy/Caddyfile` kopieren, Domain ersetzen, dann:

```bash
sudo systemctl reload caddy
journalctl -u caddy -n 50                    # "certificate obtained successfully"
curl https://rundenschmiede.example.com/api/health
```

**Alternative nginx:** Wer lieber nginx nimmt, findet in `deploy/linux/nginx-rundenschmiede.conf` eine fertige Konfiguration. Das Zertifikat holt dann `certbot` (`sudo apt install nginx certbot python3-certbot-nginx`, danach `sudo certbot --nginx -d rundenschmiede.example.com`). Wichtig sind die Zeilen `proxy_set_header X-Forwarded-For` und `X-Forwarded-Proto`, sonst funktioniert das Login nicht.

### 5.7 Firewall

```bash
sudo ufw allow OpenSSH          # sonst sperrst du dich selbst aus!
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw enable
sudo ufw status
```

Port 5000 **nicht** freigeben.

## 6. Windows Server (IIS)

Auf Windows läuft die App im **IIS** (Internet Information Services). IIS ist dort der Reverse Proxy, startet die App automatisch und hält sie am Laufen. Alle Befehle in einer **PowerShell als Administrator**.

### 6.1 IIS und Hosting Bundle installieren

```powershell
Install-WindowsFeature Web-Server -IncludeManagementTools
```

Danach das **ASP.NET Core Hosting Bundle 10** von <https://dotnet.microsoft.com/download/dotnet/10.0> herunterladen (Abschnitt „ASP.NET Core Runtime“, Eintrag „Hosting Bundle“) und installieren. Es enthält die Runtime und das IIS-Modul. Danach IIS neu starten:

```powershell
net stop was /y
net start w3svc
```

Wichtig: Das Hosting Bundle **nach** IIS installieren. Andersherum fehlt das IIS-Modul (dann Hosting Bundle einfach nochmal installieren, „Reparieren“).

### 6.2 Ordner und Rechte

```powershell
New-Item -ItemType Directory -Force C:\inetpub\rundenschmiede     # Programm
New-Item -ItemType Directory -Force C:\RundenschmiedeDaten        # Datenbank und Schlüssel
```

Inhalt von `publish/` nach `C:\inetpub\rundenschmiede` kopieren (z. B. per Remotedesktop oder Netzwerkfreigabe).

### 6.3 Anwendungspool und Website

```powershell
Import-Module WebAdministration
New-WebAppPool -Name Rundenschmiede
Set-ItemProperty IIS:\AppPools\Rundenschmiede -Name managedRuntimeVersion -Value ""     # "Kein verwalteter Code"
Set-ItemProperty IIS:\AppPools\Rundenschmiede -Name startMode -Value AlwaysRunning
Stop-Website -Name "Default Web Site"
New-Website -Name Rundenschmiede -PhysicalPath C:\inetpub\rundenschmiede `
  -ApplicationPool Rundenschmiede -HostHeader rundenschmiede.example.com -Port 80

# Nur der Anwendungspool darf in den Datenordner schreiben
icacls C:\RundenschmiedeDaten /inheritance:r /grant "Administratoren:(OI)(CI)F" "SYSTEM:(OI)(CI)F" "IIS AppPool\Rundenschmiede:(OI)(CI)M"
```

(Auf einem englischen Windows heißt die Gruppe `Administrators` statt `Administratoren`.)

### 6.4 Einstellungen (appsettings.Production.json)

Im IIS ist die Umgebung automatisch `Production`. Die Einstellungen kommen in eine eigene Datei `C:\inetpub\rundenschmiede\appsettings.Production.json`. Sie ist nicht im Repo und wird bei Updates nicht überschrieben (der publish-Ordner enthält sie nicht):

```json
{
  "ConnectionStrings": {
    "Default": "Data Source=C:\\RundenschmiedeDaten\\rundenschmiede.db"
  },
  "DataProtection": {
    "Verzeichnis": "C:\\RundenschmiedeDaten\\schluessel"
  },
  "AllowedHosts": "rundenschmiede.example.com;localhost",
  "Seed": {
    "AdminEmail": "admin@rundenschmiede.example.com",
    "AdminBenutzername": "admin",
    "AdminPasswort": "<SicheresPasswort>"
  }
}
```

(In JSON wird jeder `\` im Pfad doppelt geschrieben.) Den `Seed`-Teil nach dem ersten Start wieder löschen (Abschnitt 7).

### 6.5 HTTPS mit win-acme

IIS holt Zertifikate nicht selbst. Das kostenlose Programm **win-acme** (<https://www.win-acme.com>) erledigt das mit Let's Encrypt: herunterladen, entpacken, `wacs.exe` als Administrator starten, „Create certificate (default settings)“ wählen und die Website `Rundenschmiede` auswählen. win-acme legt die HTTPS-Bindung an und richtet eine geplante Aufgabe zum Verlängern ein.

Die Umleitung von http auf https macht die App selbst (HTTPS-Umleitung und HSTS sind in `Production` an). Die http-Bindung auf Port 80 also stehen lassen.

Firewall: Die IIS-Installation gibt Port 80 und 443 normalerweise schon frei (Regeln „WWW-Dienste (HTTP/HTTPS eingehend)“). Prüfen in „Windows Defender Firewall mit erweiterter Sicherheit“.

### 6.6 Prüfen

```powershell
Start-Website -Name Rundenschmiede
curl.exe https://rundenschmiede.example.com/api/health      # Healthy
```

Startet die App nicht (Fehler 500.30): in `C:\inetpub\rundenschmiede\web.config` vorübergehend `stdoutLogEnabled="true"` setzen, einen Ordner `logs` anlegen und dem Anwendungspool Schreibrechte darauf geben. Die Fehlermeldung steht dann in `logs\stdout_*.log`. Fehler stehen auch in der Ereignisanzeige unter „Windows-Protokolle → Anwendung“.

## 7. Erster Start

1. Beim ersten Start legt die App die Datenbank an, führt die Migrationen aus und legt den **Plattform-Admin** aus den Seed-Werten an (Log: „Plattform-Admin … angelegt“). Außerdem die offiziellen Strecken. Eine Demo-Organisation gibt es auf dem Server **nicht** (nur beim Entwickeln).
2. Im Browser `https://rundenschmiede.example.com` öffnen und mit E-Mail und Passwort anmelden.
3. **Seed-Werte entfernen:**
   - Linux: `sudo rm /etc/rundenschmiede/seed.env && sudo systemctl restart rundenschmiede`
   - Windows: den `Seed`-Teil aus `appsettings.Production.json` löschen, Website neu starten

   Der Seed greift nur, solange es noch keinen Plattform-Admin gibt. Trotzdem soll das Passwort nicht dauerhaft in einer Datei auf dem Server stehen.
4. Das Seed-Passwort ist ab jetzt das echte Passwort des Admins. Deshalb gleich ein starkes, einmaliges Passwort wählen. (Eine Funktion „eigenes Passwort ändern“ gibt es in der App noch nicht.)
5. Als Plattform-Admin die erste Organisation anlegen und Leute einladen.

## 8. Sicherung (Backup)

Zu sichern sind **zwei Dinge**:

- die Datenbank `rundenschmiede.db`
- der Ordner `schluessel/`. Ohne ihn ist nach einer Wiederherstellung jeder abgemeldet und offene Einladungs- und Reset-Links sind ungültig. Die Daten selbst sind nicht verschlüsselt, die gehen also nicht verloren

**Wichtig:** Die Datenbank läuft im WAL-Modus. Neben `rundenschmiede.db` liegen im Betrieb `rundenschmiede.db-wal` und `-shm`, in denen die neuesten Änderungen stecken. Die `.db`-Datei einfach im laufenden Betrieb zu kopieren, kann eine kaputte oder veraltete Kopie ergeben. Sicher sind nur:

- **Linux:** `sqlite3 … ".backup '…'"`. Das geht auch, während die App läuft. Fertiges Skript: `deploy/linux/sicherung.sh` (Anleitung zum Einrichten als täglicher Cron-Job steht oben in der Datei):
  ```bash
  sudo apt install -y sqlite3
  sudo cp sicherung.sh /usr/local/bin/rundenschmiede-sicherung
  sudo chmod 755 /usr/local/bin/rundenschmiede-sicherung
  sudo crontab -e        # Zeile:  15 3 * * * /usr/local/bin/rundenschmiede-sicherung
  ```
- **Windows:** App kurz stoppen und dann die Dateien kopieren (alle `rundenschmiede.db*` plus `schluessel`). Fertiges Skript: `deploy/windows/sicherung.ps1`. Als geplante Aufgabe täglich um 3:15 Uhr:
  ```powershell
  $aktion = New-ScheduledTaskAction -Execute "powershell.exe" `
    -Argument "-NoProfile -ExecutionPolicy Bypass -File C:\Skripte\sicherung.ps1"
  $zeit = New-ScheduledTaskTrigger -Daily -At 3:15
  Register-ScheduledTask -TaskName "Rundenschmiede Sicherung" -Action $aktion -Trigger $zeit -User SYSTEM -RunLevel Highest
  ```

Die Sicherungen zusätzlich **auf einen anderen Rechner** kopieren (ein Backup auf demselben Server hilft nicht, wenn der Server kaputtgeht). Und ab und zu ausprobieren, ob man eine Sicherung wirklich zurückspielen kann.

**Wiederherstellen:** App stoppen, `rundenschmiede.db` und `schluessel/` aus der Sicherung in den Datenordner kopieren, eventuell vorhandene `rundenschmiede.db-wal` und `-shm` im Datenordner **löschen**, Besitzer/Rechte prüfen (Linux: `sudo chown -R rundenschmiede:rundenschmiede /var/lib/rundenschmiede`), App starten.

## 9. Update auf eine neue Version

Vorher eine Sicherung machen (Abschnitt 8). Dann:

**Linux**

```bash
# auf dem Entwickler-PC: ./scripts/veroeffentlichen.sh  und  scp -r publish/* benutzer@server:/tmp/rundenschmiede/
sudo systemctl stop rundenschmiede
sudo rsync -a --delete /tmp/rundenschmiede/ /opt/rundenschmiede/
sudo chown -R root:root /opt/rundenschmiede && sudo chmod -R a+rX /opt/rundenschmiede
sudo systemctl start rundenschmiede
curl http://127.0.0.1:5000/api/health
```

`--delete` ist hier ungefährlich, weil die Daten in `/var/lib/rundenschmiede` liegen und nicht im Programmordner.

**Windows (IIS)**

1. Eine Datei `app_offline.htm` in `C:\inetpub\rundenschmiede` legen (Inhalt z. B. „Update läuft, gleich wieder da.“). IIS stoppt dann die App und gibt die Dateien frei.
2. Den neuen Inhalt von `publish/` darüberkopieren (`appsettings.Production.json` bleibt erhalten, weil sie im publish-Ordner nicht vorkommt). Z. B. `robocopy publish C:\inetpub\rundenschmiede /E`.
3. `app_offline.htm` löschen. Die App startet beim nächsten Aufruf.

**Migrationen** (Änderungen am Datenbankaufbau) laufen beim Start automatisch. Die Benutzer werden nicht abgemeldet, solange der Schlüsselordner erhalten bleibt. Am Handy lädt der Service-Worker die neue Version im Hintergrund. Sie ist nach dem Schließen aller Tabs bzw. der App aktiv.

## 10. Fehlersuche

| Problem | Ursache / Lösung |
|---|---|
| Login klappt, aber man ist sofort wieder abgemeldet | Seite läuft nicht über HTTPS oder der Proxy schickt `X-Forwarded-Proto` nicht. Immer über `https://` aufrufen |
| Nach jedem Neustart alle abgemeldet | Schlüsselordner wird nicht gespeichert: `DataProtection:Verzeichnis` und Schreibrechte prüfen |
| `/api/health` liefert 503 | Datenbank nicht erreichbar: Pfad in `ConnectionStrings:Default` und Rechte des Datenordners prüfen |
| Fehler 429 „Zu viele Versuche…“ | Rate-Limit: zu viele Logins von derselben IP in einer Minute. Eine Minute warten |
| Fehler 400 „Bad Request – Invalid Hostname“ | Die aufgerufene Adresse steht nicht in `AllowedHosts` |
| Caddy bekommt kein Zertifikat | DNS zeigt noch nicht auf den Server oder Port 80/443 ist zu |
| Warnung im Log „No XML encryptor configured“ | Normal: Die Schlüssel liegen unverschlüsselt im Datenordner. Deshalb darf nur der App-Benutzer den Ordner lesen (Rechte wie oben) |
| Warnung „Failed to determine the https port for redirect“ | Normal hinter dem Proxy, die Umleitung auf HTTPS macht dort der Proxy |

Hinweis zum Datenschutz: Die App schreibt keine Passwörter oder Tokens ins Log. Einladungs- und Reset-Links enthalten aber ein Token in der Adresse. Wenn der Proxy Zugriffe protokolliert (nginx tut das standardmäßig in `/var/log/nginx/access.log`, Caddy nur mit `log`-Eintrag), stehen sie dort drin. Diese Logs also nicht weitergeben.

## 11. Datenbank wechseln (später: PostgreSQL oder SQL Server)

Laut Konzept bleibt es bei SQLite, bis der Server da ist. Für ein paar Teams reicht SQLite gut aus. Ein Wechsel lohnt sich erst bei vielen gleichzeitigen Nutzern oder wenn ein Datenbankserver ohnehin betrieben wird. Vorbereitet ist:

- Die Einstellung `Datenbank:Anbieter` (derzeit nur `Sqlite`). In `Program.cs` gibt es einen `switch` unter „Datenbank“, in dem die Zeilen für `postgresql` (`UseNpgsql`) und `sqlserver` (`UseSqlServer`) schon als Kommentar stehen.

Was beim Wechsel zu tun ist:

1. NuGet-Paket hinzufügen: `Npgsql.EntityFrameworkCore.PostgreSQL` (Linux) bzw. `Microsoft.EntityFrameworkCore.SqlServer` (Windows), passend zu EF Core 10. Die Zeile im `switch` einkommentieren.
2. **Eigene Migrationen** für den neuen Anbieter. Die vorhandenen Migrationen in `Data/Migrations` sind für SQLite erzeugt (Spaltentypen wie `TEXT`/`INTEGER`) und passen nicht. Am einfachsten: neuen Migrationsordner für den Anbieter mit einer frischen `Initial`-Migration anlegen (oder, solange es nur einen Anbieter geben soll, die SQLite-Migrationen ersetzen).
3. **Daten umziehen:** Es gibt kein eingebautes Werkzeug. Entweder neu beginnen (nur vor dem echten Betrieb sinnvoll) oder ein kleines Umzugsprogramm schreiben, das alle Tabellen aus SQLite liest und in die neue DB schreibt (IDs bleiben gleich, weil es Guids sind).
4. Backup-Skripte anpassen (`pg_dump` bzw. SQL-Server-Sicherung statt `sqlite3 .backup`). Den Schlüsselordner weiterhin mitsichern.
5. Testumgebung (`TestApp`) bleibt bei SQLite. Zusätzlich einmal alle Tests gegen den neuen Anbieter laufen lassen.

Geprüfte Stellen im Code und was dabei zu beachten ist:

| Thema | Bewertung |
|---|---|
| Globaler Query-Filter (Soft Delete) | unkritisch, funktioniert bei allen Anbietern gleich |
| `DateOnly` (Teammitgliedschaft, Veranstaltung) | unkritisch: PostgreSQL `date`, SQL Server `date` |
| `DateTime` als UTC | unkritisch, eher besser: Der Konverter im `AppDbContext` liefert immer `Kind = Utc`. Das verlangt Npgsql für `timestamp with time zone` ohnehin |
| `decimal` (Luft-/Asphalttemperatur, Genauigkeit 5,1) | unkritisch. In SQLite wird `decimal` als Text gespeichert und kann dort nicht in SQL sortiert/summiert werden, PostgreSQL/SQL Server können das |
| Guid-IDs | unkritisch (SQLite: Text, PostgreSQL `uuid`, SQL Server `uniqueidentifier`) |
| `Version` als Concurrency-Token | unkritisch |
| Groß-/Kleinschreibung bei Namen (`ToUpper()` in Prüfungen auf doppelte Namen) | **besser** bei PostgreSQL/SQL Server: SQLite wandelt in SQL nur A–Z um, „Ö“/„ö“ gelten dort als verschieden. Benutzername und E-Mail sind unkritisch, weil Identity eigene normalisierte Spalten nutzt |
| Vergleiche mit `==` auf Text | SQLite und PostgreSQL unterscheiden Groß-/Kleinschreibung, **SQL Server standardmäßig nicht**. Betrifft vor allem das Einladungs-Token (Suche mit `==`). Die Tokens sind zufällig und lang, eine Verwechslung ist praktisch ausgeschlossen, trotzdem merken |
| **Text ohne Längenangabe mit Index** (`Einladung.Token`, eindeutiger Index) | **Muss bei SQL Server angepasst werden:** Text ohne `MaxLength` wird dort `nvarchar(max)`, und darauf ist kein Index möglich. Vor dem Wechsel `Token` auf eine feste Länge begrenzen (z. B. `HasMaxLength(100)`), das ist eine Modelländerung mit Migration. PostgreSQL hat das Problem nicht |
| `PRAGMA journal_mode=WAL` beim Start | wird nur bei SQLite ausgeführt |

## 12. Checkliste

**Einmalig einrichten**

- [ ] Domain gekauft, DNS-Eintrag (A/AAAA) zeigt auf den Server, `nslookup` stimmt
- [ ] Firewall: 80 und 443 offen, 5000 zu (Linux: SSH vor `ufw enable` erlaubt!)
- [ ] ASP.NET Core Runtime 10 (Linux) bzw. IIS + Hosting Bundle 10 (Windows) installiert
- [ ] App mit `scripts/veroeffentlichen` gebaut und nach `/opt/rundenschmiede` bzw. `C:\inetpub\rundenschmiede` kopiert
- [ ] Datenordner außerhalb des Programmordners, nur der App-Benutzer darf schreiben
- [ ] `ConnectionStrings:Default` und `DataProtection:Verzeichnis` zeigen in den Datenordner
- [ ] `AllowedHosts` auf die eigene Domain gesetzt
- [ ] Seed-Werte mit starkem Passwort gesetzt
- [ ] Dienst (systemd) bzw. Website (IIS) läuft, `/api/health` liefert `Healthy`
- [ ] HTTPS funktioniert (Caddy bzw. win-acme), http leitet auf https um
- [ ] Mit dem Seed-Admin angemeldet
- [ ] Seed-Werte entfernt, App neu gestartet, Login klappt weiterhin
- [ ] Tägliche Sicherung eingerichtet und einmal ausprobiert (inkl. Schlüsselordner)
- [ ] Sicherungen werden zusätzlich auf einen anderen Rechner kopiert
- [ ] Am Handy: Seite öffnet, „Zum Startbildschirm hinzufügen“ bietet die App an

**Bei jedem Update**

- [ ] Sicherung gemacht
- [ ] App gestoppt (Linux) bzw. `app_offline.htm` angelegt (Windows)
- [ ] Neue Dateien kopiert, Datenordner und `appsettings.Production.json` unangetastet
- [ ] App gestartet, `/api/health` ist `Healthy`, Login klappt ohne erneute Anmeldung

**Regelmäßig**

- [ ] Server-Updates einspielen (`sudo apt upgrade` bzw. Windows Update), dabei kommt auch die .NET-Runtime mit Sicherheitsupdates
- [ ] Ab und zu prüfen, ob die Sicherungen wirklich laufen
