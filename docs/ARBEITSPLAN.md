# Arbeitsplan

Umsetzung von [Rundenzeiten-Logbuch-Konzept.md](../Rundenzeiten-Logbuch-Konzept.md). Jede Phase besteht aus Teilen. Teile in derselben Phase laufen **parallel** als eigene Subagents, weil sie verschiedene Dateien bearbeiten. Nach jedem Teil gibt es einen Commit.

Legende: `[x]` erledigt · `[ ]` offen · *(Agent X)* = zuständiger Subagent

## Phase 0: Grundlage (Orchestrator)

- [x] .gitignore, CLAUDE.md, dieser Plan
- [x] Solution: Api (Web-API, hostet Client), Client (Blazor WASM + MudBlazor + PWA), Shared, Tests
- [x] Datenmodell aus Konzept Kap. 12 als EF-Entities, SyncEntity (Version, GeaendertAm, Soft Delete), erste Migration
- [x] Test-Infrastruktur (`TestApp` mit SQLite-In-Memory)
- [x] Vertrag Login/Einladung (`Shared/Dtos/AuthDtos.cs`)

## Phase 1: Login, Rechenkern, Oberflächen-Gerüst (parallel)

- [x] **1A Backend Login und Rollen** *(Agent Backend-Auth)*: Login/Logout/Ich, Einladungen (Link anzeigen statt E-Mail, Passwort setzen), Plattform-Admin (Organisationen anlegen/sperren, Seed des ersten Admins), Org-Admin (Teams, Mitglieder, Rollen mit seit/bis, Einladungen, Teamleiter ernennen), zentraler Berechtigungsdienst, Tests für jede Rechte-Regel *(MS1)*
- [x] **1B Rechenkern in Shared** *(Agent Rechenkern)*: Zeitformat/Parser, Text-/CSV-Rundenparser, Stint-Grenzen-Vorschlag (Boxenrunden), Kennzahlen (Bestzeit, Abstand s/%, Ø beste 5, Konstanz mit Ausreißer-Grenze, Runden im Fenster), Setup-Übernahme/Diff, Tests *(MS2, MS3, MS5)*
- [x] **1C Client-Gerüst** *(Agent Client-Shell)*: Layout + Navigation (Handy-tauglich), Auth-State, Login-Seite, Einladung annehmen, Organisations-Auswahl oben, Skizzen der Hauptseiten *(Schritt 0, MS1)*

## Phase 2: Verwaltung und Renndaten-Backend (parallel)

- [x] **2A Client Verwaltung** *(Agent Client-Verwaltung)*: Plattform-Admin-Seiten, Org-Admin-Seiten (Teams, Mitglieder, Rollen, Einladungen) *(MS1)*
- [x] **2B Backend Stammdaten** *(Agent Backend-Stammdaten)*: Fahrzeuge (Leihkart/Kart/Auto), offizielle Strecken (+ Seed), Setup-Felder mit Startvorlagen pro Fahrzeugtyp, Setup-Vorlagen *(MS2)*
- [x] **2C Backend Renndaten** *(Agent Backend-Renndaten)*: Veranstaltung → Session → Fahrzeug, Runden per Text einfügen, ungültig markieren, Stints mit Vorschlag und Fahrer, Setup pro Stint mit Übernahme vom vorherigen Stint *(MS2)*

## Phase 3: Renndaten-Oberfläche und Auswertungs-Backend (parallel)

- [x] **3A Client Stammdaten** *(Agent Client-Stammdaten)*: Fahrzeuge, Strecken, Setup-Felder, Setup-Vorlagen *(MS2)*
- [x] **3B Client Renndaten** *(Agent Client-Renndaten)*: Veranstaltungen, Sessions, Zeiten einfügen + Vorschau, Stint-Einteilung, Setup pro Stint *(MS2)*
- [x] **3C Backend Auswertung** *(Agent Backend-Auswertung)*: Rangliste, Rundenverlauf, Stint-/Setup-Vergleich, Fahreransicht (meine Veranstaltungen, Vergleichsauswahl), persönliche Streckenübersicht *(MS3)*

