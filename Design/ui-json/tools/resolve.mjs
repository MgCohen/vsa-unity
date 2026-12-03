// Resolver for the component JSON: tokens + patches + state -> final values for each part.
// Unity does the same work in C#. This copy proves the chain on the HTML side.
export function flatTokens(tree) {
  const flat = {};
  for (const [g, items] of Object.entries(tree)) for (const [n, t] of Object.entries(items)) flat[`${g}.${n}`] = t;
  return flat;
}

export function makeResolver(flat) {
  const token = (path, seen = new Set()) => {
    if (seen.has(path)) throw new Error(`Token loop at ${path}`);
    seen.add(path);
    const t = flat[path];
    if (!t) throw new Error(`No token ${path}`);
    const m = typeof t.$value === 'string' && t.$value.match(/^\{([^}]+)\}$/);
    return m ? token(m[1], seen) : t.$value;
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

// Applies the patches of one state. A patch with a higher rank wins; for the same rank, the later patch wins.
// state: one name, or names joined with "+". useRank false = file order only (for the cascade test).
export function partsFor(manifest, flat, state, useRank = true) {
  const on = new Set(state.split('+'));
  const decl = manifest.modules[0].declarations[0];
  const r = makeResolver(flat);
  const applies = p => !p.if || (on.has(p.if.state) && !(p.if.not ?? []).some(n => on.has(n)));
  const cmp = (a, b) => a.rank[0] - b.rank[0] || a.rank[1] - b.rank[1] || a.rank[2] - b.rank[2];
  const patches = decl.ui.styles.map((p, i) => ({ ...p, i })).filter(applies).sort((a, b) => (useRank ? cmp(a, b) : 0) || a.i - b.i);
  const parts = {};
  for (const p of patches) {
    const part = parts[p.on] ??= {};
    for (const [k, v] of Object.entries(p.set))
      part[k] = k === 'inset-shadow' ? v.map(s => Object.fromEntries(Object.entries(s).map(([a, b]) => [a, r.text(b)]))) : r.text(v);
  }
  const behaviors = decl.ui.behaviors.filter(applies).map(b => ({ name: b.name, on: b.on, duration: r.text(b.duration), easing: b.easing }));
  return { parts, behaviors };
}
