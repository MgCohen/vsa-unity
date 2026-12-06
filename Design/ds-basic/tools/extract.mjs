// Static extractor of ds-basic: reads the CSS and the sample page, and writes the layer files to out/.
//   primitives.json          layer 1: prim.*
//   themes/<t>.json          layer 2: sem.*, one complete file for each theme
//   styles.json              layer 3: type styles and surface styles (with state keys)
//   components/<c>.json      layer 7 and 8: parts, atoms, style names, layout, variants
//   gallery.json             the instances of the sample page, for the Unity screen
//   extract-report.json      ignored properties, rank conflicts, composition checks
// Run: node extract.mjs
import postcss from 'postcss';
import selectorParser from 'postcss-selector-parser';
import { readFileSync, writeFileSync, mkdirSync, readdirSync } from 'node:fs';
import { dirname, join, basename } from 'node:path';
import { fileURLToPath } from 'node:url';
import { fmt } from './fmt.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, '..');
const out = join(root, 'out');
const read = f => postcss.parse(readFileSync(join(root, f), 'utf8'), { from: f });
const put = (f, v) => { mkdirSync(dirname(join(out, f)), { recursive: true }); writeFileSync(join(out, f), fmt(v) + '\n'); };
const report = { ignored: [], rankConflicts: [], compositions: [], unusedStyleVars: [] };

// var(--prim-x) -> {prim.x}. The four layers have the prefixes prim, sem, type, surface.
const LAYERS = ['prim', 'sem', 'type', 'surface'];
function ref(value) {
  return value.replace(/var\(--([a-z]+)-([a-z0-9-]+)\)/g, (m, layer, name) => {
    if (!LAYERS.includes(layer)) throw new Error(`unknown layer in ${m}`);
    return `{${layer}.${name}}`;
  }).trim();
}
const vars = (rule, prefix) => {
  const o = {};
  rule.walkDecls(d => { if (d.prop.startsWith(`--${prefix}-`)) o[d.prop.slice(prefix.length + 3)] = ref(d.value); });
  return o;
};

// ---------- layers 1 and 2 ----------
const tokens = read('tokens.css');
const rootRule = tokens.nodes.find(n => n.type === 'rule' && n.selector === ':root');
put('primitives.json', { prim: vars(rootRule, 'prim') });
const light = vars(rootRule, 'sem');
put('themes/light.json', { theme: 'light', sem: light });
tokens.walkRules(/^\[data-theme="/, r => {
  const name = /data-theme="([^"]+)"/.exec(r.selector)[1];
  put(`themes/${name}.json`, { theme: name, sem: { ...light, ...vars(r, 'sem') } });
});

// ---------- layer 3: styles ----------
// The fields of each style kind. The atom wiring in atoms.css maps a field to a CSS property.
const TYPE_FIELDS = ['font', 'size', 'weight', 'leading'];
const SURFACE_FIELDS = ['fill', 'ink', 'line', 'line-width', 'radius', 'ring', 'ring-width'];
const styleSheet = read('styles.css');
const styleVars = {};
styleSheet.walkDecls(d => { if (d.prop.startsWith('--')) styleVars[d.prop] = ref(d.value); });
const used = new Set();

const types = {};
for (const [prop, value] of Object.entries(styleVars)) {
  const m = /^--type-(.+)-([a-z]+)$/.exec(prop);
  if (!m) continue;
  if (!TYPE_FIELDS.includes(m[2])) throw new Error(`unknown type field in ${prop}`);
  (types[m[1]] ??= {})[m[2]] = value;
  used.add(prop);
}

