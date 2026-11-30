// Bildschirmfotos der laufenden App mit Edge/Chrome im Hintergrund (ohne zusätzliche Pakete, Node 22+).
// Loggt sich optional ein, wartet bis Blazor fertig ist und speichert je Seite ein PNG.
//
// Aufruf:
//   node scripts/bildschirmfoto.mjs --url http://localhost:5190 --ziel <ordner> [--breite 1440] [--hoehe 900] [--ganz]
//        [--email admin@rundenschmiede.local --passwort Admin1234!] seite1 seite2=name ...
// Beispiel:
//   node scripts/bildschirmfoto.mjs --url http://localhost:5190 --ziel C:/temp/fotos --email admin@rundenschmiede.local --passwort Admin1234! / veranstaltungen fahrzeuge
//   node scripts/bildschirmfoto.mjs --url http://localhost:5190 --ziel C:/temp/fotos --breite 390 --hoehe 844 login
// Eine Seite „pfad=name“ speichert als name.png, sonst wird der Pfad zum Dateinamen. Startseite: „~“ (Git Bash schreibt „/“ in einen Windows-Pfad um).

import { spawn } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const args = process.argv.slice(2);
const opt = { url: 'http://localhost:5012', ziel: '.', breite: 1440, hoehe: 900, ganz: false, email: null, passwort: null };
const seiten = [];
for (let i = 0; i < args.length; i++) {
  const a = args[i];
  if (a === '--ganz') opt.ganz = true;
  else if (a.startsWith('--')) opt[a.slice(2)] = args[++i];
  else seiten.push(a);
}
if (seiten.length === 0) seiten.push('~');
mkdirSync(opt.ziel, { recursive: true });

const browser = [
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  '/usr/bin/google-chrome', '/usr/bin/chromium',
].find(existsSync);
if (!browser) throw new Error('Kein Edge/Chrome gefunden.');

const port = 9300 + Math.floor(Math.random() * 500);
const profil = mkdtempSync(join(tmpdir(), 'rs-foto-'));
const prozess = spawn(browser, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--no-first-run',
  `--remote-debugging-port=${port}`, `--user-data-dir=${profil}`, 'about:blank'], { stdio: 'ignore' });

const warte = (ms) => new Promise((r) => setTimeout(r, ms));

async function ziel() {
  for (let i = 0; i < 100; i++) {
    try {
      const liste = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
      const seite = liste.find((t) => t.type === 'page');
      if (seite) return seite.webSocketDebuggerUrl;
    } catch { /* Browser startet noch */ }
    await warte(100);
  }
  throw new Error('Browser antwortet nicht.');
}

const ws = new WebSocket(await ziel());
await new Promise((r) => ws.addEventListener('open', r, { once: true }));
let naechsteId = 1;
const offen = new Map();
ws.addEventListener('message', (e) => {
  const m = JSON.parse(e.data);
  if (m.id && offen.has(m.id)) { offen.get(m.id)(m); offen.delete(m.id); }
});
const cdp = (method, params = {}) => new Promise((resolve, reject) => {
  const id = naechsteId++;
  offen.set(id, (m) => (m.error ? reject(new Error(`${method}: ${m.error.message}`)) : resolve(m.result)));
  ws.send(JSON.stringify({ id, method, params }));
});
const auswerten = async (ausdruck) =>
  (await cdp('Runtime.evaluate', { expression: ausdruck, awaitPromise: true, returnByValue: true })).result.value;

// Wartet, bis Blazor gerendert hat (Lade-Kreis weg) und keine Ladeanzeige mehr sichtbar ist.
async function warteBisFertig() {
  for (let i = 0; i < 150; i++) {
    const fertig = await auswerten(`(() => {
      const app = document.getElementById('app');
      if (!app || app.querySelector('.loading-progress')) return false;
      return !document.querySelector('.mud-progress-circular, .mud-progress-linear, .wird-geladen');
    })()`).catch(() => false);
    if (fertig) { await warte(400); return; }
    await warte(200);
  }
}

try {
  await cdp('Page.enable');
  await cdp('Runtime.enable');
  await cdp('Emulation.setDeviceMetricsOverride', {
    width: Number(opt.breite), height: Number(opt.hoehe), deviceScaleFactor: 1, mobile: Number(opt.breite) < 600,
  });

  await cdp('Page.navigate', { url: opt.url });
  await warteBisFertig();

  if (opt.email) {
    const status = await auswerten(`fetch('/api/auth/login', { method: 'POST', credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: ${JSON.stringify(opt.email)}, passwort: ${JSON.stringify(opt.passwort ?? '')} }) }).then(r => r.status)`);
    if (status !== 200) throw new Error(`Login fehlgeschlagen (HTTP ${status}).`);
  }

  for (const eintrag of seiten) {
    const [pfad, name] = eintrag.split('=');
    const sauber = pfad === '~' ? '' : pfad.replace(/^\//, '');
    await cdp('Page.navigate', { url: `${opt.url.replace(/\/$/, '')}/${sauber}` });
    await warte(300);
    await warteBisFertig();
    const datei = join(opt.ziel, `${name ?? (sauber.replace(/[\/?=&]+/g, '_') || 'start')}.png`);
    const params = { format: 'png' };
    if (opt.ganz) {
      const h = await auswerten('Math.max(document.documentElement.scrollHeight, document.body.scrollHeight)');
      params.clip = { x: 0, y: 0, width: Number(opt.breite), height: h, scale: 1 };
      params.captureBeyondViewport = true;
    }
    const { data } = await cdp('Page.captureScreenshot', params);
    writeFileSync(datei, Buffer.from(data, 'base64'));
    console.log(datei);
  }
} finally {
  ws.close();
  prozess.kill();
  await warte(300);
  try { rmSync(profil, { recursive: true, force: true }); } catch { /* egal */ }
}
