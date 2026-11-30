# vsa-unity

This repository is the Unity project of the UPM package `com.umpire.unity`: the Umpire framework (VSA pack) for Unity 6000.6.
The package is embedded in `Packages/com.umpire.unity/`. The project runs the Unity tests of the package and an IL2CPP player check of a sample module.

## Install the package

Add the git URL to `Packages/manifest.json`, with the tag of a release:

```json
"com.umpire.unity": "https://github.com/MgCohen/vsa-unity.git?path=/Packages/com.umpire.unity#v0.1.0-preview.27"
```

Each release has a tag `v<version>`, the version in `package.json`. To use a later release, change the tag in the URL.

For offline or patched use, copy `Packages/com.umpire.unity/` into the `Packages/` folder of the consumer project. The package documentation is in [`Packages/com.umpire.unity/README.md`](Packages/com.umpire.unity/README.md).

## Repository layout

| Path | Contains |
|---|---|
| `Packages/com.umpire.unity/` | The package: runtime, editor scripts, tests |
| `Assets/TestSuite/` | The test suite: drives a running game from the `unity` CLI. It is a project folder for now, not a package. See its [README](Assets/TestSuite/README.md). Off for now: its asmdefs need the define `VSA_TESTSUITE_ENABLED` |
| `Assets/TestSuiteLab/` | The lab scenes and lab scripts of the test suite. Off for now, as the test suite |
| `Assets/StatusChecker/` | The status checker and the CLI `vsa-unity`. See its [README](Assets/StatusChecker/README.md). |
| `Assets/Sample/` | A small module in one asmdef |
| `Assets/SampleApp/` | `SampleShell` and the `Check` component of the IL2CPP check |
| `Assets/Disabled~/` | The samples that need the disabled Unity links: DiceGame, its tests, the VContainer sample. Unity does not compile this folder |
| `Assets/Editor/Il2cppCheck.cs` | Builds the IL2CPP player of the check |
| `update-umpire.ps1` | Copies the Umpire DLLs and the engine analyzer of a template release into the package |
| `MIGRATION-preview.25.md` | The migration to Umpire preview.25: the changes, the decisions, the disabled parts and the known failure |

## Commands

| Command | Does |
|---|---|
| `./update-umpire.ps1 [-Version <version>]` | Copies the DLLs of a template release to the package (default: the newest release) |
| `./run-tests.ps1` | Runs the EditMode and PlayMode tests |
| `./il2cpp-check.ps1` | Builds and runs the IL2CPP player |
| `dotnet test Assets/StatusChecker/Client~/Tests` | Runs the tests of the status checker |

`update-umpire.ps1` downloads `umpire-<version>.zip` from the vsa-template release. It needs no token and no .NET SDK. It checks the SHA-256 value of each file in `manifest.json`.

## Release

```mermaid
flowchart LR
    T[vsa-template release] --> S[update-umpire.ps1]
    S --> C[Tests and IL2CPP check]
    C --> M[Merge to main]
    M --> G[Git URL check in vsa-consumer-unity]
    G --> V[Tag v-version]
```

1. On a new branch, run `./update-umpire.ps1`. It writes the Umpire version to the first line of the package README.
2. Change `version` in `Packages/com.umpire.unity/package.json`, for example `0.1.0-preview.28`.
3. Run `./run-tests.ps1` and `./il2cpp-check.ps1`.
4. Open a PR and merge it to `main`.
5. In vsa-consumer-unity, install the package from the git URL at the merge commit. Compile, run the engine and play the dice sample (#1).
6. Tag the merge commit `v<version>` and push the tag.

The workflow `.github/workflows/latest-tag.yml` moves the tag `latest` to each commit of `main`, but GitHub Actions are off for this repository. Use the version tags.

## The IL2CPP check

`il2cpp-check.ps1` builds a Windows IL2CPP player with managed stripping Minimal, and runs it. The player starts the app through `SampleShell` (a `VsaShell`, so `Shell<VsaKernel>`) and writes `CHECK` lines to its log.

| Line | Shows |
|---|---|
| `shell`, `running` | `SampleShell` owns the app, and auto-start started it |
| `argument`, `unity-argument` | `--Probe:Value=42` is in `HostArguments`, and `-batchmode` is not |
| `argument-order` | A process argument wins over the same key in `Shell.Arguments` |
| `modules`, `typeArguments` | `ScannedModules` finds the one-asmdef module |
| `request` | A request through `Shell.Host.SendAsync` from a thread pool thread |
| `struct-argument` | Handlers closed over struct type arguments, through `IBus` of a new scope. Known failure on IL2CPP: MgCohen/vsa-template#458 |
| `stopped` | The quit destroys the shell, and `OnStop` runs |

Until vsa-template#458 is fixed, the IL2CPP check exits 1 with one `FAIL` line. `./il2cpp-check.ps1 -Backend Mono2x` passes all lines.

The check runs on a dev machine only. It needs the Windows IL2CPP module of Unity 6000.6.6f1.

## Open questions

- Stable versions: `latest` has no pinned versions and no test gate. When do consumers need version tags?
- Unity CI: a Unity license in GitHub Actions needs a license secret.
