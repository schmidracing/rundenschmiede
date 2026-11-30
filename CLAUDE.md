# Rundenschmiede: Rundenzeiten- und Setup-Logbuch

Website für Kart (Leihkart, eigenes Kart) und Rennauto: Teams verwalten Veranstaltungen, Sessions, Runden, Stints und Setups. Fahrer vergleichen schnellste Runde und Konstanz und führen ein privates Logbuch.

- **Fachliches Konzept:** [Rundenzeiten-Logbuch-Konzept.md](Rundenzeiten-Logbuch-Konzept.md). Das ist die Quelle der Wahrheit für Anforderungen, Rollen und Datenmodell.
- **Arbeitsplan und Fortschritt:** [docs/ARBEITSPLAN.md](docs/ARBEITSPLAN.md). Nach jedem erledigten Teil abhaken.

## Technik

| Teil | Projekt | Inhalt |
|---|---|---|
| Server | `src/Rundenschmiede.Api` | ASP.NET Core Web-API (.NET 10), EF Core + SQLite, Identity (Cookie-Login). Liefert auch den Blazor-Client aus |
| Client | `src/Rundenschmiede.Client` | Blazor WebAssembly + MudBlazor 9, PWA |
| Gemeinsam | `src/Rundenschmiede.Shared` | Enums, DTOs (`Dtos/`), reine Rechenlogik (`Auswertung/`, `Import/`), offline im Client nutzbar |
| Tests | `tests/Rundenschmiede.Tests` | xUnit. `Infrastruktur/TestApp.cs` startet die API mit SQLite-In-Memory |

## Befehle

```bash
dotnet build                                   # alles bauen
dotnet test                                    # alle Tests
dotnet run --project src/Rundenschmiede.Api --launch-profile http   # http://localhost:5012 (API + Client)
dotnet ef migrations add <Name> -p src/Rundenschmiede.Api -o Data/Migrations   # Migration (lokales Tool, vorher: dotnet tool restore)
```

Paketversionen: Microsoft.* auf **10.0.15** (11.x braucht .NET 11, das ist nicht installiert). Keine Pakete mit bekannten Sicherheitslücken (NU1903) einchecken.

**Dev-Login** (Seed aus `appsettings.Development.json`): `admin@rundenschmiede.local` / `Admin1234!`. Ist Plattform-Admin und Org-Admin + Teamleiter der Demo-Organisation „Schmid Racing“.

## Vorhandene Bausteine (nutzen statt neu bauen)

