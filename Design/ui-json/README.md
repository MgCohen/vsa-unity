# Component JSON spike

Four layer files describe `ds-button` as a chain of references. HTML writes the files. Unity reads them and builds the button with no sprites. All six steps of the [Component JSON Plan](https://claude.ai/artifact/4zSBKrz8oAkXN2aPnbkMSt) pass.

| File | Layer | Holds | Lines |
|---|---|---|---|
| `components/ds-button.json` | Component | Parts, slot, states, style name | 8 |
| `styles/button.json` | Style | Local tokens, and the properties of each part and state | 51 |
| `themes/default.json`, `themes/mint.json` | Theme | `sem.*` → `prim.*` (DTCG). Each theme file is complete. | 21 each |
| `primitives.json` | Primitives | `prim.*` raw values (DTCG) | 29 |

```
components/ds-button.json   "style": "button"            parts: root → lip, face → label
styles/button.json          face "": background: gradient(down, {top}, {bottom})
                            tokens: top → {sem.action-top}
themes/default.json         sem.action-top → {prim.gold-300}
primitives.json             prim.gold-300 = #ffd760
```

A style patch has a state key: `""` (base), `"hover !disabled"`, `"focus-visible"`. The rank of a patch is the number of conditions in its key. A higher rank wins, then the later patch.

## Results

| Check | Result | Evidence |
|---|---|---|
| 1.1 Each `var()` has a token path | 0 unmapped | `out/extract-report.json`, `unmappedVars` |
| 1.2 Each rule has a patch or a reason | 9 patches, 13 ignored declarations, 2 skipped rules, each with a reason | `out/extract-report.json` |
| 2.1 Extractor output equals the hand-written target | 6 of 6 files equal | `tools/check.mjs`, `expected/`, `out/` |
| 2.2 The rank from the state key gives the CSS winner | 0 conflicts with the CSS specificity | `out/extract-report.json`, `rankConflicts` |
| 3.1 Browser samples | 6 states, real forced pseudo-states | `out/samples.json`, `tools/samples.mjs` |
| 3.2 Node resolver equals the samples | Gold: 60 of 60. Mint: 60 of 60. | `out/verify-html.json`, `out/verify-html-mint.json` |
| 3.3 Rank rule is necessary | File order only: 59 of 60 (pressed + focused) | `out/verify-html-no-rank.json` |
| 4.1, 5.1 Unity values equal the samples | 12 of 12 (6 states × 2 themes) | `results/unity-tests.txt`, `ValuesEqualBrowserSamples` |
| 4.2 A missing theme token stops the build, and the saved assets do not change | Pass | `MissingThemeTokenStopsTheBuild` |
| 5.1 Unity captures match HTML | Gold: mean difference 1.9 to 2.5 of 255. Mint: 1.9 to 2.5. | `captures/compare.json`, `captures/compare-states.png`, `captures/compare-mint.json`, `captures/compare-states-mint.png` |
| 7.1 A theme changes only the semantic layer | The same prefab and style, `SetTheme(mint)`: `top → sem.action-top → prim.mint-300 = #6ff2c2`. The saved style set keeps the default theme. | `ThemeChangesOnlyTheSemanticLayer` |
| 5.2 `wobble` gives one warning, the button builds | Pass | `UnknownBehaviorGivesOneWarningAndBuilds` |
| 5.3 Touch video through the real input path | Miss: 0 clicks. Tap: 1 click | `captures/unity-touch.mp4`, `unity/RecordTouch.cs` |
| 5.4 The four sketch defects | 4 tests pass | `LabelReturnsToItsRestPlace`, `PressedFaceMovesDown`, `HoverReturnsAfterAClick`, `KeyboardSelectIsFocusVisible` |
| 6.1 Unity box equals the browser box | 1536, 908, 320 × 108 in both | `captures/compare.json`, `buttonBox` |
| 6.2 Screen capture matches HTML | Mean difference 0.04 | `captures/compare.json`, `captures/screen-split.png` |

Unity tests: 21 of 21 pass (`Assets/UISpike/UiJson/Tests/UiJsonTests.cs`).

## Findings

| Finding | What the spike does |
|---|---|
| File order does not give the CSS cascade. Pressed + focused: `:active:not(:disabled)` (0,4,0) wins over `:focus-visible` (0,3,0), which comes later in the file. | The rank of a patch is the number of conditions in its state key. The extractor compares this rank with the CSS specificity for each pair of rules that set the same property, and reports each conflict. |
| The `.is-*` test hook classes rank lower than the real states. With hooks, pressed + focused shows the focus ring. | The sampler forces real pseudo-states with CDP `CSS.forcePseudoState`. `tools/samples-hooks.mjs` keeps the wrong result as evidence. |
| A pseudo-element has no name in CSS. | A `/* part: lip */` comment in the rule gives the name. |
| CSS `letter-spacing` adds space after the last letter. TMP does not. | The text gets a right margin equal to the spacing. |
| An inset shadow with alpha blends over the fill. | The box paints the fill, then each shadow, "source over". |
| A font family list (`"Inter", sans-serif`) is a list. | DTCG `fontFamily` keeps the array. Unity uses the first name. |
| Unity serializes a null string as `""`. | Each check of an optional string uses `IsNullOrEmpty`. |
| A MonoBehaviour must be in a file with its class name, or the prefab loses it. | `PressBehavior.cs` |
| `StandaloneInputModule` ignores input when the application has no focus. The automated Editor has no focus. | `RecordTouch.cs` calls `EventSystem.OnApplicationFocus(true)`. |
| Edit Mode does not call `OnEnable` and `OnDisable` of `EventSystem`. | The tests call them by reflection. The button keeps its own select flag. |
| `EditorSceneManager.NewScene` unloads each asset that no open scene refers to, also an asset made in the same build. After the unload, the C# reference is equal to `null`. | `BuildScreen` loads the theme set again by its asset path after `NewScene`. |

## Known gaps

- A theme in CSS is a `[data-theme="<name>"]` rule on the `html` element that changes `--sem-*` tokens only. The component tokens are on `:root`, so the theme attribute must be on that element.
- `SetTheme` makes a copy of the style set for one button at run time. The screen builds with the theme in `screen.json`.
- `radial-gradient` has no applier. The screen uses `Assets/UISpike/Art/bg.png` and the build gives a warning.
- Fonts and the theme resolve at import: `font-family` + `font-weight` → TMP asset `Inter-SemiBold SDF`. A change of the theme or the font needs a new build.
- Only `gradient(down, …)` is supported. Box edges have no anti-aliasing on the curves.
- `brightness` multiplies the sRGB values. This is the CSS rule, but only tested at 1.08.
- The property list is a static table (`UiProperties.Known`), not an attribute registry.

## Run

```
cd Design/ui-json/tools
npm install
node extract.mjs && node check.mjs
node samples.mjs && node verify-html.mjs
node samples.mjs --theme mint && node verify-html.mjs --theme mint
node sync.mjs
unity command uijson build
unity command uijson capture
unity command uijson capture --theme mint
unity command test run --filter UiJson.Tests --filter-type Assembly
```

## Files

| Path | Role |
|---|---|
| `expected/` | Step 1 target, written by hand: the four layer files and `screen.json` |
| `tools/fmt.mjs` | JSON writer that keeps a short object on one line |
| `tools/extract.mjs` | Static extractor (postcss) |
| `tools/samples.mjs` | Browser samples and captures (Edge, CDP) |
| `tools/resolve.mjs`, `tools/verify-html.mjs` | HTML-side resolver and check |
| `tools/sync.mjs` | Copies the layer files to `Assets/UISpike/Json`, writes the `wobble` case |
| `Assets/UISpike/UiJson/Runtime/` | `UiTokenSet` (style set → theme set fallback), `UiBox`, `UiStyledButton`, `UiProperties`, `PressBehavior` |
| `Assets/UISpike/UiJson/Editor/` | Importer (shorthands → longhand properties) and the `uijson` CLI commands |
| `captures/compare.html` | Interactive comparison and the live HTML button |