// A state key is the list of conditions of the wiring rule: ":hover:not(:disabled)" -> "hover !disabled".
// rank = number of conditions. The CSS specificity of each wiring rule is kept to check the rank.
function stateOf(selector) {
  const words = []; let spec = 0;
  selectorParser(sel => {
    sel.walk(n => {
      if (n.type === 'class' || n.type === 'attribute') spec++;
      if (n.type === 'pseudo' && n.value === ':not') { words.push('!' + n.nodes[0].nodes[0].value.slice(1)); spec++; return false; }
      if (n.type === 'pseudo') { words.push(n.value.slice(1)); spec++; }
    });
  }).processSync(selector);
  return { key: words.join(' '), rank: words.length, spec };
}
const PROP_FIELD = { background: 'fill', color: 'ink', 'border-color': 'line', 'border-width': 'line-width', 'border-radius': 'radius' };
const surfaces = {}; const specs = {};
read('atoms.css').walkRules(/data-surface="/, r => {
  const name = /data-surface="([^"]+)"/.exec(r.selector)[1];
  const { key, rank, spec } = stateOf(r.selector.replace(/^\.ds-box\[data-surface="[^"]+"\]/, ''));
  const patch = {};
  r.walkDecls(d => {
    const refs = [...d.value.matchAll(/var\((--surface-[a-z0-9-]+)\)/g)].map(m => m[1]);
    for (const v of refs) {
      const rest = v.slice(`--surface-${name}-`.length);
      const field = SURFACE_FIELDS.filter(f => rest === f || rest.endsWith('-' + f)).sort((a, b) => b.length - a.length)[0];
      if (!field) throw new Error(`no field in ${v}`);
      const state = rest.slice(0, rest.length - field.length).replace(/-$/, '');
      if (state !== key.split(' ').filter(w => !w.startsWith('!')).join('-')) throw new Error(`${v} is in the rule for "${key}"`);
      if (!(v in styleVars)) throw new Error(`${v} has no value in styles.css`);
      patch[field] = styleVars[v]; used.add(v);
    }
    if (!refs.length) report.ignored.push(`atoms.css ${r.selector} { ${d.prop} }`);
  });
  (surfaces[name] ??= {})[key] = patch;
  (specs[name] ??= {})[key] = { rank, spec, order: Object.keys(surfaces[name]).length };
});
// The rank order must give the same winner as the CSS: compare (rank, order) with (specificity, order).
for (const [name, keys] of Object.entries(specs)) {
  const list = Object.entries(keys);
  for (const [a, x] of list) for (const [b, y] of list) {
    if (x.order >= y.order) continue;
    const byRank = x.rank > y.rank ? a : b, byCss = x.spec > y.spec ? a : b;
    if (byRank !== byCss) report.rankConflicts.push(`${name}: "${a}" and "${b}"`);
  }
}
report.unusedStyleVars = Object.keys(styleVars).filter(v => !used.has(v));
put('styles.json', { type: types, surface: surfaces });