| Baustein | Wo | Wofür |
|---|---|---|
| `Berechtigungen` | `Api/Auth/Berechtigungen.cs` | Alle Rechteprüfungen, z. B. `DarfVeranstaltungSehenAsync`, `DarfTeamRenndatenBearbeitenAsync`, `DarfSetupsBearbeitenAsync`, `SichtbareVeranstaltungenAsync(orgId)` |
| `Zeitformat` | `Shared/Zeitformat.cs` | ms formatieren und parsen, Abstände (`AbstandDeutsch` → „−0,3 s“) |
| `RundenParser` | `Shared/Import/` | Text/CSV → Runden + Fehlerliste |
| `StintVorschlag`, `Kennzahlen`, `Rangliste`, `BestzeitVergleich` | `Shared/Auswertung/` | Stint-Grenzen, Kennzahlen, Rangliste |
| `SetupLogik` | `Shared/Setup/` | Übernahme vom vorherigen Stint, Vorlage laden, Unterschiede |
| `AuswertungDienst` | `Api/Auswertung/` | Rangliste, Vergleich (Kandidaten, Auswahl), Stint-Vergleich mit Setup-Unterschieden, meine Veranstaltungen/Strecken/Fortschritt. „Dieselbe Veranstaltung“ = andere Teams derselben Org, gleiche Strecke, überlappender Zeitraum |
| `RenndatenDienst` | `Api/Renndaten/` | Fachlogik Veranstaltung/Session/Runden/Stints/Setup ohne Rechteprüfung, Besitzer Organisation **oder** Benutzer (für das Logbuch wiederverwenden). `RenndatenFehler` → ProblemDetails |
| `SetupFelderStart`, `SetupStartvorlage` | `Api/Data/`, `Shared/Setup/` | Startvorlage der Setup-Felder anlegen (`SicherstellenAsync(db, typ, orgId?, benutzerId?)`) |
| DTO-Verträge | `Shared/Dtos/*Dtos.cs` | Jede Datei hat oben einen Kommentarblock mit allen Endpunkten und Statuscodes. Client-Dienste bauen dagegen |
| `TestDaten` | `tests/.../Infrastruktur/TestDaten.cs` | `app.Benutzer("x").Rolle(team, TeamRolle.Fahrer).EinloggenAsync()`, `OrganisationAnlegenAsync`, `TeamAnlegenAsync`, `LesenAsync<T>()` |
| `TestDatenStammdaten`, `TestDatenRenndaten`, `TestDatenAuswertung` | `tests/.../Infrastruktur/` | Strecke, Fahrzeug, Setup-Feld/-Vorlage, Veranstaltung, Session, Runden, Stints anlegen. `RennSzenarioAsync()` liefert ein komplettes Szenario mit eingeloggten Konten je Rolle |
| Client-Dienste | `Client/Services/` | `AuthApi`, `AdminApi`, `OrganisationApi`, `StammdatenApi`, `RenndatenApi`, `RennAnzeige`, `AuswertungApi`, `AuswertungAnzeige`, `ApiErgebnis<T>`/`ApiAufruf`, `Zwischenablage`, `Anzeige` (Datum/Rollen-Texte) |
| `OrgAuswahl`, `AktuellerBenutzer`, `AuthZustand` | `Client/Services/` | Gewählte Organisation (Event `Geaendert`), Rollen, Login-Status. `<NurOrgAdmin>`-Komponente |
| Client-Komponenten | `Client/Components/` | `RundenVorschau` (gemeinsame Import-Vorschau, Parameter `Anfrage`/`WeitereQuellen` für CSV/Speedhive/OCR), `StintEinteilung`, `SetupWerteEditor`, `StintSetupEditor`, `SetupWerte` (gemeinsame Setup-Hilfen), `KennzahlenAnzeige`, `RennDialoge.OptionenAsync` (Vollbild am Handy). `Diagramme/` (MudChart gekapselt: `RundenverlaufDiagramm`, `FortschrittDiagramm`), `Auswertung/` (`VeranstaltungsWahl`, `RanglisteTabelle`, …) |
| Design-Bausteine | `Client/Components/Design/`, `wwwroot/css/rundenschmiede.css` | `<Seitenkopf Titel Oberzeile Unterzeile Aktionen>`, `<Karte Titel Aktionen Hervorgehoben>`, `<Kachel Beschriftung>`, `<Zeit Ms Art Groesse>` (52,184 mit Farblogik `ZeitArt`), `<ZeitAbstand Ms Praefix Farbig>` (−0,212). CSS-Klassen `rs-…` (`rs-card`, `rs-row`, `rs-btn`, `rs-btn--secondary`, `rs-input`, `rs-chip`, `rs-table`, `rs-label`, `rs-time`, `rs-kacheln`). `Zeitformat.Anzeige`/`AbstandAnzeige` für Zeiten mit Komma |
| Bildschirmfotos | `scripts/bildschirmfoto.mjs` | `node scripts/bildschirmfoto.mjs --url http://localhost:51xx --ziel <ordner> [--breite 390 --hoehe 844] [--ganz] --email admin@rundenschmiede.local --passwort Admin1234! "~=start" veranstaltungen`. Startseite als `~` (Git Bash schreibt `/` um). Bilder danach mit Read ansehen |
| Betrieb | `Api/Betrieb/`, `deploy/`, `scripts/` | Datenbank-Vorbereitung (WAL, Anbieter-Schalter), Health-Check `/api/health`, Rate-Limit für Login/Einladung/Reset. Anleitung: [docs/VEROEFFENTLICHEN.md](docs/VEROEFFENTLICHEN.md) |

DateTime wird zentral als UTC gespeichert und gelesen (Konverter im `AppDbContext`).

## Konventionen

**Sprache**
- Fachbegriffe und Bezeichner **deutsch** wie im Konzept (`Veranstaltung`, `Runde`, `ZeitMs`), in Bezeichnern ohne Umlaute (`Gueltig`, `Oeffentlich`)
- Oberflächentexte deutsch **mit** Umlauten

**Datenmodell** (`Api/Domain/Entities.cs`, `Api/Data/AppDbContext.cs`)
- Alle synchronisierten Tabellen erben von `SyncEntity` (Guid-Id, Version, GeaendertAm, Geloescht). Der DbContext setzt Version und Zeit automatisch, `Remove()` wird zu Soft Delete
- Gelöschte Datensätze filtert ein globaler Query-Filter. Für Sync und Wiederherstellen: `IgnoreQueryFilters()`
- Zeiten immer als **Millisekunden (int)**. Anzeige über `Zeitformat` in Shared
- Besitz: Organisation/Team **oder** Benutzer (privates Logbuch). Das private Logbuch sieht **niemand** außer dem Besitzer, auch kein Admin
- Ändert ein Subagent das Datenmodell, meldet er das. Die Migration legt der Orchestrator an, damit es keine parallelen Migrationen gibt

