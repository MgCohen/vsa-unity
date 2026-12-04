// Compares out/ with expected/ as JSON values (key order and spaces do not count).
// Prints each path that differs. Exit code 1 if one file differs.
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const files = ['primitives.json', 'themes/default.json', 'themes/mint.json', 'styles/button.json', 'components/ds-button.json', 'screen.json'];
let failed = 0;
function diff(a, b, path, out) {
  if (typeof a !== typeof b || Array.isArray(a) !== Array.isArray(b) || (a === null) !== (b === null)) { out.push(`${path}: ${JSON.stringify(a)} != ${JSON.stringify(b)}`); return; }
  if (a && typeof a === 'object') {
    const keys = new Set([...Object.keys(a), ...Object.keys(b)]);
    keys.forEach(k => diff(a[k], b[k], `${path}/${k}`, out));
  } else if (a !== b) out.push(`${path}: ${JSON.stringify(a)} != ${JSON.stringify(b)}`);
}
for (const f of files) {
  const e = JSON.parse(readFileSync(join(here, '..', 'expected', f), 'utf8'));
  const o = JSON.parse(readFileSync(join(here, '..', 'out', f), 'utf8'));
  const out = []; diff(e, o, '', out);
  console.log(`${out.length ? 'FAIL' : 'PASS'} ${f}${out.length ? ` (${out.length} differences: expected != out)` : ''}`);
  out.forEach(l => console.log('  ' + l));
  if (out.length) failed++;
}
process.exit(failed ? 1 : 0);
