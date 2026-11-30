# vsa-unity layout plan

Status: approved with one change: vsa-consumer-unity holds only a copy of the dice sample. Issues: #87 (A) to #93 (G). Page: https://claude.ai/artifact/FmdwzJVX43yktdPA769dT4

## Two repos, two consumers

| Repo | Consumer of | Holds | Proves |
|---|---|---|---|
| vsa-unity | Raw Umpire: the archive, through `update-umpire.ps1` | The package, its tests, the Raw, Basic and Dice samples, the player check, the dev tools | Levels 1, 2, 3 (and 4 later) before each tag |
| vsa-consumer-unity | The UPM package only: the git URL at the tag | One Unity project with only a copy of the dice sample (after #93) | The install from the tag works. Nothing else in the project can help it pass |

The Raw sample uses the DLLs that `update-umpire.ps1` vendors into `Runtime/Plugins/`, through an asmdef with no `Umpire.Unity` reference. Unity refuses a second copy of the DLLs (two precompiled assemblies with the same name), and a second copy is not necessary.

- Raw proves that the archive DLLs compile and run in Unity with only the Umpire API.
- Raw splits a failure in two. If Raw fails, the cause is Umpire. If Raw passes and Basic fails, the cause is the package.
- Raw gets no Umpire analyzer rules, because the analyzer is in the `Umpire.Unity` asmdef folder (known: #2).

## vsa-unity

Each kind of thing has one place:

| Part | Target folder | Proves |
|---|---|---|
| UPM package | `Packages/com.umpire.unity/` | Level 2: the package works |
| Raw sample | `Assets/Samples/Raw/` | Level 1: Umpire imports and runs, with no package code |
| Basic sample | `Assets/Samples/Basic/` | Level 3: a `VsaShell` with one module runs and logs |
| Dice sample | `Assets/Samples/DiceGame~/` (off) | Level 4: the standard sample, after its issues |
| Player check | `Assets/Checks/PlayerCheck/` | Level 3 in an IL2CPP player |
| Tools | `Assets/Tools/` | Not Umpire work. Each tool stays separate |

Rule: a folder with a `~` suffix is off. Unity does not compile it. Each `~` folder has one open issue that says what it needs.

## Target folders

```text
vsa-unity/
  Packages/com.umpire.unity/        package: what consumers install
    Runtime/                        Shell, ShellHost, VsaShell, Plugins/ (Umpire DLLs), Analyzers/
    Runtime/Disabled~/              off: views, factories, settings, VContainer, logger (issues A to E)
    Editor/
    Tests/Editor, Tests/Runtime     level 2
    Tests/Disabled~/                tests of the off parts
  Assets/
    Samples/
      SampleModule/                 Sample.asmdef: one plain VSA module (ping). Umpire DLLs only. Raw and Basic run it
      Raw/                          level 1: RawEntry.cs (AppBuilder over LocalHost, App<VsaKernel>), Raw.unity, Tests/ (EditMode). No Umpire.Unity
      Basic/                        level 3: BasicShell : VsaShell, logs the pong in OnStart. Basic.unity, Tests/ (PlayMode)
      DiceGame~/                    level 4, off until issue G
      VContainer~/                  off until issue D
    Checks/
      PlayerCheck/                  PlayerCheck.cs (CHECK lines), README.md
        Probe/                      CheckProbe module: struct type-argument handlers
        Editor/PlayerCheckBuild.cs  builds the player from Basic.unity
        Disabled~/FactoryCheck.cs   off until issue B
    Tools/
      StatusChecker/                status checker, vsa-unity CLI (Client~ is .NET)
      StatusLab/                    lab; Runner~/ holds the .NET runner and results
      TestSuite/, TestSuiteLab/     test suite (off: VSA_TESTSUITE_ENABLED)
  docs/                             GENERICS.md, migrations/preview.25.md
  README.md, AGENTS.md
  run-tests.ps1                     EditMode + PlayMode: levels 1, 2, 3
  player-check.ps1                  was il2cpp-check.ps1
  update-umpire.ps1
```

## Current to target

| Now | Target | Reason |
|---|---|---|
| `Assets/Sample/` | `Assets/Samples/SampleModule/` | The module of the samples. The struct probe types go to the check |
| `Assets/SampleApp/SampleShell.cs` | `Assets/Samples/Basic/BasicShell.cs` | The basic sample. It logs a pong, so it shows a result |
| `Assets/SampleApp/Check.cs` | `Assets/Checks/PlayerCheck/PlayerCheck.cs` | A check, not sample code |
| `Assets/Editor/Il2cppCheck.cs` | `Assets/Checks/PlayerCheck/Editor/PlayerCheckBuild.cs` | Next to the check that it builds |
| `Assets/Check.unity` (made, ignored) | `Assets/Checks/PlayerCheck/PlayerCheck.unity` (made, ignored) | Made from `Basic.unity` and the check object |
| (none) | `Assets/Samples/Raw/` | New: level 1 |
| `Assets/Disabled~/DiceGame/`, `Assets/Disabled~/Tests/DiceGame/` | `Assets/Samples/DiceGame~/` | All samples in one place. Still off |
| `Assets/Disabled~/VContainerSample/` | `Assets/Samples/VContainer~/` | All samples in one place. Still off |
| `Assets/Disabled~/SampleApp/FactoryCheck.cs` | `Assets/Checks/PlayerCheck/Disabled~/` | Part of the player check |
| `Assets/StatusChecker/`, `StatusLab/`, `TestSuite/`, `TestSuiteLab/` | `Assets/Tools/<same name>/` | Tools in one place, apart from Umpire work |
| `Tools/StatusLab/` (root) | `Assets/Tools/StatusLab/Runner~/` | One folder for each tool. Fix 2 path references |
| `GENERICS.md`, `MIGRATION-preview.25.md` | `docs/` | The root keeps README, AGENTS and scripts |
| `il2cpp-check.ps1` | `player-check.ps1` | One term: player check. It also runs Mono |
| `Runtime/Disabled~/VsaShellOfTArchitecture.cs` | Delete | Removed by decision B1. No issue |

## Dependencies

```mermaid
flowchart LR
  pkg[Umpire.Unity] --> dll[Umpire DLLs]
  ptest[Package tests] --> pkg
  mod[Sample module] --> dll
  basic[Basic] --> pkg
  basic --> mod
  btest[Basic tests] --> basic
  raw[Raw] --> mod
  raw -.no package.-> dll
  rtest[Raw tests] --> raw
  check[PlayerCheck + CheckProbe] --> basic
  tools[Tools] -.-> pkg
```

Arrows are asmdef references. Raw never references `Umpire.Unity`. The package references no sample.

## Checks and levels

| Level | Proves | Check | Run by |
|---|---|---|---|
| 1 Umpire imports | The Umpire DLLs and the analyzer compile in Unity. An app runs over `LocalHost` with no package code | Batch compile. Raw EditMode test: run the app, send a ping, read the pong | `run-tests.ps1` |
| 2 Package works | `Shell`, `ShellHost`, `VsaShell`, analyzer labels | Package EditMode (39) and PlayMode (10) tests | `run-tests.ps1` |
| 3 Basic works | A `VsaShell` with one module starts, handles a request, logs, stops | Basic PlayMode test. Player check (IL2CPP and Mono player) | `run-tests.ps1`, `player-check.ps1` |
| 4 Dice works | Views, factories, scenes: the full game | DiceGame PlayMode tests | After issue G |
| Install | The package installs from the tag and runs | The Hello sample, later the dice copy, in vsa-consumer-unity | Release step 5 |

### The player check (was `Check.cs`)

- What: a player smoke test of the Basic sample. A MonoBehaviour writes one `CHECK name=value` line for each item. `player-check.ps1` builds the player, runs it and reads the lines.
- Why not NUnit: the check must run in a built IL2CPP player with stripping, as a consumer ships it. The normal test run is in the Editor (Mono, no stripping).
- Lines: `shell`, `running`, `argument`, `argument-order`, `unity-argument`, `modules`, `typeArguments`, `request`, `struct-argument` (known FAIL, vsa-template#458), `stopped`.
- Change: the struct probe types move out of the sample module into `Probe/` (`CheckProbe`). The line `modules` then expects `CheckProbe,Sample`.

## vsa-consumer-unity

| Item | Value |
|---|---|
| Role | The consumer of the UPM package. One Unity project. It installs only `com.umpire.unity` from the git tag |
| Holds | Only a copy of the dice sample, after #93. Until then, the Hello sample of PR #16 |
| Never holds | Raw Umpire DLLs, a second project, package source, dev tools, other samples. Nothing can help the install check pass |
| Proves | The tag installs from the git URL and compiles, and the dice copy behaves the same as the dice sample in vsa-unity (release step 5) |
| In this work | No change |

If the consumer dice behaves differently from the vsa-unity dice, the dice sample is no longer a reliable test. Then stop the release and find the cause.

## The dice sample

| Repo | Copy | Role |
|---|---|---|
| vsa-unity | `Assets/Samples/DiceGame~/`, later `DiceGame/` | The standard sample. It comes back here first, as the package dev sample. Its PlayMode tests run in `run-tests.ps1` before each tag |
| vsa-consumer-unity | A copy that installs the package from the tag | The install check of the full game. Release step 5 plays it |

The two copies are identical now (79 files). Rule against drift: vsa-unity is the source. At release step 5, copy the dice folder to the consumer.

It moves to `Assets/Samples/DiceGame~/` now, still off. It comes back to `Assets/Samples/DiceGame/` and becomes the standard test sample after these steps:

1. Views: the `UnityHost` app scope and `ViewInjector` (issue A).
2. Factories and `Bound<T>` for the roll list (issue B).
3. `DiceShell : VsaShell`. `DiceHost` goes: `ScannedModules` finds the modules, or a `Compose` override gives them.
4. Asmdefs for the dice code (it is in `Assembly-CSharp` now).
5. `Definition/` stays off (`Definition~/`) until issue F.
6. The dice scenes go back in the build settings. `DiceGame.PlayTests` go back in `run-tests.ps1`.
7. Copy it to vsa-consumer-unity, and play it there from the git URL.

## Issue texts (not opened yet)

### A. Views: UnityHost app scope and view injection

- What it was: `UnityHost` made the app scope and bound the views of loaded scenes to presenters (`ViewInjector`, `View<T>`, `PresenterComponent<T>`).
- Why it is off: the basic shell uses the plain `LocalHost`. preview.25 removed `PresenterScope`.
- What it needs: a scope hook. Either `UnityHost : LocalHost` with a protected scope hook in vsa-template, or `UnityHost : AppHost` that makes the scope as `LocalHost.Start` does (scope, `ScopeContext.Context`, `JoinRouter()`). Then the view injection runs after the scope.
- Done when: `ViewTests` pass. It blocks the dice sample.
- Related: #71, vsa-template#232.

### B. Factories and `Bound<T>`

- What it was: `Umpire.Factories` (`IFactory`, `Binder`, `IBindable`) and the Unity prefab factories (`Bound<T>`, `IPrefabFactory`, `AddPrefabFactory`).
- Why it is off: the Unity links come after the basic pass.
- What it needs: a registration path in the builder chain (a module or `WithUnityServices()`). Bound views need issue A.
- Done when: `FactoryTests`, `TemplateFactoryTests` and `PrefabFactoryTests` pass, and the player check has the `FactoryCheck` lines again. It blocks the dice sample.

### C. Settings assets

- What it was: module settings from ScriptableObject assets (`AssetSettings`, `ModuleSettingsAsset`) and the `UnitySettings` classes.
- Why it is off: no settings link. The basic shell uses the default settings.
- What it needs: `AppBuilder.WithUnitySettings(assets)` over `WithSettings(providers)`, and a check of the `UmpireConfig` binding under stripping (vsa-template#388).
- Related: #32.

### D. VContainer bridge

- What it was: `Umpire.Unity.VContainer` (`VsaLifetimeScope`, `VsaScope`), `HostImports` and the internals for the bridge (`AssemblyInfo.cs`), and the VContainer sample.
- Why it is off: it reads the host scope of `UnityHost`, which is off.
- What it needs: issue A (the app scope), then `HostImports` over the new host.
- Done when: `VContainerBridgeTests` pass and `Assets/Samples/VContainer~` is on.
- Related: #52.

### E. Unity logger

- What it was: `UnityLogProvider` wrote the Umpire logs to the Unity Console.
- Why it is off: preview.25 has no `AddLogging`. The basic shell uses the null logger.
- What it needs: `UnityLoggerFactory : ILoggerFactory` (decision B4), given in the host `Configure` or in `WithUnityServices()`.
- Done when: a PlayMode test sees an Umpire log line in the Console.

### F. Custom definitions in Unity (B5)

- What it was: architecture definitions with custom rules: `DiceArchitecture`, `TestSuiteArchitecture`, `CliCommand`.
- Why it is off: preview.25 moved the definition API to check-time DLLs. Unity has no build step for them.
- What it needs: a choice of the three B5 options (Editor-only asmdef with the definition DLLs as Editor plugins, runtime plugins, or off until the engine runs for Unity). `update-umpire.ps1` then copies `definition/`.
- Related: #8, #62, #71.

### G. The dice sample is the standard sample

- What: bring `DiceGame` back and make it the sample that each release tests.
- Needs: issues A and B. Issue F is optional.
- Steps: see "The dice sample".
- Done when: the dice PlayMode tests pass in vsa-unity `run-tests.ps1`, and the consumer copy plays from the tag.

## Move steps

1. Open issues A to G. The PR closes #50.
2. Make the branch `layout/samples-checks` from `main`.
3. Docs: `git mv` to `docs/`. Commit.
4. Samples: `git mv` the module to `Samples/SampleModule/` and the shell to `Samples/Basic/BasicShell.cs`. Add `Basic.asmdef`, `Basic.unity`, the log and one PlayMode test. Commit.
5. Raw sample: add `RawEntry`, `Raw.asmdef` (no `Umpire.Unity`), `Raw.unity` and one EditMode test. Commit.
6. Player check: `git mv` the check and the build script. Move the struct probe types to `Probe/`. Rename the script. Update `.gitignore`. Commit.
7. Off parts: `git mv` DiceGame, the VContainer sample and `FactoryCheck`. Delete `VsaShellOfTArchitecture.cs`. Commit.
8. Tools: `git mv` to `Assets/Tools/`. Fix the csproj path, the `ReplayTests` path, the scene paths in the build settings and the READMEs. Commit.
9. README: the two repos, the layout table, the levels table, the commands and the release steps. Commit.
10. Run the batch compile, `run-tests.ps1`, `player-check.ps1` (only the `struct-argument` FAIL), `player-check.ps1 -Backend Mono2x` (all ok) and `dotnet test` of the status checker.
11. Ask the user before the PR.

If the tools must stay where they are, step 8 goes, and the README only groups them.

## Open questions

- Unity Test Framework can run PlayMode tests in a standalone player (`-testPlatform StandaloneWindows64`). It is not tried here with IL2CPP and stripping. If it works, the player check can become that run. Not in this plan.
