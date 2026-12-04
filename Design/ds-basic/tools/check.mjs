// The Node check, for each theme:
//   1. extract: out/ files are equal to the targets in expected/
//   2. tokens (layers 1 to 3): each CSS variable that the browser computed equals the resolved JSON value
//   3. instances (layers 4 to 8): each instance and state, the resolved style and layout values equal the browser values
// The positions of the parts are not checked here: the Unity tests check the stack math.
// Run: node check.mjs   (after extract.mjs and samples.mjs)
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { loadDesign, surfaceFields, partsFor, sameColor, sides } from './resolve.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, '..', 'out');
const expected = join(here, '..', 'expected');
const fails = []; let checks = 0;
const check = (ok, text) => { checks++; if (!ok) fails.push(text); };

// 1. extract output = targets
const files = d => readdirSync(d).flatMap(f => statSync(join(d, f)).isDirectory() ? files(join(d, f)) : [join(d, f)]);
for (const f of files(expected)) {
  const name = relative(expected, f);
  check(readFileSync(f, 'utf8') === readFileSync(join(out, name), 'utf8'), `extract: ${name} is not equal to the target`);
}

const num = v => Math.abs(parseFloat(v));
const near = (a, b) => Math.abs(a - b) < 0.01;
for (const theme of ['light', 'dark']) {
  const d = loadDesign(out, theme);
  const s = JSON.parse(readFileSync(join(out, `samples-${theme}.json`), 'utf8'));

  // 2. tokens: --prim-x, --sem-x, --type-<name>-<field>, --surface-<name>[-<state>]-<field>
  for (const [v, got] of Object.entries(s.tokens)) {
    const [, layer, rest] = /^--([a-z]+)-(.+)$/.exec(v);
    let raw;
    if (layer === 'prim' || layer === 'sem') raw = d.flat[`${layer}.${rest}`];
    else if (layer === 'type') { const [n, f] = /^(.+)-([a-z]+)$/.exec(rest).slice(1); raw = d.styles.type[n]?.[f]; }
    else {
      for (const [n, keys] of Object.entries(d.styles.surface)) for (const [k, patch] of Object.entries(keys)) for (const [f, value] of Object.entries(patch)) {
        const state = k.split(' ').filter(w => !w.startsWith('!')).join('-');
        if (`${n}${state ? '-' + state : ''}-${f}` === rest) raw = value;
      }
    }
    if (raw === undefined) { check(false, `${theme} ${v}: no JSON value`); continue; }
    const want = d.resolve(raw);
    const isColor = /^(#|rgb|transparent)/.test(want);
    check(isColor ? sameColor(want, got) : want.replace(/\s+/g, ' ') === got.replace(/\s+/g, ' '), `${theme} ${v}: JSON ${want}, browser ${got}`);
  }

  // 3. instances
  for (const [id, inst] of Object.entries(s.instances)) {
    const variant = Object.fromEntries(inst.variant.split(/\s+/).filter(Boolean).map(w => w.split('=')));
    const parts = partsFor(d.component(inst.component), variant);
    for (const [state, got] of Object.entries(inst.states)) {
      const states = state === 'normal' ? [] : state.split('+');
      const at = `${theme} ${id} ${state}`;
      const root = parts.root, r = got.root;
      const surf = surfaceFields(d.styles, root.surface, states);
      const R = k => d.resolve(surf[k] ?? '0px');
      check(sameColor(R('fill'), r.fill), `${at} fill: ${R('fill')} != ${r.fill}`);
      check(sameColor(R('ink'), r.ink), `${at} ink: ${R('ink')} != ${r.ink}`);
      const lw = sides(R('line-width'));
      check(lw.every((v, i) => near(v, r['line-width'][i])), `${at} line-width: ${lw} != ${r['line-width']}`);
      if (lw.some(v => v > 0)) check(sameColor(R('line'), r.line), `${at} line: ${R('line')} != ${r.line}`);
      check(near(num(R('radius')), r.radius), `${at} radius: ${R('radius')} != ${r.radius}`);
      const ringW = num(surf['ring-width'] ? R('ring-width') : '0px');
      const shadow = /^(rgba?\([^)]+\)) 0px 0px 0px ([\d.]+)px inset$/.exec(r.shadow);
      if (ringW > 0) check(shadow && near(+shadow[2], ringW) && sameColor(R('ring'), shadow[1]), `${at} ring: ${R('ring')} ${ringW}px != ${r.shadow}`);
      else check(r.shadow === 'none' || shadow && (+shadow[2] === 0 || sameColor(shadow[1], 'transparent')), `${at} ring: none != ${r.shadow}`);
      if (root.height) check(near(num(d.resolve(root.height)), r.box[3]), `${at} height: ${root.height} != ${r.box[3]}`);
      const pad = sides(d.resolve(root.padding ?? '0'));
      check(pad.every((v, i) => near(v, r.padding[i])), `${at} padding: ${pad} != ${r.padding}`);
      for (const [pid, p] of Object.entries(parts)) {
        if (pid === 'root' || !p.type) continue;
        const t = d.styles.type[p.type], g = got[pid];
        check(near(num(d.resolve(t.size)), g.size), `${at} ${pid} size: ${t.size} != ${g.size}`);
        check(near(num(d.resolve(t.size)) * +d.resolve(t.leading), g.leading), `${at} ${pid} leading: ${t.leading} != ${g.leading}`);
        check(d.resolve(t.weight) === g.weight, `${at} ${pid} weight: ${t.weight} != ${g.weight}`);
        check(sameColor(R('ink'), g.ink), `${at} ${pid} ink (from the root surface): ${R('ink')} != ${g.ink}`);
        const align = { start: 'left', end: 'right' }[p['text-align'] ?? 'start'] ?? p['text-align'];
        check(align === g['text-align'], `${at} ${pid} text-align: ${align} != ${g['text-align']}`);
      }
    }
  }
}
// 4. pages: the fields of each node (its classes, then its own) against the browser values
for (const theme of ['light', 'dark']) {
  const d = loadDesign(out, theme);
  const s = JSON.parse(readFileSync(join(out, `samples-${theme}.json`), 'utf8'));
  for (const [name, got] of Object.entries(s.pages ?? {})) {
    const page = JSON.parse(readFileSync(join(out, 'pages', `${name}.json`), 'utf8'));
    const fieldsOf = n => Object.assign({}, ...(n.class ?? '').split(' ').filter(Boolean).map(c => page.classes[c]), n);
    const visit = (n, isRoot) => {
      const f = fieldsOf(n), g = got[isRoot ? 'page' : n.id], at = `${theme} page ${name} ${n.id ?? 'root'}`;
      if (!g) { check(false, `${at}: no browser value`); return; }
      const R = k => d.resolve(f[k]);
      if (n.atoms === 'stack') {
        if (isRoot) {
          check((f.direction ?? 'row') === g.direction, `${at} direction: ${f.direction} != ${g.direction}`);
          check(sides(R('padding')).every((v, i) => near(v, g.padding[i])), `${at} padding: ${f.padding} != ${g.padding}`);
        }
        check(near(num(f.gap ? R('gap') : '0'), g.gap), `${at} gap: ${f.gap} != ${g.gap}`);
      }
      if (n.fill) {
        check(sameColor(R('fill'), g.fill), `${at} fill: ${R('fill')} != ${g.fill}`);
        check(near(num(R('radius')), g.radius), `${at} radius: ${f.radius} != ${g.radius}`);
        check(near(num(R('width')), g.box[2]) && near(num(R('height')), g.box[3]), `${at} size: ${f.width} ${f.height} != ${g.box}`);
      }
      (n.children ?? []).forEach(c => visit(c, false));
    };
    visit(page.root, true);
  }
}

console.log(`checks ${checks}, fails ${fails.length}`);
for (const f of fails) console.log('  FAIL ' + f);
process.exit(fails.length ? 1 : 0);
