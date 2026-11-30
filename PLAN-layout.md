# vsa-unity layout plan

Status: proposal, waits for review. Page: https://claude.ai/artifact/FmdwzJVX43yktdPA769dT4

Two repos. vsa-unity holds the package, its tests, the player check and the dev tools. vsa-consumer-unity installs the package from the git tag and holds the three samples: raw VSA, basic UPM and dice.

## The DLL conflict

Result: there is no conflict if the raw sample uses the DLLs of the package. Unity refuses a second copy of `Umpire.dll` in the same project (two precompiled assemblies with the same name). PR #16 of vsa-consumer-unity already uses the DLLs of the package: `Hello.asmdef` lists `Umpire.dll`, `Umpire.Vsa.dll` and the DI abstractions as precompiled references, and it compiles.

| Option | How | Proves | Cost |
|---|---|---|---|
| 1. DLLs of the package (recommended) | `Raw.asmdef`: `overrideReferences`, precompiled `Umpire.dll`, `Umpire.Vsa.dll`, DI. No `Umpire.Unity` | The Umpire API (`AppBuilder`, `LocalHost`, `App<VsaKernel>`) runs in Unity with no package code | None. Same project, same Library |
| 2. A second Unity project | `RawProject/` with the template archive in `Assets/Plugins/` | Also: the archive imports by itself, with its own import settings | A second Library, a second vendor script, a second Editor start for each check |
| 3. A branch without the package | The raw sample on its own branch | As option 2 | The branches drift. Not a standing check |

What "raw" proves with option 1:

