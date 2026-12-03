// Static extractor: reads tokens.css, button.css and screen.html, writes the component JSON.
// The output keeps references ({group.name}), never resolved values. No browser.
// Run: node extract.mjs   (paths are relative to this folder)
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import postcss from 'postcss';
import valueParser from 'postcss-value-parser';
import selectorParser from 'postcss-selector-parser';

const here = dirname(fileURLToPath(import.meta.url));
const src = join(here, '..', '..', 'button-spike');
const out = join(here, '..', 'out');
const COMPONENT = 'ds-button';

// Native elements: the L0 API comes from the HTML standard, not from the CSS.
const NATIVE = {
  button: {
    attributes: [{ name: 'disabled', type: { text: 'boolean' }, source: 'native' }],
    events: [{ name: 'click', source: 'native' }],
  },
};
// Classes that the test pages set to show a state without a pointer.
const STATE_HOOKS = { 'is-hover': 'hover', 'is-pressed': 'active', 'is-focus': 'focus-visible', 'is-disabled': 'disabled' };
const STATES = ['hover', 'active', 'focus-visible', 'disabled'];
// Declarations with no meaning for the target, and the reason.
const IGNORED = {
  position: 'parts use insets',
  display: 'layout mode; align-x and align-y carry it',
  'box-sizing': 'border-box is the only model in the JSON',
  padding: 'reset of the native button',
  border: 'reset of the native button',
  cursor: 'pointer cursor has no touch meaning',
  outline: 'reset; focus uses inset-shadow',
  '-webkit-tap-highlight-color': 'browser only',
  content: 'marks a pseudo part; anatomy has it',
};
const RENAME = {
  width: 'width', height: 'height', 'border-radius': 'radius', background: 'background',
  'font-family': 'font-family', 'font-weight': 'font-weight', 'font-size': 'font-size',
  'letter-spacing': 'letter-spacing', 'text-transform': 'text-transform', color: 'color',
  left: 'inset-left', right: 'inset-right', top: 'inset-top', bottom: 'inset-bottom',
  'align-items': 'align-y', 'justify-content': 'align-x',
};

const report = { ignored: [], unknown: [], skippedRules: [], unmappedVars: [] };

