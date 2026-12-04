// Copies the layer files to Unity (Assets/UISpike/Json), and writes the wobble case:
// a component and a style whose behavior name has no Unity match.
// Run: node sync.mjs   (after extract.mjs and samples.mjs)
import { readFileSync, writeFileSync, mkdirSync, copyFileSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { fmt } from './fmt.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, '..', 'out');
const unity = join(here, '..', '..', '..', 'Assets', 'UISpike', 'Json');
const put = (f, text) => { mkdirSync(dirname(join(unity, f)), { recursive: true }); writeFileSync(join(unity, f), text); };

// the old one-file layout
for (const f of ['tokens.json', 'ds-button.manifest.json', 'ds-button-wobble.manifest.json'])
  for (const x of [f, `${f}.meta`]) rmSync(join(unity, x), { force: true });

const files = ['primitives.json', 'themes/default.json', 'themes/mint.json', 'styles/button.json', 'components/ds-button.json', 'screen.json', 'samples.json', 'samples-mint.json'];
for (const f of files) { mkdirSync(dirname(join(unity, f)), { recursive: true }); copyFileSync(join(out, f), join(unity, f)); }

const style = JSON.parse(readFileSync(join(out, 'styles/button.json'), 'utf8'));
style.style = 'button-wobble'; style.for = 'ds-button-wobble';
const pressed = style.parts.face['active !disabled'];
pressed.behavior = pressed.behavior.replace(/^press/, 'wobble');
put('styles/button-wobble.json', fmt(style) + '\n');

const component = JSON.parse(readFileSync(join(out, 'components/ds-button.json'), 'utf8'));
component.component = 'ds-button-wobble'; component.style = 'button-wobble';
put('components/ds-button-wobble.json', fmt(component) + '\n');
console.log(`copied ${files.length} files and wrote the wobble case to ${unity}`);
