# ds-basic: an atomic design system from CSS to Unity

A basic design system goes from the CSS source to uGUI, one layer at a time. The CSS is the source. The extractor writes one JSON file for each layer, and Unity builds token sets, a style set, two component prefabs and a gallery scene from these files. All 8 layers of the [ds-basic plan](https://claude.ai/artifact/XBDyq5bPMYyzJUCjS6pK77) pass in two themes.

| # | Layer | CSS source | JSON | Unity |
|---|---|---|---|---|
| 1 | Primitives | `tokens.css` `:root --prim-*` | `primitives.json` (32 lines) | `Built/primitives.asset` (`DsTokens`) |
| 2 | Theme | `tokens.css` `--sem-*`, `[data-theme="dark"]` | `themes/light.json`, `themes/dark.json` (18 lines each) | `Built/theme-<t>.asset`, fallback: primitives |
| 3 | Styles | `styles.css` `--type-*`, `--surface-*` | `styles.json` (63 lines) | `Built/styles.asset` (`DsStyles`) |
| 4 | Box atom | `atoms.css` `.ds-box[data-surface]` | The surface fields | `DsBox` |
| 5 | Text atom | `atoms.css` `.ds-text[data-type]` | The type fields | `DsText` (TMP) |
| 6 | Stack atom | `layout.css` `.ds-stack`, `pages/tokens.css` | The layout fields of a part or a page node | `DsStack` |
| 7 | Components | `components/*.css`, `pages/samples.html` | `components/ds-button.json` (22 lines), `components/ds-title-bar.json` (8 lines) | `Built/ds-button.prefab`, `Built/ds-title-bar.prefab` (`DsComponent`) |
| 8 | Variants | `[data-size]`, `[data-align]` rules, and the sample instances | `variants` in each component file | `DsComponent.SetVariant` |
| Page | Token page | `pages/tokens.html`, `pages/tokens.css` | `pages/tokens.json` (60 lines) | A page in `Built/DsGallery.unity` (`DsStack`, `DsSwatch`) |

```
components/ds-button.json   root: "atoms": "box stack", "surface": "action"
styles.json                 surface action "hover !disabled": "fill": "{sem.accent-hover}"
themes/light.json           sem.accent-hover → {prim.blue-600}
primitives.json             prim.blue-600 = #1f56e0
```

## Rules of the layers

- A theme changes the `--sem-*` roles only. Each theme file is complete.
- A style is a group of variables with one name: `--type-<name>-<field>` or `--surface-<name>[-<state>]-<field>`. Type fields: `font`, `size`, `weight`, `leading`. Surface fields: `fill`, `ink`, `line`, `line-width`, `radius`, `ring`, `ring-width`.
- The wiring rules in `atoms.css` connect each field to a CSS property. The selector of a wiring rule gives the state key: `:hover:not(:disabled)` → `"hover !disabled"`. The rank of a patch is the number of conditions in its key. A higher rank wins, then the later patch.
- A component is made of atoms and style names. It does not contain another component. The button and the title bar share the box, text and stack atoms and the style set.
- A part has style names (`surface`, `type`) and layout fields (`width`, `height`, `padding`, `gap`, `justify`, `align`, `grow`, `text-align`).
- A variant value is a patch of part fields. It selects another style for a part, or changes a layout value. The first value of an axis is its default.
- The extractor finds a variant in two places. A `[data-<axis>="<value>"]` rule in the component CSS gives the layout changes. A sample instance with `data-variant="<axis>=<value>"` gives the style changes, by a comparison with the default instance.
- The text color comes from the `ink` of the nearest box, as CSS `color` inherits.

## Run

1. `cd Design/ds-basic/tools`, then `npm ci`.
2. `node extract.mjs`: writes the layer files to `out/`.
3. `node samples.mjs`: records the browser values and the HTML captures of both pages for each theme (headless Edge).
4. `node check.mjs`: compares `out/` with `expected/`, and the resolved JSON with the browser values.
5. `node sync.mjs`: copies `out/` to `Assets/DsBasic/Json`.
6. `unity command dsbasic build`: builds the assets in `Assets/DsBasic/Built`.
7. `unity command test run --filter DsBasic.Tests --filter-type Assembly`.
8. `unity command dsbasic capture`: renders each instance and state in each theme, and compares with the HTML captures.

## Results

| Check | Result | Evidence |
|---|---|---|
| Extractor output equals the targets | 9 of 9 files | `tools/check.mjs`, `expected/` |
| Rank order gives the CSS winner | 0 conflicts | `out/extract-report.json`, `rankConflicts` |
| Two variant patches together give the markup of a two-axis instance | `kind=quiet size=sm`: pass | `out/extract-report.json`, `compositions` |
| Layers 1 to 3: each CSS variable equals the resolved JSON value | 84 of 84 variables, light and dark | `tools/check.mjs`, `TokensAndStylesEqualTheBrowser` |
| Layers 4 to 8: style and layout values equal the browser, each instance × state × theme | Node: 995 checks with the token page, 0 fails. Unity: 52 of 52 cases. | `tools/check.mjs`, `InstanceEqualsTheBrowser` |
| Stack math: root size and part boxes | Text width ±1 px, all other values ±0.5 px. "Cancel": TMP 53.74 px, browser 53.75 px. | `InstanceEqualsTheBrowser` |
| The tests find a broken stack | The stack with no line width in the inset: 28 of 60 tests fail | Break in place, then restore |
| Token page: a column of two rows, a gap in each stack, 26 swatches | Each box and fill equals the browser, light and dark. A stack with no gap: both cases fail. | `TokenPageEqualsTheBrowser` |
| Captures: Unity against HTML | 27 of 27 sizes equal in each theme. Token page: mean difference 0.2. Components: 1.3 to 7.9 (light), 1.0 to 8.6 (dark) of 255, at the text edges only. Accepted. | `captures/compare.json`, `captures/compare-light.png`, `captures/compare-dark.png` |
| Touch video through the real uGUI input path | 3 clicks of 3. The theme button changes all components to dark and back. | `captures/unity-touch.mp4`, `unity/RecordTouch.cs` |
| An Inspector edit of a token reaches the components at once, in Edit Mode | Pass. With no cache clear: the test fails with the old value. | `InspectorEditOfATokenAppliesTheComponents`, `captures/inspector-edit/before-after.png` |
| A missing theme token stops the build | Pass | `MissingThemeTokenStopsTheBuild` |
| A theme changes only the semantic layer | Pass | `ThemesChangeOnlyTheSemanticLayer`, `ChainShowsEachLayer` |
| No component inside a component | Pass | `ComponentsShareAtomsAndStylesNotEachOther` |

Unity tests: 63 of 63 pass (`results/unity-tests.txt`).

## Findings

| Finding | What the spike does |
|---|---|
| The browser gives `text-align: center` to a `<button>`, and the label inherits it. The Node check found it. | The text atom sets `text-align: left`. A part can change it with `text-align`. |
| CSS `box-sizing: border-box` puts the border inside the height. The title bar is 56 px with a 1 px bottom line, so the title is at y = 15, not 15.5. | `DsStack` adds the line width of the box on the same object to the padding. |
| An inset `box-shadow` is inside the border. | `DsBox` draws the ring as a band with the spread line + ring, under the line. |
| A border on one side is not a band with a spread. | `DsBox` draws one band for each side with a width, moved to that side. |
| The browser places a box at a fractional x (117.67 px). Unity draws at whole pixels. | The capture differences are at the text edges only. The button captures have a higher mean than the title bars (2.9), because the text is a larger part of a small box. |
| A `file://` page cannot read `cssRules` (cross origin). | `samples.mjs` reads the variable names from the CSS files. |
| A stack with no width or height kept the default rect size (100 × 100). The token page test found it. | As CSS: no height is the content height. No width is the content width in a parent stack, and the rect width out of a stack. |
| `DsTokens` keeps a cache of its entries that is not serialized. An Inspector edit did not clear it, and no component knew of the edit. | `DsTokens.OnValidate` clears the cache and sends `Changed`. `DsTokensWatcher` (Editor) applies each component and swatch in the open scenes that uses the set. |
| A scene that a test makes dirty makes the next test run wait on a hidden save prompt (time-out). | A `TearDown` opens an empty scene after a test that leaves the scene dirty. |
| `EditorUtility.CopySerialized` also copies the name. A new instance has an empty name. | `Save` sets the name from the asset path first. |

## Known gaps

- The extractor reads the pages with a small tag reader. It supports the markup of `pages/samples.html` and `pages/tokens.html` only. A page rule must be one class selector.
- Fonts resolve at import. A type style with another family or weight needs a TMP font asset with the name `<Family>-<Weight> SDF`. The spike uses `Assets/UISpike/Fonts/Inter-SemiBold SDF.asset`.
- `DsStack` supports one line: no wrap, no shrink, `grow` only as `flex: N 1 0`.
- The gallery scene puts a component with no width in a `DsFrame` of 360 px, the `.frame` width of the sample page. The width is in code.
- A child of a column stack does not stretch: `align` supports `start`, `center` and `end` only.
- Box edges have no anti-aliasing on the curves.
- `focus-visible` in Unity is a select that does not come from the pointer.
- An edit in a Unity token asset stays in Unity only. The next `dsbasic build` writes the JSON values into the asset again. To keep a Unity palette, make a new theme asset (Create → DsBasic → Tokens) with the primitives as its fallback.