// ---------- tokens ----------
const tokenPath = name => { // --button-depth-pressed -> button.depth-pressed
  const n = name.replace(/^--/, ''); const i = n.indexOf('-');
  return i < 0 ? n : `${n.slice(0, i)}.${n.slice(i + 1)}`;
};
const refText = value => valueParser.stringify(valueParser(value).nodes.map(convertNode));
function convertNode(node) {
  if (node.type === 'function' && node.value === 'var') {
    const name = node.nodes[0].value;
    if (!tokens.flat[tokenPath(name)]) report.unmappedVars.push(name);
    return { type: 'word', value: `{${tokenPath(name)}}` };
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

const tokens = { tree: {}, flat: {} };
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
tokensCss.walkDecls(/^--/, d => {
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

// ---------- anatomy from the page ----------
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

// ---------- styles ----------
const css = postcss.parse(readFileSync(join(src, 'button.css'), 'utf8'));
const pseudoParts = new Set();
const keyframes = new Set();
css.walkAtRules('keyframes', r => keyframes.add(r.params));

function readSelector(sel) {
  // Returns { part, state, not, rank } or { skip: reason }.
  let part = null, state = null, not = [], pseudo = null, skip = null;
  const rank = [0, 0, 0];
  const ast = selectorParser().astSync(sel);
  const compound = ast.nodes[0].nodes;
  let afterCombinator = false;
  compound.forEach(n => {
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
  if (pseudo) { const id = pseudo.slice(2); pseudoParts.add(id); part = id; }
  return skip ? { skip } : { part, state, not, rank };
}

function readShadow(value) {
  if (value.trim() === 'none') return [];
  return splitArgs(valueParser(value).nodes).map(parts => {
    const items = parts.filter(n => n.type !== 'space');
    const inset = items[0]?.value === 'inset';
    if (!inset) report.unknown.push({ where: 'box-shadow', value: 'outer shadow' });
    const rest = items.slice(inset ? 1 : 0).map(n => valueParser.stringify(convertNode(n)));
    const [x, y, blur = '0', spread = '0'] = rest.length === 5 ? rest : rest.length === 4 ? [...rest.slice(0, 3), '0'] : [...rest.slice(0, 2)];
    return { x, y, blur, spread, color: rest[rest.length - 1] };
  });
}

const styles = []; const behaviors = [];
css.walkRules(rule => {
  if (rule.parent.type === 'atrule') return; // keyframe steps
  const selectors = rule.selectors.map(readSelector);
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
      const b = { name, on: first.part };
      if (first.state) b.if = { state: first.state, ...(first.not.length ? { not: first.not } : {}) };
      behaviors.push({ ...b, duration: valueParser.stringify(convertNode(duration)), easing });
      return;
    }
    if (!RENAME[prop]) { report.unknown.push({ where: rule.selectors[0], prop, value: d.value }); return; }
    set[RENAME[prop]] = refText(d.value);
  });
  if (!Object.keys(set).length) return;
  const patch = { on: first.part };
  if (first.state) patch.if = { state: first.state, ...(first.not.length ? { not: first.not } : {}) };
  patch.rank = first.rank;
  patch.set = set;
  styles.push(patch);
});

// anatomy: the markup tree plus the pseudo parts of the root, first
function toAnatomy(el) {
  const cls = el.attrs.class; const id = partOf(cls);
  const node = { id, element: el.tag, class: cls };
  const kids = el.children.map(toAnatomy);
  if (id === 'root') pseudoParts.forEach(p => kids.unshift({ id: p, pseudo: `::${p}` }));
  if (el.text && !el.children.length) node.slot = '';
  if (kids.length) node.children = kids;
  return node;
}
const anatomy = toAnatomy(markup);
const slotPart = (function find(n) { return n.slot === '' ? n.id : (n.children ?? []).map(find).find(Boolean); })(anatomy);

const usedStates = STATES.filter(s => styles.some(p => p.if?.state === s));
const native = NATIVE[markup.tag] ?? {};
const manifest = {
  schemaVersion: '2.1.0',
  modules: [{
    kind: 'css-module', path: 'button.css',
    declarations: [{
      kind: 'class', name: COMPONENT,
      attributes: native.attributes ?? [], events: native.events ?? [],
      slots: [{ name: '', part: slotPart }],
      cssStates: usedStates.map(name => ({ name })),
      ui: { version: 1, extends: `html:${markup.tag}`, tokens: 'tokens.json', anatomy, styles, behaviors },
    }],
  }],
};

// ---------- screen ----------
const screenCss = postcss.parse(page.match(/<style>([\s\S]*?)<\/style>/)[1]);
const ruleOf = sel => { let r; screenCss.walkRules(x => { if (x.selector === sel) r = x; }); return r; };
const declOf = (r, p) => r?.nodes.find(n => n.prop === p)?.value;
const stage = ruleOf('.stage'); const corner = ruleOf('.corner');
const anchorV = declOf(corner, 'bottom') ? 'bottom' : 'top'; const anchorH = declOf(corner, 'right') ? 'right' : 'left';
const btnId = markup.attrs.id;
const labelText = (function find(n) { return n.text || n.children.map(find).find(Boolean); })(markup);
const screen = {
  screen: 'screen',
  size: [parseInt(declOf(stage, 'width')), parseInt(declOf(stage, 'height'))],
  tokens: 'tokens.json',
  background: refText(declOf(stage, 'background')),
  nodes: [{
    id: btnId, component: COMPONENT, text: labelText, anchor: `${anchorV}-${anchorH}`,
    [`inset-${anchorH}`]: refText(declOf(corner, anchorH)),
    [`inset-${anchorV}`]: refText(declOf(corner, anchorV)),
  }],
};

mkdirSync(out, { recursive: true });
const write = (f, o) => writeFileSync(join(out, f), JSON.stringify(o, null, 2) + '\n');
write('tokens.json', tokens.tree);
write(`${COMPONENT}.manifest.json`, manifest);
write('screen.json', screen);
write('extract-report.json', report);
console.log(`tokens ${Object.keys(tokens.flat).length}, patches ${styles.length}, behaviors ${behaviors.length}`);
console.log(`ignored ${report.ignored.length}, skipped rules ${report.skippedRules.length}, unknown ${report.unknown.length}, unmapped vars ${report.unmappedVars.length}`);