## Phase 4: Auswertungs-Oberfläche und Veröffentlichung

- [x] **4A Client Auswertung** *(Agent Client-Auswertung)*: Rangliste, Diagramm Rundenverlauf, Stint-Vergleich mit Setup-Unterschieden, Saison-Fortschritt, meine Strecken *(MS3)*
- [x] **4B Veröffentlichung** *(Agent Veröffentlichung)*: Anleitung zum Veröffentlichen auf Papas Server (Linux/Windows), Produktions-Einstellungen *(MS3)*
- [x] **4C Setup-Editor zusammenführen** *(Agent Client-Aufräumen)*: StintSetupEditor (3B) nutzt SetupWerteEditor (3A), doppelte Logik entfernen

**Prüfpunkt mit Florian:** Ab hier ist die App fürs Team nutzbar. Vor den nächsten Phasen gemeinsam testen.

- [x] Eigenes Passwort ändern (Wunsch aus dem Prüfpunkt)

## Phase D: Design (Entwurf in `docs/design/`)

- [x] **D0 Grundlage** *(Orchestrator)*: Farben/Schriften (lokal), Logos und Icons, nur dunkles Design, MudBlazor-Theme, Layout mit Menü links und Fuß, Bausteine `Components/Design/`, `Zeitformat.Anzeige`, Bildschirmfoto-Skript
- [ ] **D1 Konto und Übersicht** *(Agent Design-Konto)*: Login, Einladung, Passwort, Übersicht (Startseite), Seite nicht gefunden
- [ ] **D2 Renndaten** *(Agent Design-Renndaten)*: Veranstaltungen, Veranstaltung, Session mit Zeiten erfassen, Stints, Setup pro Stint
- [ ] **D3 Auswertung** *(Agent Design-Auswertung)*: Session-Auswertung (Dashboard), Vergleich, Stint-Vergleich, Meine Auswertung, Diagramme
- [ ] **D4 Verwaltung und Stammdaten** *(Agent Design-Verwaltung)*: Teams & Fahrer, Einladungen, Fahrzeuge & Setups, Strecken, Plattform-Admin

Entwürfe für spätere Phasen: `Logbuch`, `Strecke` (Handy an der Strecke) → Phase 5/6, `Konflikt` → Phase 6, `Profil`, `Freigaben` → Phase 7.

## Phase 5: Privates Logbuch und Import (parallel)

- [ ] **5A Privates Logbuch** *(MS4)*: eigene Fahrzeuge, Setups, Veranstaltungen, Sessions, private Strecken, Streckenvorschlag + Freigabe durch Plattform-Admin
- [ ] **5B Import** *(MS5)*: CSV-Datei-Upload, Speedhive (vorher Nutzungsbedingungen prüfen), Foto/OCR (Dienst wählen)

## Phase 6: Offline *(MS6)*

- [ ] PWA installierbar, lokale Speicherung (IndexedDB), Sync-Endpunkte mit Version/GeaendertAm
- [ ] Automatisches Hochladen mit Konfliktprüfung (Felder zusammenführen, gleiches Feld: Auswahl, gelöscht vs. geändert: wiederherstellen?)
- [ ] Bestzeiten pro Strecke offline

## Phase 7: Teilen und Sozial (parallel) *(MS7, MS8)*

- [ ] Teilen aus Logbuch, innerhalb der Organisation, nach außen mit Zustimmung von Teamleiter und Org-Admin
- [ ] Profile öffentlich/privat, Folgen und Anfragen, öffentliche Sessions, Bestenliste pro offizieller Strecke

## Bewusst später (Konzept Kap. 14)

E-Mail-Dienst · endgültige Datenbank (PostgreSQL/SQL Server) · OCR-Dienst · Sektorzeiten (Modell vorbereitet) · Verkauf
