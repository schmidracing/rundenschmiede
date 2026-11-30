# Rundenschmiede – Logo-Dateien

| Datei | Wofür |
|---|---|
| `rundenschmiede-logo-dunkel.svg` / `.png` | Logo mit Schriftzug auf dunklem Hintergrund (z. B. Menü, Login) |
| `rundenschmiede-logo-hell.svg` / `.png` | Logo mit Schriftzug auf hellem Hintergrund (z. B. Dokumente) |
| `rundenschmiede-bildmarke.svg` | Nur der Amboss, für dunkle Hintergründe |
| `rundenschmiede-bildmarke-hell.svg` | Nur der Amboss, für helle Hintergründe |
| `app-icon-dunkel.svg`, `app-icon-orange.svg` | App-Icon (512 × 512) |
| `favicon.svg`, `favicon-32.png` | Icon im Browser-Tab |
| `apple-touch-icon.png` (180), `icon-192.png`, `icon-512.png` | Icons für Handy-Startbildschirm / PWA |

Die Karos auf dem Amboss sind echte Löcher, der Hintergrund scheint also durch. Der Schriftzug ist in Pfade umgewandelt, man braucht die Schrift nicht installiert.

## Farben

| Name | Hex |
|---|---|
| Funkenorange (Akzent) | `#FF5A1F` |
| Schmiedeschwarz (Hintergrund) | `#0E0F11` |
| Stahl (Flächen) | `#2A2E35` |
| Bestzeit-Lila (schnellste Runde) | `#B57BFF` |
| PB-Grün (persönliche Bestzeit) | `#3DDC84` |

Schriften: **Barlow Condensed** (Überschriften, Rundenzeiten) und **Inter** (Text), beide von Google Fonts.

## Einbau in Blazor

Dateien nach `wwwroot/img/` kopieren und in `wwwroot/index.html` im `<head>` ergänzen:

```html
<link rel="icon" type="image/svg+xml" href="img/favicon.svg">
<link rel="icon" type="image/png" sizes="32x32" href="img/favicon-32.png">
<link rel="apple-touch-icon" href="img/apple-touch-icon.png">
```

Für die installierbare Web-App in `manifest.webmanifest` `icon-192.png` und `icon-512.png` eintragen.
