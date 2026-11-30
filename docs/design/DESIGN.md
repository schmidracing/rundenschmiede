# Rundenschmiede – Design-Übergabe

Dieses Paket beschreibt, wie die bestehende App aussehen soll. Die Funktionen sind schon gebaut, es geht nur ums Aussehen.

## Inhalt

- `rundenschmiede.css` – Farben, Schriften und Bausteine als CSS-Variablen und Klassen (`rs-…`). Bitte als Grundlage verwenden, keine eigenen Farbwerte erfinden.
- `logo/` – alle Logo-Dateien und Icons (siehe `logo/README.md`)
- `bildschirme/` – die Entwürfe für jede Seite als HTML

## Wichtig zu den Dateien in `bildschirme/`

Die `.dc.html`-Dateien kommen aus einem Design-Werkzeug. Sie enthalten eigene Tags wie `<x-dc>`, `<dc-import>`, `<sc-if>`, `<sc-for>` und `{{…}}`-Platzhalter. **Diese Tags nicht übernehmen.** Die Dateien sind eine **Vorlage für Aufbau, Abstände, Farben und Texte**. Nachbauen mit Blazor-Komponenten und den Klassen aus `rundenschmiede.css`.

- `<dc-import name="Nav">` = gemeinsames Menü (`Nav.dc.html`), in Blazor als Layout-Komponente
- `<dc-import name="NavFuss">` = unterer Teil des Menüs (Profil, Abmelden, Version), immer ganz unten links
- Namen, Zeiten und Zahlen sind Beispieldaten, echte Daten kommen aus der App
- Werte in eckigen Klammern wie `[Deine Organisation]` sind Platzhalter

## Welche Datei gehört zu welcher Seite

| Entwurf | Seite in der App |
|---|---|
| `Nav.dc.html`, `NavFuss.dc.html` | Hauptlayout mit Menü links |
| `Login.dc.html` | Anmelden + Einladung annehmen (Passwort setzen) |
| `Uebersicht.dc.html` | Startseite. Block rechts oben je nach Rolle: Teamleiter „Zu erledigen“, Fahrer „Neu für dich“ |
| `Veranstaltungen.dc.html` | Liste der Veranstaltungen mit Sessions |
| `Dashboard.dc.html` | Session-Auswertung (Rangliste, Rundenverlauf, Stints & Setup) |
| `Erfassen.dc.html` | Zeiten einfügen, Stints einteilen, Fahrer zuordnen |
| `Teams.dc.html` | Teams, Mitglieder, Rollen, Einladungslink |
| `Fahrzeuge.dc.html` | Fahrzeuge und Setup pro Stint |
| `Strecken.dc.html` | Offizielle und private Strecken |
| `Logbuch.dc.html` | Privates Logbuch mit Sichtbarkeit |
| `Profil.dc.html` | Profil, Sichtbarkeit, Bestzeiten, Bestenliste, Folge-Anfragen |
| `Freigaben.dc.html` | Teilen-Anfragen mit doppelter Zustimmung |
| `Admin.dc.html` | Plattform-Admin |
| `Strecke.dc.html` | Handy-Ansicht: Zeiten an der Strecke erfassen (390 px breit) |
| `Konflikt.dc.html` | Handy-Ansicht: Synchronisations-Konflikt |

## Regeln

- Dunkles Design, Hintergrund `--rs-bg`, Karten `--rs-surface`
- Überschriften und alle Rundenzeiten in **Barlow Condensed**, Text in **Inter**
- Rundenzeiten mit Komma: `52,184`, Abstände mit Vorzeichen: `−0,212` / `+0,282`
- Farblogik bei Zeiten: Lila = schnellste Runde im Feld, Grün = persönliche Bestzeit oder schneller, Gelb = langsamer bzw. ausstehend
- Klickbare Elemente mindestens 44 px hoch, echte `<button>`, `<a>`, `<input>` mit `<label>`
- Menü: Menü-Punkt der aktuellen Seite mit orangem Strich links (`.rs-nav-link.active`)
- Am Handy (schmal) steht das Menü über dem Inhalt, Tabellen scrollen waagrecht
- Keine Emojis, Icons als einfache Linien-SVGs
