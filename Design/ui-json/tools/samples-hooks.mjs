// Variant that sets the .is-* test hook classes. Kept to show that the hooks rank lower than the real states.
// Records computed values of each part of ds-button, for each state, in headless Edge (CDP).
// The output is for tests only. Unity never builds from it.
// Also writes one PNG of the button for each state, and the screen capture.
// Run: node samples.mjs
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, '..', 'out');
const shots = join(here, '..', 'captures', 'html-hooks');
mkdirSync(shots, { recursive: true });
const EDGE = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const PORT = 9334;
const PAGE = pathToFileURL(join(here, '..', '..', 'button-spike', 'screen.html')).href;
const STATES = { normal: null, hover: 'is-hover', active: 'is-pressed', 'focus-visible': 'is-focus', disabled: 'is-disabled', 'active+focus-visible': 'is-pressed is-focus' };

const edge = spawn(EDGE, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
  `--remote-debugging-port=${PORT}`, `--user-data-dir=${join(tmpdir(), 'edge-ui-json')}`, '--window-size=1920,1080', 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
let targets;
for (let i = 0; i < 50 && !targets; i++) { try { targets = await (await fetch(`http://127.0.0.1:${PORT}/json/list`)).json(); } catch { await sleep(200); } }
const ws = new WebSocket(targets.find(t => t.type === 'page').webSocketDebuggerUrl);
await new Promise(r => ws.addEventListener('open', r, { once: true }));
let nextId = 1; const waiting = new Map(); const events = [];
ws.addEventListener('message', m => { const msg = JSON.parse(m.data); if (msg.id && waiting.has(msg.id)) { waiting.get(msg.id)(msg); waiting.delete(msg.id); } else if (msg.method) events.push(msg.method); });
const send = (method, params = {}) => { const id = nextId++; ws.send(JSON.stringify({ id, method, params })); return new Promise((ok, fail) => waiting.set(id, msg => msg.error ? fail(new Error(`${method}: ${msg.error.message}`)) : ok(msg.result))); };
const js = async expression => { const r = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(JSON.stringify(r.exceptionDetails)); return r.result.value; };

await send('Page.enable');
await send('Emulation.setDeviceMetricsOverride', { width: 1920, height: 1080, deviceScaleFactor: 1, mobile: false });
await send('Page.navigate', { url: `${PAGE}?export=screen` });
while (!events.includes('Page.loadEventFired')) await sleep(50);
await js('document.fonts.ready.then(() => true)');

const READ = `(() => {
  const b = document.querySelector('.ds-button');
  const face = b.querySelector('.ds-button__face'), label = b.querySelector('.ds-button__label');
  const R = b.getBoundingClientRect();
  const rel = el => { const r = el.getBoundingClientRect(); return [r.x - R.x, r.y - R.y, r.width, r.height]; };
  const cs = (el, p) => getComputedStyle(el, p);
  const bf = cs(b, '::before');
  return {
    root: { box: [R.x, R.y, R.width, R.height], color: cs(b).color, 'font-size': cs(b).fontSize, 'letter-spacing': cs(b).letterSpacing, 'text-transform': cs(b).textTransform, 'font-weight': cs(b).fontWeight },
    before: { box: [parseFloat(bf.left), R.height - parseFloat(bf.bottom) - parseFloat(bf.height), R.width - parseFloat(bf.left) - parseFloat(bf.right), parseFloat(bf.height)], background: bf.backgroundColor, radius: bf.borderTopLeftRadius },
    face: { box: rel(face), 'background-image': cs(face).backgroundImage, 'box-shadow': cs(face).boxShadow, filter: cs(face).filter, radius: cs(face).borderTopLeftRadius, 'animation-name': cs(face).animationName, 'animation-duration': cs(face).animationDuration },
    label: { box: rel(label), color: cs(label).color },
  };
})()`;

const samples = { page: 'button-spike/screen.html', component: 'ds-button', states: {} };
for (const [state, cls] of Object.entries(STATES)) {
  await js(`(() => { const b = document.querySelector('.ds-button'); b.className = 'ds-button' + (${JSON.stringify(cls)} ? ' ' + ${JSON.stringify(cls)} : ''); return true; })()`);
  await sleep(300); // the press animation is 80 ms
  samples.states[state] = await js(READ);
  const [x, y, w, h] = samples.states[state].root.box;
  const png = await send('Page.captureScreenshot', { format: 'png', clip: { x, y, width: w, height: h, scale: 1 } });
  writeFileSync(join(shots, `button-${state}.png`), Buffer.from(png.data, 'base64'));
}
await js(`document.querySelector('.ds-button').className = 'ds-button'`);
await sleep(100);
const screen = await send('Page.captureScreenshot', { format: 'png' });
writeFileSync(join(shots, 'screen.png'), Buffer.from(screen.data, 'base64'));

writeFileSync(join(out, 'samples-hooks.json'), JSON.stringify(samples, null, 2) + '\n');
console.log(`states ${Object.keys(samples.states).length}, box ${samples.states.normal.root.box.join(' ')}`);
ws.close(); edge.kill();
