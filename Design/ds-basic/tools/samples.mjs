// Records computed values of the sample page in headless Edge (CDP), for each theme:
//   tokens: the computed value of each --prim, --sem, --type and --surface variable
//   instances: for each instance and state, the root and each part (boxes, colors, fonts)
// Also writes one PNG for each instance and state, and one PNG of the page.
// The output is for tests only. Unity never builds from it.
// Run: node samples.mjs   (writes out/samples-<theme>.json and captures/html-<theme>/)
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, '..', 'out');
const THEMES = ['light', 'dark'];
const EDGE = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const PORT = 9335;
const PAGE = pathToFileURL(join(here, '..', 'pages', 'samples.html')).href;
// CDP forces :hover, :active and :focus-visible. disabled is the real attribute.
const BUTTON_STATES = { normal: [], hover: ['hover'], active: ['active'], 'focus-visible': ['focus-visible'], disabled: ['disabled'], 'active+focus-visible': ['active', 'focus-visible'] };
const STATES = { 'ds-button': BUTTON_STATES, 'ds-title-bar': { normal: [] } };

const edge = spawn(EDGE, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
  `--remote-debugging-port=${PORT}`, `--user-data-dir=${join(tmpdir(), 'edge-ds-basic')}`, '--window-size=1280,720', 'about:blank'], { stdio: 'ignore' });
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
await send('Emulation.setDeviceMetricsOverride', { width: 1280, height: 720, deviceScaleFactor: 1, mobile: false });
await send('Page.navigate', { url: PAGE });
while (!events.includes('Page.loadEventFired')) await sleep(50);
await js('document.fonts.ready.then(() => true)');
await send('DOM.enable'); await send('CSS.enable');
const { root: doc } = await send('DOM.getDocument');
const { nodeIds } = await send('DOM.querySelectorAll', { nodeId: doc.nodeId, selector: '[data-sample]' });

// The page reads no file:// style sheet (cross origin), so the variable names come from the CSS files.
const names = [...new Set(['tokens.css', 'styles.css'].flatMap(f =>
  [...readFileSync(join(here, '..', f), 'utf8').matchAll(/(--(?:prim|sem|type|surface)-[a-z0-9-]+)\s*:/g)].map(m => m[1])))];
const TOKENS = `(() => {
  const names = ${JSON.stringify(names)};
  const cs = getComputedStyle(document.documentElement);
  return Object.fromEntries(names.map(n => [n, cs.getPropertyValue(n).trim()]));
})()`;
const READ = i => `(() => {
  const el = document.querySelectorAll('[data-sample]')[${i}];
  const R = el.getBoundingClientRect(), cs = getComputedStyle(el);
  const root = {
    box: [R.x, R.y, R.width, R.height], fill: cs.backgroundColor, ink: cs.color,
    line: cs.borderBottomColor, 'line-width': [cs.borderTopWidth, cs.borderRightWidth, cs.borderBottomWidth, cs.borderLeftWidth].map(parseFloat),
    radius: parseFloat(cs.borderTopLeftRadius), shadow: cs.boxShadow,
    padding: [cs.paddingTop, cs.paddingRight, cs.paddingBottom, cs.paddingLeft].map(parseFloat),
  };
  const parts = { root };
  for (const p of el.querySelectorAll('[data-part]')) {
    const r = p.getBoundingClientRect(), c = getComputedStyle(p);
    parts[p.dataset.part] = { box: [r.x - R.x, r.y - R.y, r.width, r.height], ink: c.color, size: parseFloat(c.fontSize),
      leading: parseFloat(c.lineHeight), weight: c.fontWeight, 'text-align': c.textAlign };
  }
  return parts;
})()`;