- It proves that the Umpire DLLs, as the package ships them, compile and run in Unity with only the Umpire API.
- It splits a failure in two. If Raw fails, the cause is Umpire or its DLLs. If Raw passes and Basic fails, the cause is the package code.
- It does not prove that the template archive imports with no package. vsa-template `docs/unity.md` names the package as the Unity path, so that is not a supported way.
- It does not prove the Umpire rules on raw code. The analyzer is in the `Umpire.Unity` asmdef folder, so it runs only on assemblies that reference `Umpire.Unity` (known: #2). The first compile confirms this.

## Summary

| Part | Repo and folder | Level |
|---|---|---|
| UPM package | vsa-unity `Packages/com.umpire.unity/` | 2: the package works |
| Player check | vsa-unity `Assets/Checks/PlayerCheck/` | 3 in an IL2CPP player, before each tag |
| Dev tools | vsa-unity `Assets/Tools/` | Not Umpire work |
| Raw sample | consumer `Assets/Samples/Raw/` | 1: Umpire runs with no package code |
| Basic sample | consumer `Assets/Samples/Basic/` (was `HelloApp/`) | 3: a `VsaShell` with one module |
| Dice sample | consumer `Assets/Samples/DiceGame~/` (off) | 4: the standard sample, after issues A and B |

Rule in both repos: a folder with a `~` suffix is off. Unity does not compile it. Each one has one open issue.

## Where things go

### Dice sample: consumer only

The two copies are identical now: 79 files, the same blobs.

| Place | For | Against |
|---|---|---|
| Consumer only (recommended) | One copy. It tests the real install path. It is what a user sees | A package change reaches it only through a tag, or through a local `file:` path on a dev branch |
| vsa-unity only | A fast loop for package work | The consumer check loses its game |
| Both | Both loops | The two copies drift. Each fix is done twice |

vsa-unity removes its copy with `git rm`. The history stays. For package work on views and factories, the package tests cover the parts. The consumer can point to the local package on a dev branch.

### Player check (`Check.cs`): vsa-unity

- What: a player smoke test. A MonoBehaviour writes one `CHECK name=value` line for each item. `player-check.ps1` builds the player, runs it and reads the lines.
- Why not NUnit: it must run in a built IL2CPP player with stripping, as a consumer ships it. The normal test run is in the Editor (Mono, no stripping).
- Why vsa-unity: release step 3 runs it before the tag. It needs only a shell and a module, so its fixture moves into the check folder: `CheckShell` (was `SampleShell`) and the `Sample` module, with the struct type-argument handlers.
- The consumer `Check.cs` of PR #16 (Editor Play Mode lines) becomes a normal PlayMode test of the Basic sample.

### VContainer sample: vsa-unity, off

It tests an optional bridge of the package. It moves to `Assets/Samples/VContainer~/`. Issue D decides if it goes to the consumer.

## vsa-unity folders

```text
vsa-unity/
  Packages/com.umpire.unity/          what consumers install. Only change: delete VsaShellOfTArchitecture.cs
    Runtime/                          Shell, ShellHost, VsaShell, Plugins/ (Umpire DLLs), Analyzers/
    Runtime/Disabled~/                off: views, factories, settings, VContainer, logger (issues A to E)
    Tests/                            level 2: EditMode and PlayMode tests
  Assets/
    Checks/PlayerCheck/               PlayerCheck.cs (was Check.cs), CheckShell.cs (was SampleShell.cs), README.md
      Module/                         Sample module (was Assets/Sample/)
      Editor/PlayerCheckBuild.cs      was Assets/Editor/Il2cppCheck.cs
      Disabled~/FactoryCheck.cs       issue B
    Samples/VContainer~/              off, issue D
    Tools/
      StatusChecker/                  status checker, vsa-unity CLI
      StatusLab/                      lab; Runner~/ = root Tools/StatusLab
      TestSuite/, TestSuiteLab/       test suite (off: VSA_TESTSUITE_ENABLED)
  docs/                               GENERICS.md, migrations/preview.25.md
  run-tests.ps1                       package tests (level 2)
  player-check.ps1                    was il2cpp-check.ps1 (level 3 in a player)
  update-umpire.ps1                   vendors the Umpire DLLs
```

| Now | Target |
|---|---|
| `Assets/Sample/` | `Assets/Checks/PlayerCheck/Module/` |
| `Assets/SampleApp/SampleShell.cs`, `Check.cs` | `Assets/Checks/PlayerCheck/CheckShell.cs`, `PlayerCheck.cs` |
| `Assets/Editor/Il2cppCheck.cs` | `Assets/Checks/PlayerCheck/Editor/PlayerCheckBuild.cs` |
| `Assets/Disabled~/DiceGame/`, `Assets/Disabled~/Tests/DiceGame/` | Delete (the consumer has the same files) |
| `Assets/Disabled~/VContainerSample/` | `Assets/Samples/VContainer~/` |
| `Assets/Disabled~/SampleApp/FactoryCheck.cs` | `Assets/Checks/PlayerCheck/Disabled~/` |
| `Assets/StatusChecker/`, `StatusLab/`, `TestSuite/`, `TestSuiteLab/` | `Assets/Tools/<same name>/` |
| `Tools/StatusLab/` | `Assets/Tools/StatusLab/Runner~/` |
| `GENERICS.md`, `MIGRATION-preview.25.md` | `docs/` |
| `il2cpp-check.ps1` | `player-check.ps1` |

## Consumer folders

This work starts from `main` after PR #16 merges. PR #16 itself does not change.

```text
vsa-consumer-unity/
  Packages/manifest.json     com.umpire.unity at the tag; add testables [com.umpire.unity] so the package tests run on the installed package
  Assets/Samples/
    Hello/                   Hello module (from PR #16). Package DLLs only. Raw and Basic run it
    Raw/                     level 1: RawEntry.cs (AppBuilder over LocalHost, App<VsaKernel>, FixedModules), logs the reply. Raw.unity, Tests/ (EditMode)
    Basic/                   level 3: was HelloApp/. BasicShell : VsaShell logs the reply. Basic.unity, Tests/ (PlayMode, replaces Check.cs)
    DiceGame~/               level 4: off until issue G. Its tests in Tests/
  run-tests.ps1              new: EditMode and PlayMode tests (levels 1, 2, 3)
```

## Levels

| Level | Proves | Check | Repo |
|---|---|---|---|
| 1 Umpire imports | The Umpire API runs in Unity with no package code | Raw EditMode test: run, send, read the reply | consumer |
| 2 Package works | `Shell`, `ShellHost`, `VsaShell`, analyzer labels | Package tests: in vsa-unity (dev), and in the consumer through `testables` (installed) | both |
| 3 Basic works | A `VsaShell` with one module starts, handles a request, logs, stops | Basic PlayMode test (consumer). Player check in IL2CPP (vsa-unity) | both |
| 4 Dice works | Views, factories, scenes | Dice PlayMode tests, play the game | consumer, after issue G |

```mermaid
flowchart LR
  U[vsa-unity: package tests, player check] -->|merge, tag| T[Tag v-version]
  T -->|manifest| C[vsa-consumer-unity: raw, basic, dice]
```

## Issue texts (open in vsa-unity after approval)

### A. Views: UnityHost app scope and view injection

- What it was: `UnityHost` made the app scope and bound the views of loaded scenes to presenters (`ViewInjector`, `View<T>`, `PresenterComponent<T>`).
- Why it is off: the basic shell uses the plain `LocalHost`. preview.25 removed `PresenterScope`.
- What it needs: a scope hook. Either `UnityHost : LocalHost` with a protected scope hook in vsa-template, or `UnityHost : AppHost` that makes the scope as `LocalHost.Start` does (scope, `ScopeContext.Context`, `JoinRouter()`). Then the view injection runs after the scope.
- Done when: `ViewTests` pass. It blocks issue G.
- Related: #71, vsa-template#232.

### B. Factories and `Bound<T>`

- What it was: `Umpire.Factories` (`IFactory`, `Binder`, `IBindable`) and the Unity prefab factories (`Bound<T>`, `IPrefabFactory`, `AddPrefabFactory`).
- Why it is off: the Unity links come after the basic pass.
- What it needs: a registration path in the builder chain (a module or `WithUnityServices()`). Bound views need issue A.
- Done when: `FactoryTests`, `TemplateFactoryTests` and `PrefabFactoryTests` pass, and the player check has the `FactoryCheck` lines again. It blocks issue G.

### C. Settings assets

- What it was: module settings from ScriptableObject assets (`AssetSettings`, `ModuleSettingsAsset`) and the `UnitySettings` classes.
- Why it is off: no settings link. The basic shell uses the default settings.
- What it needs: `AppBuilder.WithUnitySettings(assets)` over `WithSettings(providers)`, and a check of the `UmpireConfig` binding under stripping (vsa-template#388).
- Related: #32.

### D. VContainer bridge

- What it was: `Umpire.Unity.VContainer` (`VsaLifetimeScope`, `VsaScope`), `HostImports`, the internals for the bridge (`AssemblyInfo.cs`) and the VContainer sample.
- Why it is off: it reads the host scope of `UnityHost`, which is off.
- What it needs: issue A, then `HostImports` over the new host. A decision: does the sample go to the consumer?
- Done when: `VContainerBridgeTests` pass and the sample is on.
- Related: #52.

### E. Unity logger

- What it was: `UnityLogProvider` wrote the Umpire logs to the Unity Console.
- Why it is off: preview.25 has no `AddLogging`. The basic shell uses the null logger.
- What it needs: `UnityLoggerFactory : ILoggerFactory` (decision B4), given in the host `Configure` or in `WithUnityServices()`.
- Done when: a PlayMode test sees an Umpire log line in the Console.

### F. Custom definitions in Unity (B5)

- What it was: architecture definitions with custom rules: `DiceArchitecture`, `TestSuiteArchitecture`, `CliCommand`.
- Why it is off: preview.25 moved the definition API to check-time DLLs. Unity has no build step for them.
- What it needs: a choice of the three B5 options. `update-umpire.ps1` then copies `definition/`.
- Related: #8, #62, #71.

### G. Dice is the standard sample (consumer)

- Needs: issues A and B. Issue F is optional.
- Steps:
  1. `DiceShell : VsaShell`. `DiceHost` goes.
  2. Add asmdefs for the dice code (it is in `Assembly-CSharp` now).
  3. `Definition/` stays off until issue F.
  4. Put the scenes back in the build settings, and turn on the dice PlayMode tests.
  5. Release step 5 plays it.
- Done when: the dice PlayMode tests pass in the consumer, and the game plays.

## Steps

vsa-unity, branch `layout/package-checks`:

1. Open issues A to G. The PR closes #50.
2. `git mv` the docs to `docs/`.
3. Player check: `git mv` the module, the shell, the check and the build script to `Assets/Checks/PlayerCheck/`. Rename the script. Add the README. Update `.gitignore`.
4. Off parts: delete DiceGame and its tests. Move the VContainer sample and `FactoryCheck`. Delete `VsaShellOfTArchitecture.cs`.
5. Tools: `git mv` to `Assets/Tools/`. Fix the csproj path, the `ReplayTests` path and the scene paths in the build settings.
6. README: the layout, the levels and the release steps with the consumer.
7. Run the batch compile, `run-tests.ps1`, `player-check.ps1` (only the `struct-argument` FAIL, #458), `player-check.ps1 -Backend Mono2x` and `dotnet test` of the status checker.
8. Ask the user before the PR.

vsa-consumer-unity, after PR #16 merges:

1. `git mv` `Hello/` and `HelloApp/` to `Assets/Samples/Hello/` and `Assets/Samples/Basic/`. `git mv` `Assets/Disabled~/DiceGame/` to `Assets/Samples/DiceGame~/`.
2. Add the Raw sample and its EditMode test. Replace `Check.cs` with a Basic PlayMode test.
3. Add `testables` and `run-tests.ps1`.
4. Run the tests. Ask the user before the PR.

If the tools must stay in place, step 5 of vsa-unity goes.

## Open questions

- Unity Test Framework can run PlayMode tests in a standalone player (`-testPlatform StandaloneWindows64`). It is not tried here with IL2CPP and stripping. If it works, the player check can become that run. Not in this plan.
