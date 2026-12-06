// Step 3 check: the resolved JSON must equal the browser samples, state by state.
// Run: node verify-html.mjs   (after extract.mjs and samples.mjs)
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { flatTokens, partsFor, color } from './resolve.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const read = f => JSON.parse(readFileSync(join(here, '..', 'out', f), 'utf8'));
const ti = process.argv.indexOf('--theme');
const theme = ti > 0 ? process.argv[ti + 1] : 'default';
const suffix = theme === 'default' ? '' : `-${theme}`;
const flat = { ...flatTokens(read('primitives.json')), ...flatTokens(read(`themes/${theme}.json`)) };
const style = read(`styles/${read('components/ds-button.json').style}.json`);
const samples = read(`samples${suffix}.json`);

const shadows = s => s === 'none' ? [] : s.split(/,(?![^(]*\))/).map(x => {
  const c = x.match(/rgba?\([^)]+\)/)[0]; const n = x.replace(c, '').match(/-?[\d.]+px/g).map(parseFloat);
  return { x: n[0], y: n[1], blur: n[2], spread: n[3], color: color(c) };
});
const useRank = !process.argv.includes('--no-rank');
const rows = []; let fails = 0;
const check = (state, what, json, html) => {
  const ok = JSON.stringify(json) === JSON.stringify(html);
  if (!ok) fails++;
  rows.push({ state, what, json, html, ok });
};
for (const [state, s] of Object.entries(samples.states)) {
  const { parts, behaviors } = partsFor(style, flat, state, useRank);
  const root = parts.root, face = parts.face, lip = parts.lip;
  check(state, 'root size', [root.width, root.height], s.root.box.slice(2));
  check(state, 'label color', color(String(root.color)), color(s.label.color));
  check(state, 'lip box', [lip['inset-left'], root.height - lip['inset-bottom'] - lip.height, root.width - lip['inset-left'] - lip['inset-right'], lip.height], s.lip.box);
  check(state, 'lip color', lip.background, color(s.lip.background));
  check(state, 'face box', [face['inset-left'], face['inset-top'], root.width - face['inset-left'] - face['inset-right'], face.height], s.face.box);
  const g = s.face['background-image'].match(/rgba?\([^)]+\)/g).map(color);
  check(state, 'face gradient', [face.background.from, face.background.to], g);
  check(state, 'face shadows', face['inset-shadow'].map(x => ({ ...x, color: color(String(x.color)) })), shadows(s.face['box-shadow']));
  check(state, 'face brightness', face.brightness ?? 1, s.face.filter === 'none' ? 1 : parseFloat(s.face.filter.match(/[\d.]+/)[0]));
  check(state, 'radius', face.radius, parseFloat(s.face.radius));
  const b = behaviors.find(x => x.on === 'face');
  check(state, 'behavior', b ? [b.name, b.duration] : ['none', 0], [s.face['animation-name'], parseFloat(s.face['animation-duration'])]);
}
writeFileSync(join(here, '..', 'out', `verify-html${useRank ? '' : '-no-rank'}${suffix}.json`), JSON.stringify({ fails, rows }, null, 2) + '\n');
for (const r of rows) if (!r.ok) console.log(`FAIL ${r.state} ${r.what}: json ${JSON.stringify(r.json)} html ${JSON.stringify(r.html)}`);
console.log(`theme ${theme}: ${rows.length - fails} of ${rows.length} checks pass`);
process.exit(fails ? 1 : 0);