**API**
- Controller in `Api/Controllers`, Attribut-Routing, nur DTOs aus `Shared/Dtos` zurückgeben, **nie Entities**
- Routen:
  - `/api/auth/*`, `/api/einladungen/*`: Login und Einladungen
  - `/api/admin/*`: nur Plattform-Admin
  - `/api/organisationen/{orgId}/*`: Daten einer Organisation
  - `/api/logbuch/*`: privates Logbuch des eingeloggten Benutzers
  - `/api/strecken/*`: Strecken
  - `/api/ich/*`: persönliche Auswertung des eingeloggten Fahrers über alle Organisationen (Teamrennen + Logbuch)
- Rechte **immer** über den zentralen Berechtigungsdienst prüfen (`Api/Auth/`), nie verstreut im Controller nachbauen. Kein Zugriff: 404, wenn das Objekt fremd ist (Organisationen sehen sich nicht). 403, wenn man es sehen, aber nicht bearbeiten darf
- Fehler als `ProblemDetails` mit deutscher Meldung
- Gesperrte Organisation: Mitglieder haben keinen Zugriff mehr

**Client**
- Seiten in `Pages/<Bereich>/`, wiederverwendbare Teile in `Components/`
- API-Zugriff nur über typisierte Dienste in `Services/` (z. B. `AuthApi`, `TeamApi`), nicht direkt `HttpClient` in Seiten
- MudBlazor-Komponenten verwenden. Muss am Handy bedienbar sein (Rundenzeiten an der Strecke)
- Rechenlogik (Kennzahlen, Stint-Vorschlag, Parser) kommt aus Shared, nicht doppelt implementieren

**Design** ([docs/design/DESIGN.md](docs/design/DESIGN.md), Entwürfe in `docs/design/bildschirme/`)
- Nur dunkles Design. Farben nur über `--rs-*`-Variablen bzw. `RundenschmiedeTheme`, keine eigenen Farbwerte
- Überschriften und alle Rundenzeiten in Barlow Condensed (`<Zeit>`, `rs-time`), Text in Inter. Schriften liegen lokal in `wwwroot/fonts`, **kein Google Fonts**
- Zeiten mit Komma (`52,184`), Abstände mit Vorzeichen (`−0,212`). Lila = schnellste Runde im Feld, Grün = persönliche Bestzeit/schneller, Gelb = langsamer/ausstehend
- Seitenaufbau: `<Seitenkopf>`, darunter `<Karte>`s. Klickbare Elemente mindestens 44 px hoch. Keine Emojis, Icons als einfache Linien-SVGs
- `Color.Secondary` bei Texten wird grau (Hinweis), bei Knöpfen orange. Für Hinweise lieber `rs-label`
- Eigene Styles einer Komponente in `<Komponente>.razor.css` (Scoped CSS). Gemeinsame Styles (`app.css`, `rundenschmiede.css`) ändert nur der Orchestrator
- `.dc.html`-Entwürfe sind nur Vorlage für Aufbau, Abstände und Texte. Die Tags `<x-dc>`, `<sc-if>` usw. nie übernehmen

**Tests**
- Jede Rechte-Regel und jede Rechenfunktion bekommt Tests
- API-Tests mit `TestApp` (echte HTTP-Aufrufe, Cookies, temporäre SQLite-Datei mit eigener Verbindung pro Anfrage). Daten über `app.MitDb(...)` vorbereiten
- Vor neuen Test-Hilfen prüfen, ob es sie in `Infrastruktur/` schon gibt. Erweiterungsmethoden mit gleichem Namen in zwei Dateien brechen den Build (ist bei 2B/2C passiert)

## Zusammenarbeit (Orchestrator und Subagents)

- Arbeit läuft in Teilen laut `docs/ARBEITSPLAN.md`. Jeder Subagent bekommt einen klar abgegrenzten Teil und eigene Dateien
- Parallele Subagents arbeiten je in einem **eigenen Git-Worktree** unter `C:/rundenschmiede-wt/<Teil>` (Branch `teil-<Teil>`), damit sich parallele Builds nicht gegenseitig die `obj/`-Ordner sperren. Im Worktree zuerst `dotnet tool restore`. Zum Testen mit laufender App einen eigenen Port verwenden (`--urls http://localhost:51xx`) und nur den eigenen Prozess beenden. Die eingebaute Worktree-Isolation von Claude Code scheitert hier (Laufwerksbuchstabe `c:` vs. `C:`), daher legt der Orchestrator die Worktrees selbst an
- **Pro Teil genau ein Commit** im Worktree, wenn Build und alle Tests grün sind. Der Orchestrator prüft und übernimmt ihn per `git cherry-pick` auf `main`. Subagents pushen und mergen nie
- Commit-Nachrichten auf Deutsch: Erste Zeile `<Teil>: <was>` (z. B. `1A Login und Rollen: ...`), danach eine Liste der Änderungen, am Ende die Zeile `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`
- Keine Migrationen in Subagents (siehe Datenmodell). Modelländerungen im Abschlussbericht melden
