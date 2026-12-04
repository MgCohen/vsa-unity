// Copies the layer files and the browser samples to Unity (Assets/DsBasic/Json).
// Run: node sync.mjs   (after extract.mjs and samples.mjs)
import { mkdirSync, copyFileSync, readdirSync, statSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, '..', 'out');
const unity = join(here, '..', '..', '..', 'Assets', 'DsBasic', 'Json');
const files = d => readdirSync(d).flatMap(f => statSync(join(d, f)).isDirectory() ? files(join(d, f)) : [join(d, f)]);
const list = files(out).filter(f => f.endsWith('.json') && !f.endsWith('extract-report.json'));
for (const f of list) {
  const to = join(unity, relative(out, f));
  mkdirSync(dirname(to), { recursive: true });
  copyFileSync(f, to);
}
console.log(`copied ${list.length} files to ${unity}`);
