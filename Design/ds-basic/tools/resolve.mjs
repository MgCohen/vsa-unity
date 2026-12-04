// Resolves the layer files as Unity does: token references, state keys and variants.
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

export function loadDesign(dir, theme) {
  const json = f => JSON.parse(readFileSync(join(dir, f), 'utf8'));
  const flat = {};
  for (const [k, v] of Object.entries(json('primitives.json').prim)) flat[`prim.${k}`] = v;
  for (const [k, v] of Object.entries(json(`themes/${theme}.json`).sem)) flat[`sem.${k}`] = v;
  const styles = json('styles.json');
  // "{a.b}" anywhere in a value is replaced by the resolved token.
  const resolve = (value, seen = []) => value.replace(/\{([a-z]+\.[a-z0-9-]+)\}/g, (m, name) => {
    if (seen.includes(name)) throw new Error(`token loop: ${[...seen, name].join(' -> ')}`);
    if (!(name in flat)) throw new Error(`no token ${name}`);
    return resolve(flat[name], [...seen, name]);
  });
  return { flat, styles, resolve, component: name => json(`components/${name}.json`) };
}

// "hover !disabled" -> true if hover is in the state list and disabled is not.
export const matches = (key, states) => key.split(' ').filter(Boolean).every(w => w.startsWith('!') ? !states.includes(w.slice(1)) : states.includes(w));
export const rankOf = key => key.split(' ').filter(Boolean).length;

// The surface fields for a state list: the patches that match, by rank, then by file order.
export function surfaceFields(styles, name, states) {
  const surface = styles.surface[name];
  if (!surface) throw new Error(`no surface style ${name}`);
  const keys = Object.keys(surface).map((k, order) => ({ k, order })).filter(x => matches(x.k, states))
    .sort((a, b) => rankOf(a.k) - rankOf(b.k) || a.order - b.order);
  return Object.assign({}, ...keys.map(x => surface[x.k]));
}

// The parts of a component for a variant: the default parts, then the patch of each axis value.
export function partsFor(component, variant = {}) {
  const parts = structuredClone(component.parts);
  for (const [axis, values] of Object.entries(component.variants)) {
    const value = variant[axis] ?? Object.keys(values)[0];
    if (!(value in values)) throw new Error(`${component.component}: no value ${value} for ${axis}`);
    for (const [id, patch] of Object.entries(values[value])) Object.assign(parts[id], patch);
  }
  return parts;
}

// CSS color text -> [r, g, b, a] with a in 0..1.
export function rgba(text) {
  text = text.trim().toLowerCase();
  if (text === 'transparent') return [0, 0, 0, 0];
  let m = /^#([0-9a-f]{6})([0-9a-f]{2})?$/.exec(text);
  if (m) return [0, 2, 4].map(i => parseInt(m[1].slice(i, i + 2), 16)).concat(m[2] ? parseInt(m[2], 16) / 255 : 1);
  m = /^rgba?\(([^)]+)\)$/.exec(text);
  if (m) { const p = m[1].split(/[ ,/]+/).filter(Boolean).map(Number); return [p[0], p[1], p[2], p[3] ?? 1]; }
  throw new Error(`not a color: ${text}`);
}
export const sameColor = (a, b) => { const x = rgba(a), y = rgba(b); return x[3] === 0 && y[3] === 0 || x.every((v, i) => Math.abs(v - y[i]) < (i === 3 ? 0.01 : 1)); };

// "0 16px" -> [top, right, bottom, left] in px.
export function sides(text) {
  const v = text.trim().split(/\s+/).map(parseFloat);
  return [v[0], v[1] ?? v[0], v[2] ?? v[0], v[3] ?? v[1] ?? v[0]];
}
