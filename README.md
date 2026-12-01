# vsa-unity

This repository is the Unity 6000.6 project of the UPM package `com.umpire.unity`: the Umpire framework (VSA pack) for Unity. It is the consumer of raw Umpire: `update-umpire.ps1` vendors the Umpire release archive, and the package is developed and tested here.

## Two repos

| Repo | Consumer of | Holds | Shows |
|---|---|---|---|
| vsa-unity (this one) | Raw Umpire: the vsa-template release archive | The package, its tests, the samples, the player check, the dev tools | Umpire, the package and the samples work, before each tag |
| [vsa-consumer-unity](https://github.com/MgCohen/vsa-consumer-unity) | The UPM package only, from the git URL at the tag | One Unity project with only a copy of the dice sample (after #93; until then, a Hello sample) | The package installs from the tag and works. Nothing else in that project can help it pass |

The dice sample is the standard sample. It comes back here first (#93). vsa-unity is the source, and each release copies the dice folder to vsa-consumer-unity. The consumer copy must behave the same as the dice sample here. If the behavior is different, the dice sample is no longer a reliable test: stop the release and find the cause.

## Install the package

Add the git URL to `Packages/manifest.json`, with the tag of a release:

```json
"com.umpire.unity": "https://github.com/MgCohen/vsa-unity.git?path=/Packages/com.umpire.unity#v0.1.0-preview.29"
```

Each release has a tag `v<version>`, the version in `package.json`. To use a later release, change the tag in the URL. The package documentation is in [`Packages/com.umpire.unity/README.md`](Packages/com.umpire.unity/README.md).

## Layout

| Path | Contains |
|---|---|
| `Packages/com.umpire.unity/` | The package: what consumers install. `Runtime/` (shell, Umpire DLLs, analyzer), `Editor/`, `Tests/` |
| `Assets/Samples/SampleModule/` | One plain VSA module (a ping request). The Raw and Basic samples run it |
| `Assets/Samples/Raw/` | Raw Umpire with no package code: `AppBuilder` over `LocalHost`. `Raw.unity`, one EditMode test |
| `Assets/Samples/Basic/` | `BasicShell : VsaShell` with the module. It logs the reply of one ping. `Basic.unity`, one PlayMode test |
| `Assets/Samples/DiceGame/` | The dice sample: the standard sample. `DiceShell : VsaShell`, views, prefab factories. `MainMenu.unity`, `DiceGame.unity`, one PlayMode test. vsa-consumer-unity has a copy. See its [README](Assets/Samples/DiceGame/README.md) |
| `Assets/Samples/VContainer~/` | The VContainer sample, off until #90 |
| `Assets/Checks/PlayerCheck/` | The player check: the Basic sample in a built IL2CPP player. See its [README](Assets/Checks/PlayerCheck/README.md) |
| `Assets/Tools/` | Dev tools, not part of the package: `StatusChecker/` (CLI `vsa-unity`), `StatusLab/`, `TestSuite/`, `TestSuiteLab/`. Each tool stays separate |
| `docs/` | `GENERICS.md`, `layout-plan.md`, `migrations/preview.25.md` |
| `update-umpire.ps1`, `run-tests.ps1`, `player-check.ps1` | The commands below |

A folder whose name ends with `~` is off: Unity does not compile it. Each one has an open issue:

| Off part | Issue |
|---|---|
| Settings assets | #89 |
| VContainer bridge | #90 |
| Unity logger | #91 |
| Custom definitions (B5), with `Assets/Samples/DiceGame/Definition~/` | #92 |

## The levels of the checks

Each level adds one layer. If a level fails and the level below passes, the cause is in the new layer.

| Level | Question | Check | Where |
|---|---|---|---|
| 1. Umpire | Do the Umpire DLLs compile and run in Unity, with no package code? | The Raw sample starts an app over `LocalHost`, sends a ping and reads the reply (EditMode test) | `Assets/Samples/Raw/` |
| 2. The package | Does the package itself work: the shell, the host, the analyzer setup? | The tests of the package: EditMode (the app in Edit Mode, the analyzer DLLs) and PlayMode (start, stop, requests, a second shell) | `Packages/com.umpire.unity/Tests/` |
| 3. A basic app | Does a small app on the package work? | The Basic sample in Play Mode (PlayMode test), and in a built IL2CPP player (player check) | `Assets/Samples/Basic/`, `Assets/Checks/PlayerCheck/` |
| 4. The dice game | Does a full game work: views, factories, scenes? | The PlayMode tests of the dice sample, here and in vsa-consumer-unity | After #93 |

`run-tests.ps1` runs levels 1, 2 and 3 in the Editor. `player-check.ps1` runs level 3 in a player.

## Commands

| Command | Does |
|---|---|
| `./update-umpire.ps1 [-Version <version>]` | Copies the DLLs of a template release to the package (default: the newest release) |
| `./run-tests.ps1` | Runs the EditMode and PlayMode tests: levels 1, 2 and 3 |
| `./player-check.ps1` | Builds the IL2CPP player of the Basic sample and reads its `CHECK` lines. `-Backend Mono2x` builds a Mono player |
| `dotnet test Assets/Tools/StatusChecker/Client~/Tests` | Runs the tests of the status checker |

`update-umpire.ps1` downloads `umpire-<version>.zip` from the vsa-template release. It needs no token and no .NET SDK. It checks the SHA-256 value of each file in `manifest.json`.

Until MgCohen/vsa-template#458 is fixed, the IL2CPP player check exits 1 with one `FAIL` line (`struct-argument`). `./player-check.ps1 -Backend Mono2x` passes all lines. The check runs on a dev machine only. It needs the Windows IL2CPP module of Unity 6000.6.6f1.

## Release

```mermaid
flowchart LR
    T[vsa-template release] --> S[update-umpire.ps1]
    S --> C[Tests and player check]
    C --> M[Merge to main]
    M --> G[Install check in vsa-consumer-unity]
    G --> V[Tag v-version]
```

1. On a new branch, run `./update-umpire.ps1`. It writes the Umpire version to the first line of the package README.
2. Change `version` in `Packages/com.umpire.unity/package.json`, for example `0.1.0-preview.29`.
3. Run `./run-tests.ps1` and `./player-check.ps1`.
4. Open a PR and merge it to `main`.
5. In vsa-consumer-unity, install the package from the git URL at the merge commit. Copy the dice folder from this repo (after #93). Compile, run the tests and play the dice sample. It must behave the same as here.
6. Tag the merge commit `v<version>` and push the tag.

The workflow `.github/workflows/latest-tag.yml` moves the tag `latest` to each commit of `main`, but GitHub Actions are off for this repository. Use the version tags.

## Open questions

- Stable versions: `latest` has no pinned versions and no test gate. When do consumers need version tags?
- Unity CI: a Unity license in GitHub Actions needs a license secret.
- Unity Test Framework can run PlayMode tests in a standalone player. If that works with IL2CPP and stripping, the player check can become that run.
