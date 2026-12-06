// Records computed values of each part of ds-button, for each state, in headless Edge (CDP).
// The output is for tests only. Unity never builds from it.
// Also writes one PNG of the button for each state, and the screen capture.
// Run: node samples.mjs [--theme mint]   (default: no data-theme; writes samples.json and captures/html)
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, '..', 'out');
const ti = process.argv.indexOf('--theme');
const theme = ti > 0 ? process.argv[ti + 1] : 'default';
const suffix = theme === 'default' ? '' : `-${theme}`;
const shots = join(here, '..', 'captures', `html${suffix}`);
mkdirSync(shots, { recursive: true });
const EDGE = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const PORT = 9334;
const PAGE = pathToFileURL(join(here, '..', '..', 'button-spike', 'screen.html')).href;
// Real states: CDP forces :hover, :active and :focus-visible; disabled is the real attribute. No test hook classes.
const STATES = { normal: [], hover: ['hover'], active: ['active'], 'focus-visible': ['focus-visible'], disabled: ['disabled'], 'active+focus-visible': ['active', 'focus-visible'] };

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
if (theme !== 'default') await js(`document.documentElement.dataset.theme = '${theme}'`);
await js('document.fonts.ready.then(() => true)');
await send('DOM.enable'); await send('CSS.enable');
const { root: doc } = await send('DOM.getDocument');
const { nodeId: btnNode } = await send('DOM.querySelector', { nodeId: doc.nodeId, selector: '.ds-button' });

const READ = `(() => {
  const b = document.querySelector('.ds-button');
  const face = b.querySelector('.ds-button__face'), label = b.querySelector('.ds-button__label');
  const R = b.getBoundingClientRect();
  const rel = el => { const r = el.getBoundingClientRect(); return [r.x - R.x, r.y - R.y, r.width, r.height]; };
  const cs = (el, p) => getComputedStyle(el, p);
  const bf = cs(b, '::before');
  return {
    root: { box: [R.x, R.y, R.width, R.height], color: cs(b).color, 'font-size': cs(b).fontSize, 'letter-spacing': cs(b).letterSpacing, 'text-transform': cs(b).textTransform, 'font-weight': cs(b).fontWeight },
    lip: { box: [parseFloat(bf.left), R.height - parseFloat(bf.bottom) - parseFloat(bf.height), R.width - parseFloat(bf.left) - parseFloat(bf.right), parseFloat(bf.height)], background: bf.backgroundColor, radius: bf.borderTopLeftRadius },
    face: { box: rel(face), 'background-image': cs(face).backgroundImage, 'box-shadow': cs(face).boxShadow, filter: cs(face).filter, radius: cs(face).borderTopLeftRadius, 'animation-name': cs(face).animationName, 'animation-duration': cs(face).animationDuration },
    label: { box: rel(label), color: cs(label).color },
  };
})()`;

const samples = { page: 'button-spike/screen.html', component: 'ds-button', theme, states: {} };
for (const [state, list] of Object.entries(STATES)) {
  await send('CSS.forcePseudoState', { nodeId: btnNode, forcedPseudoClasses: list.filter(x => x !== 'disabled') });
  await js(`document.querySelector('.ds-button').disabled = ${list.includes('disabled')}`);
  await sleep(300); // the press animation is 80 ms
  samples.states[state] = await js(READ);
  const [x, y, w, h] = samples.states[state].root.box;
  const png = await send('Page.captureScreenshot', { format: 'png', clip: { x, y, width: w, height: h, scale: 1 } });
  writeFileSync(join(shots, `button-${state}.png`), Buffer.from(png.data, 'base64'));
}
await send('CSS.forcePseudoState', { nodeId: btnNode, forcedPseudoClasses: [] });
await js(`document.querySelector('.ds-button').disabled = false`);
await sleep(100);
const screen = await send('Page.captureScreenshot', { format: 'png' });
writeFileSync(join(shots, 'screen.png'), Buffer.from(screen.data, 'base64'));

writeFileSync(join(out, `samples${suffix}.json`), JSON.stringify(samples, null, 2) + '\n');
console.log(`theme ${theme}, states ${Object.keys(samples.states).length}, box ${samples.states.normal.root.box.join(' ')}`);
ws.close(); edge.kill();
