// Resolver for the component JSON: tokens + patches + state -> final values for each part.
// Unity does the same work in C#. This copy proves the chain on the HTML side.
export function flatTokens(tree) {
  const flat = {};
  for (const [g, items] of Object.entries(tree)) for (const [n, t] of Object.entries(items)) flat[`${g}.${n}`] = t;
  return flat;
}

// local: the tokens of a style (name -> value). A local name has no dot; it is found first.
export function makeResolver(flat, local = {}) {
  const token = (path, seen = new Set()) => {
    if (seen.has(path)) throw new Error(`Token loop at ${path}`);
    seen.add(path);
    const value = path in local ? local[path] : flat[path]?.$value;
    if (value === undefined) throw new Error(`No token ${path}`);
    const m = typeof value === 'string' && value.match(/^\{([^}]+)\}$/);
    return m ? token(m[1], seen) : value;
  };
  // Replaces each {ref} in a text with its value; then evaluates calc() with px.
  const text = v => {
    if (typeof v !== 'string') return v;
    const s = v.replace(/\{([^}]+)\}/g, (_, p) => { const x = token(p); return Array.isArray(x) ? x[0] : String(x); });
    const calc = s.match(/^calc\((.+)\)$/);
    if (calc) return Function(`return (${calc[1].replace(/(-?\d+(\.\d+)?)px/g, '$1')})`)();
    if (/^-?\d+(\.\d+)?(px)?$/.test(s)) return parseFloat(s);
    const ms = s.match(/^(\d+(\.\d+)?)ms$/); if (ms) return parseFloat(ms[1]) / 1000;
    const grad = s.match(/^gradient\((\w+), (.+), (.+)\)$/);
    if (grad) return { gradient: grad[1], from: color(grad[2]), to: color(grad[3]) };
    if (/^(#|rgb)/.test(s)) return color(s);
    return s;
  };
  return { token, text };
}

// Any CSS color -> "#rrggbbaa"
export function color(s) {
  s = s.trim();
  let m = s.match(/^#([0-9a-f]{6})([0-9a-f]{2})?$/i);
  if (m) return `#${m[1].toLowerCase()}${(m[2] ?? 'ff').toLowerCase()}`;
  m = s.match(/^rgba?\(([\d.]+),\s*([\d.]+),\s*([\d.]+)(?:,\s*([\d.]+))?\)$/);
  if (m) { const h = n => Math.round(+n).toString(16).padStart(2, '0'); return `#${h(m[1])}${h(m[2])}${h(m[3])}${h((m[4] ?? 1) * 255)}`; }
  return s;
}

// Splits a text at a separator that is not inside parentheses.
export const split = (text, sep) => {
  const parts = ['']; let depth = 0;
  for (const ch of text) {
    if (ch === '(') depth++; if (ch === ')') depth--;
    if (ch === sep && depth === 0) parts.push(''); else parts[parts.length - 1] += ch;
  }
  return parts.map(x => x.trim()).filter(Boolean);
};

// Shorthands of the style -> the longhand properties. "auto" means: no value.
export function expand(set) {
  const out = {};
  for (const [k, v] of Object.entries(set)) {
    if (k === 'inset') {
      const [t, r, b, l] = split(v, ' ');
      for (const [side, x] of [['top', t], ['right', r], ['bottom', b], ['left', l]]) if (x !== 'auto') out[`inset-${side}`] = x;
    } else if (k === 'align') {
      const [x, y = x] = split(v, ' '); out['align-x'] = x; out['align-y'] = y;
    } else if (k === 'inset-shadow') {
      out[k] = v === 'none' ? [] : split(v, ',').map(one => {
        const w = split(one, ' '); const color = w.pop(); const [x, y, blur = '0', spread = '0'] = w;
        return { x, y, blur, spread, color };
      });
    } else out[k] = v;
  }
  return out;
}

// The rank of a state key ("active !disabled") is the number of its conditions.
export const parseKey = key => {
  const words = key.split(' ').filter(Boolean);
  return { state: words.find(w => !w.startsWith('!')), not: words.filter(w => w.startsWith('!')).map(w => w.slice(1)), rank: words.length };
};

// Applies the patches of one state. More conditions win; for the same number, the later patch wins.
// state: one name, or names joined with "+". useRank false = file order only (for the cascade test).
export function partsFor(style, flat, state, useRank = true) {
  const on = new Set(state.split('+'));
  const r = makeResolver(flat, style.tokens);
  const patches = [];
  for (const [part, keys] of Object.entries(style.parts))
    for (const [key, set] of Object.entries(keys)) patches.push({ part, ...parseKey(key), set: expand(set), i: patches.length });
  const applies = p => !p.state || (on.has(p.state) && !p.not.some(n => on.has(n)));
  const active = patches.filter(applies).sort((a, b) => (useRank ? a.rank - b.rank : 0) || a.i - b.i);
  const parts = {}; const behaviors = [];
  for (const p of active) {
    const part = parts[p.part] ??= {};
    for (const [k, v] of Object.entries(p.set)) {
      if (k === 'behavior') { const [name, duration, easing] = split(v, ' '); behaviors.push({ name, on: p.part, duration: r.text(duration), easing }); continue; }
      part[k] = k === 'inset-shadow' ? v.map(s => Object.fromEntries(Object.entries(s).map(([a, b]) => [a, r.text(b)]))) : r.text(v);
    }
  }
  return { parts, behaviors };
}