// ---------- the sample page: a small tag reader (the page is ours, so no full HTML parser) ----------
function readPage(file) {
  const html = readFileSync(join(root, file), 'utf8').replace(/<!--[\s\S]*?-->/g, '').replace(/<style[\s\S]*?<\/style>/g, '');
  const top = { tag: '#root', attrs: {}, kids: [], text: '' }; const stack = [top];
  const VOID = new Set(['meta', 'link', 'br', 'img', 'input']);
  for (const m of html.matchAll(/<(\/?)([a-zA-Z0-9-]+)([^>]*)>|([^<]+)/g)) {
    if (m[4]) { stack.at(-1).text += m[4].trim(); continue; }
    if (m[1]) { stack.pop(); continue; }
    const attrs = {};
    for (const a of m[3].matchAll(/([a-z-]+)(?:="([^"]*)")?/g)) attrs[a[1]] = a[2] ?? '';
    const el = { tag: m[2].toLowerCase(), attrs, kids: [], text: '' };
    stack.at(-1).kids.push(el);
    if (!VOID.has(el.tag) && !m[3].endsWith('/')) stack.push(el);
  }
  return top;
}
const walk = (el, fn) => { fn(el); el.kids.forEach(k => walk(k, fn)); };
const page = readPage('pages/samples.html');
const instances = [];
walk(page, el => { if (el.attrs['data-sample']) instances.push(el); });
const variantOf = el => Object.fromEntries((el.attrs['data-variant'] ?? '').split(/\s+/).filter(Boolean).map(w => w.split('=')));

// The parts of one instance: the root, then each element with data-part, in document order.
function partsOf(el) {
  const parts = {};
  const atoms = e => (e.attrs.class ?? '').split(/\s+/).filter(c => ['ds-box', 'ds-stack', 'ds-text'].includes(c)).map(c => c.slice(3)).join(' ');
  const visit = (e, parent) => {
    const id = e === el ? 'root' : e.attrs['data-part'];
    if (id) {
      const p = parts[id] = {};
      if (parent) p.in = parent;
      p.atoms = atoms(e);
      if (e === el && e.tag === 'button') p.role = 'button'; // the host element takes input
      if (e.attrs['data-surface']) p.surface = e.attrs['data-surface'];
      if (e.attrs['data-type']) p.type = e.attrs['data-type'];
      if ('data-slot' in e.attrs) p.slot = id;
      e.kids.forEach(k => visit(k, id));
    } else e.kids.forEach(k => visit(k, parent));
  };
  visit(el, null);
  return parts;
}
const slotsOf = el => { const s = {}; walk(el, e => { if ('data-slot' in e.attrs) s[e.attrs['data-part']] = e.text; }); return s; };

// ---------- layers 7 and 8: components ----------
// CSS property -> layout field of the stack atom (root) or of a child in the stack.
const LAYOUT = {
  width: v => ['width', v === 'max-content' ? 'content' : v],
  height: v => ['height', v],
  padding: v => ['padding', v],
  gap: v => ['gap', v],
  'justify-content': v => ['justify', { 'flex-start': 'start', 'flex-end': 'end' }[v] ?? v],
  'align-items': v => ['align', { 'flex-start': 'start', 'flex-end': 'end' }[v] ?? v],
  flex: v => { const [g, s, b] = v.split(/\s+/); if (s !== '1' || b !== '0') throw new Error(`flex ${v}: only "N 1 0"`); return ['grow', g]; },
  'text-align': v => ['text-align', v === 'left' ? 'start' : v === 'right' ? 'end' : v],
  'flex-direction': v => ['direction', v],
  'border-radius': v => ['radius', v],
};
const components = {};
for (const file of readdirSync(join(root, 'components'))) {
  const name = 'ds-' + basename(file, '.css');
  const all = instances.filter(i => i.attrs['data-sample'] === name);
  if (!all.length) throw new Error(`no instance of ${name} on the sample page`);
  const defaults = variantOf(all[0]);
  const parts = partsOf(all[0]);
  const variants = Object.fromEntries(Object.entries(defaults).map(([axis, value]) => [axis, { [value]: {} }]));

  // CSS rules: ".ds-x", ".ds-x[data-a=v]", ".ds-x > [data-part=p]", ".ds-x[data-a=v] > [data-part=p]"
  read(`components/${file}`).walkRules(r => {
    const m = new RegExp(`^\\.${name}(?:\\[data-([a-z]+)="([^"]+)"\\])?(?: > \\[data-part="([^"]+)"\\])?$`).exec(r.selector);
    if (!m) throw new Error(`${file}: selector "${r.selector}" is not supported`);
    const [, axis, value, part = 'root'] = m;
    const target = axis ? ((variants[axis] ??= {})[value] ??= {})[part] ??= {} : parts[part];
    if (!target) throw new Error(`${file}: no part ${part}`);
    r.walkDecls(d => {
      if (!LAYOUT[d.prop]) { report.ignored.push(`${file} ${r.selector} { ${d.prop} }`); return; }
      const [field, v] = LAYOUT[d.prop](ref(d.value));
      target[field] = v;
    });
  });

  // Markup changes: an instance that changes one axis gives the style names of that variant value.
  for (const inst of all.slice(1)) {
    const v = variantOf(inst);
    const changed = Object.keys(v).filter(a => v[a] !== defaults[a]);
    if (changed.length !== 1) continue;
    const [axis] = changed; const got = partsOf(inst);
    const patch = ((variants[axis] ??= {})[v[axis]] ??= {});
    for (const [id, p] of Object.entries(got))
      for (const f of ['surface', 'type'])
        if (p[f] !== parts[id][f]) (patch[id] ??= {})[f] = p[f];
  }

  // An instance that changes two axes or more is a check: the patches together must give its markup.
  for (const inst of all.slice(1)) {
    const v = variantOf(inst);
    if (Object.keys(v).filter(a => v[a] !== defaults[a]).length < 2) continue;
    const want = partsOf(inst); const bad = [];
    for (const [id, p] of Object.entries(want)) for (const f of ['surface', 'type']) {
      let got = parts[id][f];
      for (const [axis, val] of Object.entries(v)) got = variants[axis]?.[val]?.[id]?.[f] ?? got;
      if (got !== p[f]) bad.push(`${id}.${f}: ${got} != ${p[f]}`);
    }
    report.compositions.push({ component: name, variant: inst.attrs['data-variant'], ok: !bad.length, bad });
  }

  // The first value of each axis is the default.
  for (const [axis, value] of Object.entries(defaults)) variants[axis] = { [value]: {}, ...variants[axis] };
  components[name] = { component: name, parts, variants };
  put(`components/${name}.json`, components[name]);
}

// ---------- pages: a tree of stacks and swatches, for example the token page ----------
// "classes" holds the layout fields of each class rule in pages/<page>.css. A node names its classes.
// A swatch is a box: its fill is the var() of its inline style.
for (const file of readdirSync(join(root, 'pages')).filter(f => f.endsWith('.css'))) {
  const name = basename(file, '.css');
  const rules = {};
  read(`pages/${file}`).walkRules(r => {
    const m = /^\.([a-z-]+)$/.exec(r.selector);
    if (!m) throw new Error(`${file}: selector "${r.selector}" is not supported`);
    const fields = rules[m[1]] = {};
    r.walkDecls(d => {
      if (!LAYOUT[d.prop]) { report.ignored.push(`${file} ${r.selector} { ${d.prop} }`); return; }
      const [field, v] = LAYOUT[d.prop](ref(d.value));
      fields[field] = v;
    });
  });
  let pageEl;
  walk(readPage(`pages/${name}.html`), el => { if (el.attrs['data-page'] === name) pageEl = el; });
  if (!pageEl) throw new Error(`pages/${name}.html has no data-page="${name}"`);
  const node = el => {
    const classes = (el.attrs.class ?? '').split(/\s+/).filter(Boolean);
    const n = {};
    if (el.attrs['data-row']) n.id = el.attrs['data-row'];
    if (el.attrs['data-token']) n.id = el.attrs['data-token'];
    if (classes.includes('ds-stack')) n.atoms = 'stack';
    const own = classes.filter(c => !c.startsWith('ds-'));
    for (const c of own) if (!rules[c]) throw new Error(`pages/${name}.html: no rule for class ${c}`);
    if (own.length) n.class = own.join(' ');
    const fill = /background:\s*([^;]+)/.exec(el.attrs.style ?? '');
    if (fill) { n.atoms = 'box'; n.fill = ref(fill[1]); }
    if (el.kids.length) n.children = el.kids.map(node);
    return n;
  };
  put(`pages/${name}.json`, { page: name, classes: rules, root: node(pageEl) });
}

put('gallery.json', {
  page: 'pages/samples.html',
  instances: instances.map((el, i) => ({ id: `${el.attrs['data-sample']}#${i}`, component: el.attrs['data-sample'], variant: variantOf(el), slots: slotsOf(el) })),
});
put('extract-report.json', report);
console.log(`themes: light + ${readdirSync(join(out, 'themes')).length - 1}, types ${Object.keys(types).length}, surfaces ${Object.keys(surfaces).length}, components ${Object.keys(components).length}`);
console.log(`ignored ${report.ignored.length}, rank conflicts ${report.rankConflicts.length}, unused style vars ${report.unusedStyleVars.length}, compositions ok ${report.compositions.filter(c => c.ok).length}/${report.compositions.length}`);
