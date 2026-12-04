// Copies the JSON to Unity (Assets/UISpike/Json), and writes the wobble case:
// a copy of ds-button whose behavior name has no Unity match.
// Run: node sync.mjs   (after extract.mjs and samples.mjs)
import { readFileSync, writeFileSync, mkdirSync, copyFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, '..', 'out');
const unity = join(here, '..', '..', '..', 'Assets', 'UISpike', 'Json');
mkdirSync(unity, { recursive: true });
for (const f of ['tokens.json', 'ds-button.manifest.json', 'screen.json', 'samples.json']) copyFileSync(join(out, f), join(unity, f));

const wobble = JSON.parse(readFileSync(join(out, 'ds-button.manifest.json'), 'utf8'));
const decl = wobble.modules[0].declarations[0];
decl.name = 'ds-button-wobble';
decl.ui.behaviors[0].name = 'wobble';
writeFileSync(join(unity, 'ds-button-wobble.manifest.json'), JSON.stringify(wobble, null, 2) + '\n');
console.log(`copied 4 files and wrote ds-button-wobble.manifest.json to ${unity}`);
