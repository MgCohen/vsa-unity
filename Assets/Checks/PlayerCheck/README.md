# Player check

A smoke test of the Basic sample in a built Windows player. It is level 3 of the checks, in a player: the Basic sample works as a consumer ships it.

| Item | Value |
|---|---|
| Run | `./player-check.ps1` from the repository root. `-Backend Mono2x` builds a Mono player |
| Player | Windows, IL2CPP, managed stripping Minimal |
| Scene | A copy of `Assets/Samples/Basic/Basic.unity` with the `PlayerCheck` object and the settings asset `CheckProbeSettings.asset`. `PlayerCheckBuild` makes them. Git ignores them |
| Output | `PlayerCheck/` in the repository root: `build.log`, `player.log`, the player. Git ignores it |
| Pass | The build succeeds, the player writes `CHECK done ok` and no `FAIL` line, and the app stops |

## Why it is not an NUnit test

The check must run in a built IL2CPP player with stripping, because a consumer ships that. `run-tests.ps1` runs the tests in the Editor, on Mono and with no stripping. So the check is a `MonoBehaviour` that writes one `CHECK name=value` line for each item, and the script reads the player log.

## Lines

| Line | Shows |
|---|---|
| `shell`, `running` | `BasicShell` owns the app, and auto-start started it |
| `argument`, `unity-argument` | `--Probe:Value=42` is in `HostArguments`, and `-batchmode` is not |
| `argument-order` | A process argument wins over the same key in `Shell.Arguments` |
| `modules`, `typeArguments` | The scan finds `CheckProbe`, `Sample` and the dice modules `Counter`, `Dice`, `Views`, and closes `MoveHandler<T>` over `Deck` and `Hand` |
| `setting-asset` | The settings asset in `Shell.SettingsAssets` gives the `CheckProbe` settings (`WithUnitySettings`) |
| `setting-config` | `UmpireConfigSettings` binds a TOML table to the settings class by reflection, under stripping (vsa-template#388) |
| `request` | A request through `Shell.Host.SendAsync` from a thread pool thread |
| `struct-argument` | The handlers closed over struct type arguments, through `IBus` of a new scope. Known failure on IL2CPP: MgCohen/vsa-template#458 |
| `factory-bind` | `IFactory<T>` binds a plain C# product. The binder calls `Bind` by reflection, so stripping must keep it |
| `prefab-bind` | `IPrefabFactory<T>` binds the behaviour of a prefab copy |
| `stopped` | The quit stops the app: the script finds the line `Basic: the app stopped` |

Until vsa-template#458 is fixed, the IL2CPP check exits 1 with one `FAIL` line. `-Backend Mono2x` passes all lines.

## Files

| Path | Contains |
|---|---|
| `PlayerCheck.cs` | The check component |
| `CheckProbeSettingsAsset.cs` | The settings asset class of the `CheckProbe` module |
| `Probe/` | The `CheckProbe` module: open handlers over struct type arguments, and settings. It is not in the sample, because only the check needs it |
| `Editor/PlayerCheckBuild.cs` | Makes the scene and builds the player |
