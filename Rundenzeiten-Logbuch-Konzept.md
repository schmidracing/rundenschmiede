# Projektkonzept: Rundenzeiten- und Setup-Logbuch

Stand: 30.11.2026 · Florian Schmid

## 1. Idee und Ziel

Eine **Website** für Kart (Leihkart und eigenes) und Rennauto, auf der Teams ihre Veranstaltungen, Sessions, Stints, Rundenzeiten und Setups verwalten. Fahrer sehen ihre Rennen, vergleichen sich bei **schnellster Runde** und **Konstanz**, führen ein eigenes Logbuch und können anderen folgen.

- **Zuerst** für mich und meine Teams, später für Freunde und andere Teams
- Technisch vorbereitet für mehrere Organisationen. Ein Verkauf ist nur eine Idee, keine Rechnungen oder Verträge geplant
- Läuft auf einem **externen Server** (kauft Papa), erreichbar im Browser am PC und am Handy

## 2. Technik

- **Blazor WebAssembly** (Oberfläche in HTML + C#) als normale Website im Browser. Am Handy kann man sie zusätzlich wie eine App auf den Startbildschirm legen (PWA). Das braucht man für den Offline-Modus.
- **ASP.NET Core Web-API** (C#) auf dem Server für Daten, Login und Synchronisation
- **Entity Framework Core**, zum Start **SQLite**. Die endgültige Datenbank wird entschieden, wenn der Server da ist (Linux: PostgreSQL, Windows: SQL Server)
- **Login:** ASP.NET Core Identity mit E-Mail und Passwort
- **Oberfläche:** MudBlazor, plus eine Diagramm-Bibliothek für Blazor
- **Code:** Git-Repo und Board in Azure DevOps (3HillsIT)

## 3. Organisationen und Rollen

Plattform → **Organisation** (Oberteam) → **Teams** → Mitglieder. Meine eigenen Teams sind meine Organisation. Organisationen sehen sich gegenseitig **nicht**.

| Rolle | Darf |
|---|---|
| **Plattform-Admin** (ich) | Organisationen anlegen und sperren, offizielle Strecken verwalten, Streckenvorschläge freigeben. Sieht **keine** Daten von Organisationen und keine privaten Logbücher |
| **Organisations-Admin** | Teams, Fahrer und Fahrzeuge anlegen, Mitglieder einladen, Teamleiter ernennen, alles in der Organisation bearbeiten |
| **Teamleiter** | Veranstaltungen, Sessions, Stints, Zeiten und Setups seines Teams anlegen und bearbeiten |
| **Mechaniker** | sieht alles in seinem Team, bearbeitet **nur Setups** bei Stints |
| **Fahrer** | sieht Veranstaltungen, in denen er gefahren ist, vergleicht sich mit allen Fahrern der Veranstaltung, eigenes Logbuch |

- Ein Konto kann in **mehreren Organisationen** sein, oben wählt man die Organisation aus
- Fahrer und Mechaniker können in mehreren Teams sein (mit seit/bis)

## 4. Konten und Login

- Konten gibt es **nur per Einladung**: Der Admin legt die E-Mail-Adresse an, der Eingeladene öffnet den Link und vergibt beim ersten Mal sein Passwort
- Jeder hat einen eindeutigen **Benutzernamen** (für Profilsuche und Folgen)
- Bis ein E-Mail-Dienst eingerichtet ist, wird der Einladungslink in der App angezeigt und manuell verschickt. „Passwort vergessen“ läuft bis dahin über den Admin

## 5. Renndaten

### 5.1 Aufbau

**Veranstaltung** (z. B. „Rennwochenende Wachauring“) → **Sessions** (Training, Qualifying, Rennen) → **Fahrzeuge** → **Runden** → **Stints**

- Session: Art, Datum, Wetter, Luft- und Asphalttemperatur, Notizen, Bestzeit des ganzen Feldes als Referenz
- Rundenzeiten werden **pro Fahrzeug** eingefügt, Runden können als ungültig markiert werden (Outlap, Box, Gelb, Dreher)
- Danach Aufteilung in **Stints**: Die App schlägt die Grenzen anhand der langsamen Boxenrunden vor, ich wähle pro Stint den Fahrer. Mehrere Stints sind auch beim Kart üblich
- In Version 1 nur Rundenzeiten, Sektorzeiten später (Datenmodell vorbereitet)

### 5.2 Fahrzeuge

| Typ | Felder | Setup |
|---|---|---|
| **Leihkart** | Bahn, Kartnummer | nein |
| **Eigenes Kart** | Name, Klasse (z. B. Rotax Max Junior), Chassis | ja |
| **Auto** | Name, Klasse, Modell | ja |

### 5.3 Setups

- **Setup pro Stint.** Es wird automatisch vom vorherigen Stint übernommen, man ändert nur, was anders ist
- Zusätzlich **Setup-Vorlagen** zum Laden, z. B. „Standard Regen“
- Felder kommen aus einer **erweiterbaren Vorlage pro Fahrzeugtyp**

| Kart (Start-Vorlage) | Auto (Start-Vorlage) |
|---|---|
| Reifendruck vorne/hinten (kalt und warm) | Luftdruck je Rad (kalt und warm) |
| Reifen: Marke, Mischung, Satz-Nr. | Reifen: Marke, Mischung, Satz-Nr. |
| Übersetzung: Ritzel/Kettenrad | Federn vorne/hinten |
| Hauptdüse/Vergaser | Dämpfer Zug/Druck |
| Spurbreite vorne/hinten | Stabilisator vorne/hinten |
| Sturz, Nachlauf, Spur | Sturz, Spur |
| Achse (hart/mittel/weich) | Fahrzeughöhe |
| Sitzposition | Bremsbalance, Flügel |

## 6. Import

Alle Wege landen in derselben Vorschau: Runden prüfen, ungültige markieren, Stints einteilen, Fahrer zuordnen, speichern.

| Quelle | So funktioniert es |
|---|---|
| **Text / CSV** | Zeiten einfügen (eine pro Zeile) oder Datei hochladen |
| **Speedhive (MYLAPS)** | Session-Link einfügen, die App holt die Runden über die Event-Results-API, ich wähle das eigene Fahrzeug aus der Liste. Vorher die Nutzungsbedingungen prüfen |
| **Foto vom Zettel** | Foto hochladen, Texterkennung (OCR) liest die Zeiten, Lesefehler in der Vorschau korrigieren. Dienst wird bei diesem Meilenstein gewählt |

## 7. Auswertung

| Kennzahl | Bedeutung |
|---|---|
| **Schnellste Runde** | beste gültige Runde |
| **Abstand** | zum Schnellsten der Auswahl bzw. zur Feld-Bestzeit, in s und % |
| **Ø beste 5 Runden** | zeigt, ob die Bestzeit ein Glücksgriff war |
| **Konstanz** | Standardabweichung der gültigen Runden, Ausreißer über 7 % der Bestzeit werden ignoriert (einstellbar) |
| **Runden im Fenster** | Anteil der Runden höchstens 0,5 s hinter der eigenen Bestzeit |

- **Vergleich beim Auto:** Fahrer im **selben Auto**. **Beim Kart:** auch mit anderen Teams derselben Veranstaltung
- Der Fahrer wählt selbst aus, mit wem er sich vergleicht
- Ansichten: Rangliste, Rundenverlauf als Diagramm, Stint-Vergleich mit Setup-Unterschieden, Fortschritt über die Saison
- **Persönliche Übersicht:** alle Strecken mit meiner Bestzeit, aus Logbuch und Teamrennen zusammen

## 8. Privates Logbuch und Strecken

- Jeder Fahrer hat ein **eigenes Logbuch** mit eigenen Fahrzeugen, Setups, Veranstaltungen, Sessions und Stints, aber nur für sich allein
- Das Logbuch gehört dem Fahrer persönlich, nicht der Organisation. Niemand sonst sieht es, auch der Admin nicht
- **Strecken:** offizielle Strecken (von mir) kann jeder auswählen. Eigene **private Strecken** sieht nur der Ersteller. Eine private Strecke kann **als offiziell vorgeschlagen** werden, ich gebe sie frei

## 9. Teilen

Geteiltes kann immer nur **angesehen** werden.

| Was | Mit wem | Zustimmung |
|---|---|---|
| Session aus dem privaten Logbuch | jeder Nutzer (Profilsuche) | keine |
| Stint aus einem Teamrennen | Mitglied derselben Organisation | keine |
| Stint aus einem Teamrennen | jemand außerhalb | **Teamleiter und Organisations-Admin** müssen zustimmen |

## 10. Profile und Folgen

- Profil **öffentlich oder privat**, Standard ist privat
- Öffentlichen Profilen kann man direkt folgen, privaten nur mit **Folge-Anfrage**
- Nur Sessions aus dem **privaten Logbuch** können öffentlich sein. Teamrennen nie (außer über Freigabe, siehe 9)
- **Setups** sind bei öffentlichen Sessions standardmäßig ausgeblendet, mit eigenem Schalter
- Vergleiche mit anderen nur auf **offiziellen Strecken**: Session neben Session, **Bestenliste pro Strecke** unter den Leuten, denen ich folge, immer mit Fahrzeugklasse

## 11. Offline und Synchronisation

- An der Strecke kann ohne Netz **alles eingetragen und geändert** werden: Veranstaltungen, Sessions, Zeiten, Stints, Setups, Fotos, Notizen
- Die Daten liegen lokal am Handy und werden automatisch hochgeladen, sobald Netz da ist. Danach kommen die vollen Auswertungen
- **Eigene Bestzeiten pro Strecke** sind am Handy gespeichert, damit man offline sofort sieht: „−0,3 s zur Bestzeit“
- **Konflikte beim Hochladen:**
  - Verschiedene Felder geändert: automatisch zusammenführen
  - Dasselbe Feld geändert: beide Werte zeigen, Vorschlag „neuere Änderung“, ich wähle
  - Woanders gelöscht, offline geändert: nachfragen, ob wiederherstellen

## 12. Datenmodell

Jede Tabelle, die synchronisiert wird, bekommt zusätzlich **Version**, **GeändertAm** und **Gelöscht** (nur als gelöscht markieren, nicht wirklich löschen). Zeiten als **Millisekunden**. Besitzer ist entweder eine Organisation oder ein Benutzer (privates Logbuch).

| Tabelle | Wichtige Felder |
|---|---|
| Benutzer | Id, Benutzername, E-Mail, ProfilOeffentlich, IstPlattformAdmin |
| Organisation | Id, Name, Gesperrt |
| OrgMitgliedschaft | BenutzerId, OrganisationId, IstOrgAdmin |
| Team | Id, OrganisationId, Name, Farbe |
| TeamMitglied | TeamId, BenutzerId, Rolle (Teamleiter/Mechaniker/Fahrer), Von, Bis |
| Fahrzeug | Id, OrganisationId oder BenutzerId, Typ, Name, Klasse, Kartnummer |
| SetupFeld | Id, Besitzer, Fahrzeugtyp, Name, Einheit, Reihenfolge |
| SetupVorlage + Werte | Id, FahrzeugId, Name, (FeldId, Wert) |
| Strecke | Id, Name, Ort, Variante, Länge, Offiziell, ErstelltVon, Vorgeschlagen |
| Veranstaltung | Id, TeamId oder BenutzerId, Name, StreckeId, Von, Bis |
| Session | Id, VeranstaltungId, Art, Datum, Wetter, Temperaturen, FeldBestzeitMs, Oeffentlich |
| SessionFahrzeug | Id, SessionId, FahrzeugId |
| Runde | Id, SessionFahrzeugId, Nummer, ZeitMs, Gueltig |
| Stint | Id, SessionFahrzeugId, VonRunde, BisRunde, FahrerBenutzerId |
| StintSetupWert | StintId, FeldId, Wert |
| Freigabe | Id, Objekt (Session/Stint), MitBenutzerId, Status, OkTeamleiter, OkOrgAdmin |
| Folgen | FolgerId, GefolgtId, Status (angefragt/aktiv) |
| Einladung | Id, E-Mail, OrganisationId, Rolle, Token, Ablauf |

## 13. Fahrplan

**Schritt 0: Vorbereitung**

- [ ] Projekt und Repo in Azure DevOps anlegen
- [ ] Blazor-WebAssembly-Projekt + Web-API + SQLite + Entity Framework aufsetzen
- [ ] 3 bis 4 Hauptseiten grob skizzieren

**Meilenstein 1: Organisation, Rollen, Login**

- [ ] Login mit E-Mail und Passwort, Einladungslink mit Passwort setzen
- [ ] Organisationen, Teams, Mitglieder, Rollen
- [ ] Rechte prüfen (wer darf was), am besten mit Tests

**Meilenstein 2: Renndaten**

- [ ] Fahrzeuge (Leihkart, Kart, Auto), offizielle Strecken
- [ ] Veranstaltung → Session → Fahrzeug
- [ ] Zeiten als Text einfügen, Runden ungültig markieren
- [ ] Stints mit Vorschlag der Grenzen, Fahrer zuordnen
- [ ] Setup-Felder, Setup pro Stint mit Übernahme, Vorlagen

**Meilenstein 3: Auswertung (ab hier fürs Team nutzbar)**

- [ ] Kennzahlen, Rangliste, Rundenverlauf, Stint-/Setup-Vergleich
- [ ] Fahreransicht: meine Veranstaltungen, mit wem vergleichen
- [ ] Persönliche Streckenübersicht mit Bestzeiten
- [ ] **Auf Papas Server veröffentlichen** und im Team testen

**Meilenstein 4: Privates Logbuch**

- [ ] Eigene Fahrzeuge, Setups, Veranstaltungen, Sessions
- [ ] Private Strecken, Streckenvorschlag

**Meilenstein 5: Import**

- [ ] CSV-Import
- [ ] Speedhive-Import (Nutzungsbedingungen vorher prüfen)
- [ ] Foto-Import mit OCR

**Meilenstein 6: Offline**

- [ ] Installierbare Web-App (PWA), lokale Speicherung am Handy
- [ ] Automatisches Hochladen mit Konfliktprüfung
- [ ] Bestzeiten offline

**Meilenstein 7: Teilen**

- [ ] Teilen aus dem Logbuch, innerhalb der Organisation, nach außen mit doppelter Zustimmung

**Meilenstein 8: Sozial**

- [ ] Profile öffentlich/privat, Folgen und Anfragen
- [ ] Öffentliche Sessions, Vergleich, Bestenliste pro Strecke

## 14. Bewusst auf später verschoben

- [ ] E-Mail-Dienst für Einladungen und „Passwort vergessen“
- [ ] Endgültige Datenbank, sobald der Server da ist
- [ ] OCR-Dienst für den Foto-Import
- [ ] Sektorzeiten
- [ ] Verkauf an andere Teams
