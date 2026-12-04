// Static extractor: reads tokens.css, button.css and screen.html, and writes one file for each layer:
//   primitives.json      prim.*  raw values (DTCG)
//   themes/<t>.json      sem.*   meaning -> primitive (DTCG); one complete file for each theme
//   styles/<name>.json   the look: local tokens and the patches of each part and state
//   components/<c>.json  the structure: parts, slot, states, style name
// The output keeps references ({group.name} or a local {name}), never resolved values. No browser.
// Run: node extract.mjs   (paths are relative to this folder)
import { readFileSync, writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import postcss from 'postcss';
import valueParser from 'postcss-value-parser';
import selectorParser from 'postcss-selector-parser';
import { fmt } from './fmt.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const src = join(here, '..', '..', 'button-spike');
const out = join(here, '..', 'out');
const COMPONENT = 'ds-button';
const THEME = 'default';
const PRIMITIVES = 'prim', SEMANTIC = 'sem';

// Classes that the test pages set to show a state without a pointer.
const STATE_HOOKS = { 'is-hover': 'hover', 'is-pressed': 'active', 'is-focus': 'focus-visible', 'is-disabled': 'disabled' };
const STATES = ['hover', 'active', 'focus-visible', 'disabled'];
// Declarations with no meaning for the target, and the reason.
const IGNORED = {
  position: 'parts use insets',
  display: 'layout mode; align carries it',
  'box-sizing': 'border-box is the only model in the JSON',
  padding: 'reset of the native button',
  border: 'reset of the native button',
  cursor: 'pointer cursor has no touch meaning',
  outline: 'reset; focus uses inset-shadow',
  '-webkit-tap-highlight-color': 'browser only',
  content: 'marks a pseudo part; the component has it',
};
const RENAME = {
  width: 'width', height: 'height', 'border-radius': 'radius', background: 'background',
  'font-family': 'font-family', 'font-weight': 'font-weight', 'font-size': 'font-size',
  'letter-spacing': 'letter-spacing', 'text-transform': 'text-transform', color: 'color',
  left: 'inset-left', right: 'inset-right', top: 'inset-top', bottom: 'inset-bottom',
  'align-items': 'align-y', 'justify-content': 'align-x',
};

const report = { ignored: [], unknown: [], skippedRules: [], unmappedVars: [], rankConflicts: [] };

// ---------- tokens ----------
const tokenPath = name => { // --button-depth-pressed -> button.depth-pressed
  const n = name.replace(/^--/, ''); const i = n.indexOf('-');
  return i < 0 ? n : `${n.slice(0, i)}.${n.slice(i + 1)}`;
};
let styleGroup = null; // a reference into this group becomes a local {name}
const ref = path => styleGroup && path.startsWith(`${styleGroup}.`) ? `{${path.slice(styleGroup.length + 1)}}` : `{${path}}`;
const refText = value => valueParser.stringify(valueParser(value).nodes.map(convertNode));
function convertNode(node) {
  if (node.type === 'function' && node.value === 'var') {
    const name = node.nodes[0].value;
    if (!tokens.flat[tokenPath(name)]) report.unmappedVars.push(name);
    return { type: 'word', value: ref(tokenPath(name)) };
  }
  if (node.type === 'function' && node.value === 'linear-gradient') {
    const args = splitArgs(node.nodes).map(a => valueParser.stringify(a.map(convertNode)).trim());
    const dir = { 'to bottom': 'down', 'to top': 'up', 'to right': 'right', 'to left': 'left' }[args[0]];
    if (!dir) report.unknown.push({ where: 'linear-gradient', value: args[0] });
    return { type: 'word', value: `gradient(${dir}, ${args.slice(1).join(', ')})` };
  }
  if (node.type === 'function') return { ...node, nodes: node.nodes.map(convertNode) };
  return node;
}
function splitArgs(nodes) {
  const parts = [[]];
  for (const n of nodes) { if (n.type === 'div' && n.value === ',') parts.push([]); else parts[parts.length - 1].push(n); }
  return parts;
}

const tokens = { tree: {}, flat: {}, raw: {} };
function typeOf(name, raw) {
  if (/^#[0-9a-f]{3,8}$/i.test(raw)) return 'color';
  if (/^-?\d+(\.\d+)?px$/.test(raw)) return 'dimension';
  if (/^\d+(\.\d+)?m?s$/.test(raw)) return 'duration';
  if (/font-weight/.test(name)) return 'fontWeight';
  if (/^-?\d+(\.\d+)?$/.test(raw)) return 'number';
  if (/font/.test(name)) return 'fontFamily';
  return 'unknown';
}
const tokensCss = postcss.parse(readFileSync(join(src, 'tokens.css'), 'utf8'));
tokensCss.walkAtRules(r => report.skippedRules.push({ file: 'tokens.css', rule: `@${r.name}`, reason: 'font file; Unity has its own font asset' }));
// :root holds each token. A [data-theme="<name>"] rule changes semantic tokens only.
const themeRules = {};
tokensCss.walkRules(rule => {
  if (rule.selector === ':root') return;
  const m = rule.selector.match(/^\[data-theme="([\w-]+)"\]$/);
  if (!m) { report.skippedRules.push({ file: 'tokens.css', rule: rule.selector, reason: 'not :root and not a theme' }); return; }
  themeRules[m[1]] = rule;
});
tokensCss.walkDecls(/^--/, d => {
  if (d.parent.selector !== ':root') return;
  const path = tokenPath(d.prop); const raw = d.value.trim();
  const alias = raw.match(/^var\((--[\w-]+)\)$/);
  let entry;
  if (alias) entry = { $type: tokens.flat[tokenPath(alias[1])]?.$type ?? 'unknown', $value: `{${tokenPath(alias[1])}}` };
  else {
    const type = typeOf(path, raw);
    let value = raw;
    if (type === 'fontFamily') value = raw.split(',').map(s => s.trim().replace(/^"|"$/g, ''));
    if (type === 'number' || type === 'fontWeight') value = Number(raw);
    entry = { $type: type, $value: value };
  }
  if (entry.$type === 'unknown') report.unknown.push({ where: 'token', name: d.prop, value: raw });
  tokens.flat[path] = entry;
  const [g, n] = path.split('.');
  (tokens.tree[g] ??= {})[n] = entry;
});
const themes = { [THEME]: tokens.tree[SEMANTIC] };
for (const [name, rule] of Object.entries(themeRules)) {
  const sem = { ...tokens.tree[SEMANTIC] };
  rule.walkDecls(/^--/, d => {
    const path = tokenPath(d.prop); const alias = d.value.trim().match(/^var\((--[\w-]+)\)$/);
    if (!path.startsWith(`${SEMANTIC}.`) || !(path in tokens.flat) || !alias) {
      report.unknown.push({ where: `theme ${name}`, name: d.prop, reason: 'a theme changes an existing semantic token to a reference' }); return;
    }
    sem[path.slice(SEMANTIC.length + 1)] = { $type: tokens.flat[path].$type, $value: `{${tokenPath(alias[1])}}` };
  });
  themes[name] = sem;
}
const styleGroups = Object.keys(tokens.tree).filter(g => g !== PRIMITIVES && g !== SEMANTIC);
if (styleGroups.length !== 1) report.unknown.push({ where: 'token groups', value: styleGroups, reason: 'one component group expected' });
styleGroup = styleGroups[0];
// Style tokens: local name -> literal value or reference. No $type: the style is not a token file.
const styleTokens = Object.fromEntries(Object.entries(tokens.tree[styleGroup]).map(([n, t]) => {
  const m = typeof t.$value === 'string' && t.$value.match(/^\{([^}]+)\}$/);
  return [n, m ? ref(m[1]) : t.$value];
}));

// ---------- markup of the page ----------
const page = readFileSync(join(src, 'screen.html'), 'utf8');
function parseElement(html, start) { // tiny parser: enough for the button markup
  const open = html.slice(start).match(/^<(\w+)([^>]*)>/);
  const tag = open[1]; const attrs = Object.fromEntries([...open[2].matchAll(/([\w-]+)="([^"]*)"/g)].map(m => [m[1], m[2]]));
  let i = start + open[0].length; const children = []; let text = '';
  while (!html.startsWith(`</${tag}>`, i)) {
    if (html[i] === '<') { const c = parseElement(html, i); children.push(c.node); i = c.end; }
    else { text += html[i]; i++; }
  }
  return { node: { tag, attrs, children, text: text.trim() }, end: i + tag.length + 3 };
}
const btnAt = page.search(new RegExp(`<\\w+ class="${COMPONENT}"`));
const markup = parseElement(page, btnAt).node;
const partOf = cls => cls === COMPONENT ? 'root' : cls?.startsWith(`${COMPONENT}__`) ? cls.slice(COMPONENT.length + 2) : null;

// ---------- style rules ----------
const css = postcss.parse(readFileSync(join(src, 'button.css'), 'utf8'));
const pseudoParts = new Map(); // ::before -> part name from the comment "part: <name>"
const keyframes = new Set();
css.walkAtRules('keyframes', r => keyframes.add(r.params));

function readSelector(sel, rule) {
  // Returns { part, state, not, rank } or { skip: reason }. rank is the CSS specificity.
  let part = null, state = null, not = [], pseudo = null, skip = null;
  const rank = [0, 0, 0];
  const ast = selectorParser().astSync(sel);
  let afterCombinator = false;
  ast.nodes[0].nodes.forEach(n => {
    if (n.type === 'combinator') { afterCombinator = true; return; }
    if (n.type === 'class') {
      rank[1]++;
      const p = partOf(n.value);
      if (p) { part = afterCombinator || p !== 'root' ? p : (part ?? 'root'); return; }
      if (STATE_HOOKS[n.value]) { state = STATE_HOOKS[n.value]; return; }
      skip = `modifier class .${n.value} is not a part or a state`; return;
    }
    if (n.type === 'pseudo' && n.value.startsWith('::')) { rank[2]++; pseudo = n.value; return; }
    if (n.type === 'pseudo' && n.value === ':not') {
      n.nodes.forEach(s => s.nodes.forEach(x => { rank[1]++; not.push(x.value.replace(/^:/, '')); }));
      return;
    }
    if (n.type === 'pseudo') { rank[1]++; const s = n.value.replace(/^:/, ''); if (STATES.includes(s)) state = s; else skip = `pseudo-class ${n.value}`; return; }
    if (n.type === 'tag') { rank[2]++; return; }
  });
  if (pseudo) {
    let name = pseudoParts.get(pseudo);
    rule.walkComments(c => { const m = c.text.match(/^part:\s*([\w-]+)$/); if (m) name = m[1]; });
    if (!name) { name = pseudo.slice(2); report.unknown.push({ where: sel, reason: `pseudo part with no "part:" comment; named ${name}` }); }
    pseudoParts.set(pseudo, name);
    part = name;
  }
  return skip ? { skip } : { part, state, not, rank };
}

// CSS box-shadow -> "x y [blur [spread]] color, ..." (all shadows are inset; zero blur and spread at the end are left out)
function readShadow(value) {
  if (value.trim() === 'none') return 'none';
  return splitArgs(valueParser(value).nodes).map(parts => {
    const items = parts.filter(n => n.type !== 'space');
    const inset = items[0]?.value === 'inset';
    if (!inset) report.unknown.push({ where: 'box-shadow', value: 'outer shadow' });
    const words = items.slice(inset ? 1 : 0).map(n => valueParser.stringify(convertNode(n)));
    const color = words.pop();
    while (words.length > 2 && words[words.length - 1] === '0') words.pop();
    return [...words, color].join(' ');
  }).join(', ');
}

const rules = []; // { part, key, conditions, rank, order, set }
css.walkRules(rule => {
  if (rule.parent.type === 'atrule') return; // keyframe steps
  const selectors = rule.selectors.map(s => readSelector(s, rule));
  const first = selectors[0];
  if (first.skip) { report.skippedRules.push({ file: 'button.css', rule: rule.selector, reason: first.skip }); return; }
  selectors.slice(1).forEach((s, i) => {
    if (s.skip || s.part !== first.part || s.state !== first.state)
      report.unknown.push({ where: 'selector list', value: rule.selectors[i + 1], reason: 'does not match the first selector' });
  });
  const set = {};
  rule.walkDecls(d => {
    const prop = d.prop;
    if (IGNORED[prop]) { report.ignored.push({ rule: rule.selectors[0], prop, value: d.value, reason: IGNORED[prop] }); return; }
    if (prop === 'box-shadow') { set['inset-shadow'] = readShadow(d.value); return; }
    if (prop === 'filter') {
      const m = d.value.match(/^brightness\((.+)\)$/);
      if (m) set.brightness = refText(m[1]); else if (d.value === 'none') set.brightness = '1';
      else report.unknown.push({ where: 'filter', value: d.value });
      return;
    }
    if (prop === 'animation') {
      const words = valueParser(d.value).nodes.filter(n => n.type !== 'space');
      const name = words.find(n => n.type === 'word' && keyframes.has(n.value))?.value;
      const duration = words.find(n => n.type === 'function' && n.value === 'var') ?? words.find(n => /m?s$/.test(n.value));
      const easing = words.find(n => /^(ease|linear|ease-in|ease-out|ease-in-out)$/.test(n.value))?.value ?? 'ease';
      set.behavior = `${name} ${valueParser.stringify(convertNode(duration))} ${easing}`;
      return;
    }
    if (!RENAME[prop]) { report.unknown.push({ where: rule.selectors[0], prop, value: d.value }); return; }
    set[RENAME[prop]] = refText(d.value);
  });
  if (!Object.keys(set).length) return;
  const key = [first.state, ...first.not.map(n => `!${n}`)].filter(Boolean).join(' ');
  rules.push({ part: first.part, key, conditions: (first.state ? 1 : 0) + first.not.length, rank: first.rank, order: rules.length, set });
});

// The JSON has no rank: more conditions in the key win, then file order.
// Check that this gives the same winner as the CSS specificity for each pair of rules that set the same property.
const cssFirst = (a, b) => a.rank[0] - b.rank[0] || a.rank[1] - b.rank[1] || a.rank[2] - b.rank[2] || a.order - b.order;
const jsonFirst = (a, b) => a.conditions - b.conditions || a.order - b.order;
for (const a of rules) for (const b of rules) {
  if (a.order >= b.order || a.part !== b.part) continue;
  const shared = Object.keys(a.set).filter(k => k in b.set);
  if (shared.length && Math.sign(cssFirst(a, b)) !== Math.sign(jsonFirst(a, b)))
    report.rankConflicts.push({ part: a.part, rules: [a.key || '(base)', b.key || '(base)'], props: shared });
}

// Shorthands: a base patch with insets gets "inset" (top right bottom left); align-x + align-y -> "align".
function compact(set, key) {
  const sides = ['top', 'right', 'bottom', 'left'];
  const result = {};
  const insets = sides.filter(s => `inset-${s}` in set);
  for (const [k, v] of Object.entries(set)) {
    if (k.startsWith('inset-') && k !== 'inset-shadow' && key === '' && insets.length > 1) {
      if (!('inset' in result)) result.inset = sides.map(s => set[`inset-${s}`] ?? 'auto').join(' ');
      continue;
    }
    if (k === 'align-x' || k === 'align-y') {
      if (!('align' in result)) result.align = set['align-x'] === set['align-y'] ? set['align-x'] : `${set['align-x'] ?? 'start'} ${set['align-y'] ?? 'start'}`;
      continue;
    }
    result[k] = v;
  }
  return result;
}
const parts = {};
for (const r of rules) {
  const p = parts[r.part] ??= {};
  if (r.key in p) report.unknown.push({ where: r.part, value: r.key, reason: 'two rules with the same part and state' });
  p[r.key] = compact(r.set, r.key);
}
const style = { style: styleGroup, for: COMPONENT, tokens: styleTokens, parts };

// ---------- component: the markup tree plus the pseudo parts of the root, first ----------
let slot = null;
function toTree(el) {
  const id = partOf(el.attrs.class);
  const kids = el.children.map(toTree);
  if (id === 'root') [...pseudoParts.values()].reverse().forEach(p => kids.unshift(p));
  if (el.text && !el.children.length) slot = id;
  return kids.length ? { [id]: kids } : id;
}
const component = {
  component: COMPONENT,
  extends: `html:${markup.tag}`,
  parts: toTree(markup),
  slot,
  states: STATES.filter(s => rules.some(r => r.key.split(' ')[0] === s)),
  style: styleGroup,
};

// ---------- screen ----------
const screenCss = postcss.parse(page.match(/<style>([\s\S]*?)<\/style>/)[1]);
const ruleOf = sel => { let r; screenCss.walkRules(x => { if (x.selector === sel) r = x; }); return r; };
const declOf = (r, p) => r?.nodes.find(n => n.prop === p)?.value;
const stage = ruleOf('.stage'); const corner = ruleOf('.corner');
const anchorV = declOf(corner, 'bottom') ? 'bottom' : 'top'; const anchorH = declOf(corner, 'right') ? 'right' : 'left';
const labelText = (function find(n) { return n.text || n.children.map(find).find(Boolean); })(markup);
styleGroup = null; // the screen uses only theme references
const screen = {
  screen: 'screen',
  size: [parseInt(declOf(stage, 'width')), parseInt(declOf(stage, 'height'))],
  theme: THEME,
  background: refText(declOf(stage, 'background')),
  nodes: [{
    id: markup.attrs.id, component: COMPONENT, text: labelText, anchor: `${anchorV}-${anchorH}`,
    [`inset-${anchorH}`]: refText(declOf(corner, anchorH)),
    [`inset-${anchorV}`]: refText(declOf(corner, anchorV)),
  }],
};

for (const f of ['tokens.json', `${COMPONENT}.manifest.json`]) rmSync(join(out, f), { force: true }); // old one-file layout
const write = (f, o) => { mkdirSync(dirname(join(out, f)), { recursive: true }); writeFileSync(join(out, f), fmt(o) + '\n'); };
write('primitives.json', { [PRIMITIVES]: tokens.tree[PRIMITIVES] });
for (const [name, sem] of Object.entries(themes)) write(`themes/${name}.json`, { [SEMANTIC]: sem });
write(`styles/${styleGroup ?? style.style}.json`, style);
write(`components/${COMPONENT}.json`, component);
write('screen.json', screen);
write('extract-report.json', report);
console.log(`primitives ${Object.keys(tokens.tree[PRIMITIVES]).length}, themes ${Object.keys(themes).join(' ')}, style tokens ${Object.keys(styleTokens).length}, patches ${rules.length}`);
console.log(`ignored ${report.ignored.length}, skipped rules ${report.skippedRules.length}, unknown ${report.unknown.length}, unmapped vars ${report.unmappedVars.length}, rank conflicts ${report.rankConflicts.length}`);