const all = {};
for (const theme of THEMES) {
  await js(`document.documentElement.dataset.theme = '${theme}'`);
  await sleep(100);
  const shots = join(here, '..', 'captures', `html-${theme}`);
  mkdirSync(shots, { recursive: true });
  const samples = { page: 'pages/samples.html', theme, tokens: await js(TOKENS), instances: {} };
  const count = await js(`document.querySelectorAll('[data-sample]').length`);
  for (let i = 0; i < count; i++) {
    const component = await js(`document.querySelectorAll('[data-sample]')[${i}].dataset.sample`);
    const variant = await js(`document.querySelectorAll('[data-sample]')[${i}].dataset.variant ?? ''`);
    const id = `${component}#${i}`;
    const entry = samples.instances[id] = { component, variant, states: {} };
    for (const [state, list] of Object.entries(STATES[component])) {
      await send('CSS.forcePseudoState', { nodeId: nodeIds[i], forcedPseudoClasses: list.filter(x => x !== 'disabled') });
      await js(`document.querySelectorAll('[data-sample]')[${i}].disabled = ${list.includes('disabled')}`);
      await sleep(60);
      entry.states[state] = await js(READ(i));
      const [x, y, w, h] = entry.states[state].root.box;
      const png = await send('Page.captureScreenshot', { format: 'png', clip: { x, y, width: w, height: h, scale: 1 } });
      writeFileSync(join(shots, `${id.replace('#', '-')}-${state}.png`), Buffer.from(png.data, 'base64'));
    }
    await send('CSS.forcePseudoState', { nodeId: nodeIds[i], forcedPseudoClasses: [] });
    await js(`document.querySelectorAll('[data-sample]')[${i}].disabled = false`);
  }
  await sleep(60);
  const page = await send('Page.captureScreenshot', { format: 'png', clip: { x: 0, y: 0, width: 900, height: 200, scale: 1 } });
  writeFileSync(join(shots, 'page.png'), Buffer.from(page.data, 'base64'));
  all[theme] = samples;
  const first = Object.values(samples.instances)[0].states.normal.root.box;
  console.log(`theme ${theme}: tokens ${Object.keys(samples.tokens).length}, instances ${count}, first box ${first.join(' ')}`);
}
// The token page: the box of each node (relative to the page root) and the fill of each swatch.
await send('Page.navigate', { url: pathToFileURL(join(here, '..', 'pages', 'tokens.html')).href });
events.length = 0;
while (!events.includes('Page.loadEventFired')) await sleep(50);
const READ_PAGE = `(() => {
  const page = document.querySelector('[data-page]'), P = page.getBoundingClientRect(), cs = getComputedStyle(page);
  const nodes = { page: { box: [P.x, P.y, P.width, P.height], direction: cs.flexDirection, gap: parseFloat(cs.rowGap),
    padding: [cs.paddingTop, cs.paddingRight, cs.paddingBottom, cs.paddingLeft].map(parseFloat) } };
  for (const el of page.querySelectorAll('[data-row], [data-token]')) {
    const r = el.getBoundingClientRect(), c = getComputedStyle(el);
    nodes[el.dataset.token ?? el.dataset.row] = { box: [r.x - P.x, r.y - P.y, r.width, r.height], fill: c.backgroundColor,
      radius: parseFloat(c.borderTopLeftRadius), gap: parseFloat(c.columnGap) || 0 };
  }
  return nodes;
})()`;
for (const theme of THEMES) {
  await js(`document.documentElement.dataset.theme = '${theme}'`);
  await sleep(100);
  all[theme].pages = { tokens: await js(READ_PAGE) };
  const [x, y, w, h] = all[theme].pages.tokens.page.box;
  const png = await send('Page.captureScreenshot', { format: 'png', clip: { x, y, width: w, height: h, scale: 1 } });
  writeFileSync(join(here, '..', 'captures', `html-${theme}`, 'page-tokens.png'), Buffer.from(png.data, 'base64'));
  writeFileSync(join(out, `samples-${theme}.json`), JSON.stringify(all[theme], null, 1) + '\n');
  console.log(`theme ${theme}: token page ${all[theme].pages.tokens.page.box.join(' ')}, nodes ${Object.keys(all[theme].pages.tokens).length}`);
}
ws.close(); edge.kill();
