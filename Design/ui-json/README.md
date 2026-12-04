# Component JSON spike

One JSON file describes `ds-button` as a chain of references. HTML writes the file. Unity reads it and builds the button with no sprites. All six steps of the [Component JSON Plan](https://claude.ai/artifact/4zSBKrz8oAkXN2aPnbkMSt) pass.

```
ds-button                               manifest   L0 component
└─ face                                 anatomy    L1 part
   └─ background: gradient(down, {button.top}, …)  L2 patch
      └─ button.top → sem.action-top → prim.gold-300 = #ffd760   L3 tokens
```

## Results

| Check | Result | Evidence |
|---|---|---|
| 1.1 Each `var()` has a token path | 0 unmapped | `out/extract-report.json`, `unmappedVars` |
| 1.2 Each rule has a patch or a reason | 9 patches, 13 ignored declarations, 2 skipped rules, each with a reason | `out/extract-report.json` |
| 2.1 Extractor output equals the hand-written target | 3 of 3 files equal | `tools/check.mjs`, `expected/`, `out/` |
| 3.1 Browser samples | 6 states, real forced pseudo-states | `out/samples.json`, `tools/samples.mjs` |
| 3.2 Node resolver equals the samples | 60 of 60 | `out/verify-html.json` |
| 3.3 Rank rule is necessary | File order only: 59 of 60 | `out/verify-html-no-rank.json` |
| 4.1, 5.1 Unity values equal the samples | 6 of 6 states | `results/unity-tests.txt`, `ValuesEqualBrowserSamples` |
| 4.2 Missing token stops the build | Pass | `MissingTokenStopsTheBuild` |
| 5.1 Unity captures match HTML | Mean difference 1.9 to 2.5 of 255 | `captures/compare.json`, `captures/compare-states.png` |
| 5.2 `wobble` gives one warning, the button builds | Pass | `UnknownBehaviorGivesOneWarningAndBuilds` |
| 5.3 Touch video through the real input path | Miss: 0 clicks. Tap: 1 click | `captures/unity-touch.mp4`, `unity/RecordTouch.cs` |
| 5.4 The four sketch defects | 4 tests pass | `LabelReturnsToItsRestPlace`, `PressedFaceMovesDown`, `HoverReturnsAfterAClick`, `KeyboardSelectIsFocusVisible` |
| 6.1 Unity box equals the browser box | 1536, 908, 320 × 108 in both | `captures/compare.json`, `buttonBox` |
| 6.2 Screen capture matches HTML | Mean difference 0.04 | `captures/compare.json`, `captures/screen-split.png` |

Unity tests: 14 of 14 pass (`Assets/UISpike/UiJson/Tests/UiJsonTests.cs`).

## Findings

| Finding | What the spike does |
|---|---|
| File order does not give the CSS cascade. Pressed + focused: `:active:not(:disabled)` (0,4,0) wins over `:focus-visible` (0,3,0), which comes later in the file. | Each patch has `rank` (selector specificity). Unity sorts by rank, then by order. |
| The `.is-*` test hook classes rank lower than the real states. With hooks, pressed + focused shows the focus ring. | The sampler forces real pseudo-states with CDP `CSS.forcePseudoState`. `tools/samples-hooks.mjs` keeps the wrong result as evidence. |
| A pseudo-element has no name in CSS. | The part ID is the pseudo name: `before`. |
| CSS `letter-spacing` adds space after the last letter. TMP does not. | The text gets a right margin equal to the spacing. |
| An inset shadow with alpha blends over the fill. | The box paints the fill, then each shadow, "source over". |
| A font family list (`"Inter", sans-serif`) is a list. | DTCG `fontFamily` keeps the array. Unity uses the first name. |
| Unity serializes a null string as `""`. | Each check of an optional string uses `IsNullOrEmpty`. |
| A MonoBehaviour must be in a file with its class name, or the prefab loses it. | `PressBehavior.cs` |
| `StandaloneInputModule` ignores input when the application has no focus. The automated Editor has no focus. | `RecordTouch.cs` calls `EventSystem.OnApplicationFocus(true)`. |
| Edit Mode does not call `OnEnable` and `OnDisable` of `EventSystem`. | The tests call them by reflection. The button keeps its own select flag. |

## Known gaps

- `radial-gradient` has no applier. The screen uses `Assets/UISpike/Art/bg.png` and the build gives a warning.
- Fonts resolve at import: `font-family` + `font-weight` → TMP asset `Inter-SemiBold SDF`. A token change of the font needs a new build.
- Only `gradient(down, …)` is supported. Box edges have no anti-aliasing on the curves.
- `brightness` multiplies the sRGB values. This is the CSS rule, but only tested at 1.08.
- The property list is a static table (`UiProperties.Known`), not an attribute registry.

## Run

```
cd Design/ui-json/tools
npm install
node extract.mjs && node check.mjs
node samples.mjs && node verify-html.mjs
node sync.mjs
unity command uijson build
unity command uijson capture
unity command test run --filter UiJson.Tests --filter-type Assembly
```

## Files

| Path | Role |
|---|---|
| `expected/` | Step 1 target, written by hand |
| `tools/extract.mjs` | Static extractor (postcss) |
| `tools/samples.mjs` | Browser samples and captures (Edge, CDP) |
| `tools/resolve.mjs`, `tools/verify-html.mjs` | HTML-side resolver and check |
| `tools/sync.mjs` | Copies the JSON to `Assets/UISpike/Json`, writes the `wobble` case |
| `Assets/UISpike/UiJson/Runtime/` | `UiTokenSet`, `UiBox`, `UiStyledButton`, `UiProperties`, `PressBehavior` |
| `Assets/UISpike/UiJson/Editor/` | Importer and the `uijson` CLI commands |
| `captures/compare.html` | Interactive comparison and the live HTML button |
