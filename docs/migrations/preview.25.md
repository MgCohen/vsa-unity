# Migration to vsa-template 0.2.0-preview.25

Status: **basic pass done**. The basic shell compiles and passes all Unity tests. The IL2CPP player fails one check line, `struct-argument`: a scoped service resolve throws in `Microsoft.Extensions.DependencyInjection` (B6). This is a known failure, tracked in [vsa-template#458](https://github.com/MgCohen/vsa-template/issues/458). The user decided to examine its root cause in a separate session. The Mono player passes all lines.

| Item | Value |
|---|---|
| From | 0.2.0-preview.24 |
| To | 0.2.0-preview.25 (vsa-template `9eb4297a`, 294 commits after preview.24) |
| Branch | `migrate/preview.25` |
| Batch compile | Exit 0. The engine analyzer runs in the Unity compiler (it reports `UMP` warnings) |
| `run-tests.ps1` | EditMode 39 of 39 passed, PlayMode 10 of 10 passed |
| `il2cpp-check.ps1` | Build succeeded. 10 lines ok, `struct-argument` FAIL (B6) |
| `il2cpp-check.ps1 -Backend Mono2x` | All lines ok, `CHECK done ok` |

## The basic pass

The user asked for a basic shell first, close to the .NET consumers. The Unity links come back later.

```text
Awake    claims the owner slot, DontDestroyOnLoad (no app start)
Start    if "Auto-start app": StartApp()
StartApp new ShellHost(arguments)                 a LocalHost with Args
         AppBuilder<ShellApp>.WithHost(host)
           .WithApp(() => new ShellApp(this))
           Compose(...)                           virtual: custom links
           .Run()                                 ScannedModules, default settings, null logger
         ShellApp.OnStart: Attach, then the OnStart hook of the shell
StopApp  app.Stop(): the OnStop hook, then the host disposes the services
```

| Part | File |
|---|---|
| `Shell<TKernel> : Shell, IAppEntry<TKernel>`, nested `ShellApp : App<TKernel>`, `Compose` | `Runtime/Shell.cs` |
| `Shell`: `StartApp()`, `StopApp()`, `AutoStartApp`, `Arguments`, `Host`, static `Owner`, `Services`, `AppIsRunning` | `Runtime/Shell.cs` |
| `ShellHost : LocalHost`. It sets `Args`, because `LocalHost` has no constructor with arguments. A player adds its process arguments | `Runtime/ShellHost.cs` |
| `VsaShell : Shell<VsaKernel>` | `Runtime/VsaShell.cs` |
| PlayMode tests: auto-start in `Start`, no auto-start, `Shell.Services` (`HostArguments`, `AppTypes`), a request through `Host.SendAsync`, `StopApp`, `StartApp` after `StopApp`, destroy, second shell, lifetime | `Tests/Runtime/ShellTests.cs` |
| The probe module is in its own assembly with no NUnit reference, because `ScannedModules` skips each assembly that references NUnit | `Tests/Runtime/Probe/` |
| EditMode tests: an app over `LocalHost`, a shell added in Edit Mode, the 12 analyzer DLLs (label, platforms, `-analyzer` in the rsp file) | `Tests/Editor/EditorTests.cs` |
| The sample module uses `IBus.Publish` and `IIntegrationEventHandler<T>`. The IL2CPP check has no presenter lines and no factory lines now | `Assets/Sample/`, `Assets/SampleApp/` |

## Disabled for the basic pass

Each part is in a folder with a `~` suffix (Unity does not compile it), or its asmdef needs a define that no build sets. `git mv` kept the history.

| Part | Now in | Why it is off |
|---|---|---|
| `UnityHost` (Unity log, settings sources, scene targets, view injection, app scope) | `Packages/com.umpire.unity/Runtime/Disabled~/UnityHost.cs` | The basic shell uses `LocalHost` |
| `UnityLogProvider` | `Runtime/Disabled~/` | No logger link: the null logger |
| `AssetSettings`, `UnitySettings`, `ModuleSettingsAsset` | `Runtime/Disabled~/` | No settings link |
| `HostImports`, `AssemblyInfo.cs` (internals for the bridge) | `Runtime/Disabled~/` | VContainer bridge is off |
| `ViewInjector`, `View`, `PresenterComponent` | `Runtime/Disabled~/` | No view injection |
| `VsaShellOfTArchitecture` | `Runtime/Disabled~/` | Removed by B1 |
| `Umpire.Factories` (`Factories/`), `UnityFactories/` (`Bound<T>`, prefab factories) | `Runtime/Disabled~/` | Unity links |
| `Umpire.Unity.VContainer` (`VContainer/`) | `Runtime/Disabled~/` | VContainer bridge |
| Factory tests (EditMode and PlayMode), VContainer bridge tests, `ViewTests` | `Packages/com.umpire.unity/Tests/Disabled~/` | Their parts are off |
| DiceGame sample, with `DiceHost` and `Definition/` (`DiceArchitecture`, `Factories`, `UnityViews`) | `Assets/Disabled~/DiceGame/` | Views, factories, fixed modules, B5 |
| DiceGame PlayMode tests | `Assets/Disabled~/Tests/DiceGame/` | DiceGame is off |
| VContainer sample (`GreeterHost`, `SampleRootScope`, scene, tests) | `Assets/Disabled~/VContainerSample/` | VContainer bridge |
| `FactoryCheck` of the IL2CPP check | `Assets/Disabled~/SampleApp/` | Factories are off |
| `SampleHost` | Deleted (B3: no host with modules) | `ScannedModules` finds `Sample` |
| TestSuite (`VSA.TestSuite`, `VSA.TestSuite.Editor`) and TestSuiteLab | In place, on the preview.26 API. Each asmdef needs the define `VSA_TESTSUITE_ENABLED` | The user keeps the define until the last step of the cleanup review. With the define set, the suite compiles, the Unity tests pass and the 9 lab scripts run. When it is on, apps that use the module scan also get the 8 test suite modules |
| TestSuite `TestSuiteArchitecture`, `CliCommand` | `Assets/Tools/TestSuite/App/Packs/TestSuite/Definition~/` | Custom definition (B5), [#92](https://github.com/MgCohen/vsa-unity/issues/92) |
| The Dice scenes in the build settings | Removed from `ProjectSettings/EditorBuildSettings.asset` | DiceGame is off |

Not changed yet: `README.md` and `Packages/com.umpire.unity/README.md` still describe the preview.24 shells and `UnityHost`.

## Known failure B6: a scoped resolve throws in the IL2CPP player

Tracked in [vsa-template#458](https://github.com/MgCohen/vsa-template/issues/458). The root cause is for a separate session. Until it is fixed, `il2cpp-check.ps1` exits 1 with one `FAIL` line (`struct-argument`).

Error (player log, `il2cpp-check.ps1`, stripping Minimal):

```text
CHECK struct-argument=SynchronizationLockException: Object is not locked. FAIL
  at Microsoft.Extensions.DependencyInjection.ServiceLookup.CallSiteRuntimeResolver.VisitCache (...)
  at Microsoft.Extensions.DependencyInjection.ServiceLookup.CallSiteRuntimeResolver.VisitScopeCache (...)
  at Microsoft.Extensions.DependencyInjection.ServiceLookup.ServiceProviderEngineScope.GetService (System.Type serviceType)
  at SampleApp.Check+<SendStructArguments>d__8.MoveNext ()
```

The failing call: `Shell.Services.CreateScope()`, then `GetRequiredService<IBus>()` on the main thread.

Findings:

| Fact | Result |
|---|---|
| The same check on the Mono player | Passes |
| A request through `LocalHost.SendAsync` from a thread pool thread (also a scoped resolve, in the host scope) | Passes on IL2CPP |
| Root singletons (`HostArguments`, `AppTypes`) | Pass on IL2CPP |
| The vendored `Microsoft.Extensions.DependencyInjection.dll` | 8.0.1 in both releases. preview.24 had the `netstandard2.1` build (96 040 bytes). preview.25 has the `netstandard2.0` build (91 432 bytes) |
| The preview.24 check with the same scope call (`ICommandSender` from a scope) | Passed on IL2CPP |

The cause is not proven. The likely cause: the lock path (`Monitor.Enter(sync, ref lockTaken)`, then `Monitor.Exit`) of the `netstandard2.0` build of DI 8.0 does not work on IL2CPP. The `netstandard2.1` build has other code there.

Options:

1. vsa-unity vendors the `netstandard2.1` asset of `Microsoft.Extensions.DependencyInjection` 8.0.1 from nuget.org, in place of the archive copy. This changes the rule "vendor only the archive", and `update-umpire.ps1` needs a second source.
2. vsa-template adds the `netstandard2.1` DI asset to the archive, or a host list of assets (a vsa-template change, so it is out of scope here).
3. Examine the IL2CPP cause more: a minimal player with only DI 8.0 `netstandard2.0` and one scoped resolve, then a Unity bug report if it fails there too.

The check now catches the exception, so the player writes `FAIL` and quits. Before this fix, the player did not quit, and the script stopped it after 2 minutes.

## Changes in preview.25

| Area | preview.24 | preview.25 |
|---|---|---|
| Archive runtime folder | `runtime/netstandard2.1/` | `runtime/netstandard2.0/` |
| Umpire runtime DLLs | `Umpire.dll` | `Umpire.dll` (core) and `Umpire.Vsa.dll` (VSA kernel) |
| Third-party runtime DLLs | `Microsoft.Extensions.Configuration*`, `Logging`, `Options`, `Primitives`, `Tomlyn`, `System.IO.Pipelines`, `System.ComponentModel.Annotations` | Only `Microsoft.Extensions.DependencyInjection*`, `Logging.Abstractions` and the `netstandard2.0` closure (`System.Memory`, `System.Buffers`, `System.Numerics.Vectors`, `System.Threading.Tasks.Extensions`) |
| Analyzers | `Umpire.Kernels.Analyzers.dll`, `Umpire.Vsa.Analyzers.dll` | One engine analyzer, `Umpire.Engine.Analyzer.dll`, and 11 DLLs that it loads. Each DLL must be an analyzer item |
| New archive folders | None | `definition/netstandard2.0/`, `engine/net8.0/` (the rule engine) |
| App type | `App<TPack>`, `Vsa<THost>`, `Vsa<TArchitecture, THost>` | `App<TKernel>`, for example `App<VsaKernel>`. `Pack` and `VsaArchitecture` are definition code only |
| App start | `app.Start(args)`, again after `Stop` | `AppBuilder<TApp>.WithHost(host).Run()`. An app and a host run one time only |
| Modules and settings | `AppHost.ModuleProvider`, `AppHost.Settings(AppTypes)` | `AppBuilder.WithModules(provider)`, `AppBuilder.WithSettings(providers)` |
| Host arguments | `AppHost.Configuration(args)` gives `IConfiguration` | `AppHost.Arguments(args)` gives `HostArguments` |
| Host start | `public override Start(...)` | `protected override Start(...)` |
| Logging | `services.AddLogging(...)` (`Microsoft.Extensions.Logging`) | The host gives an `ILoggerFactory` in `Configure`. The default is the null logger |

Sources: `docs/unity.md`, `docs/consumers.md` ("Release archive"), `docs/handover/next-work.md` ("App builder") in vsa-template at `9eb4297a`.

## Fixes in this branch

| Fix | Files |
|---|---|
| The vendor script reads `runtime/netstandard2.0/` | `update-umpire.ps1` |
| The vendor script puts the engine analyzer and its DLLs in `Runtime/Analyzers/`, each with the label `RoslynAnalyzer`, and removes the old `*.Analyzers.dll` files | `update-umpire.ps1`, `Packages/com.umpire.unity/Runtime/Analyzers/` |
| Vendor preview.25: 7 runtime DLLs, 12 analyzer DLLs, README version line | `Packages/com.umpire.unity/Runtime/Plugins/`, `Packages/com.umpire.unity/README.md` |
| Each asmdef that lists `Umpire.dll` also lists `Umpire.Vsa.dll`. `Microsoft.Extensions.Configuration.Abstractions.dll` is removed | 9 `.asmdef` files in `Assets/` and `Packages/com.umpire.unity/Tests/` |

The brief names a `vendor.cs` step with `GITHUB_TOKEN`. This repository has no `vendor.cs`. The vendor step here is `update-umpire.ps1`, and the archive download needs no token.

## Blockers

### B1. The pack app types are removed

Errors:

```text
Runtime\Shell.cs(10,80): error CS0246: The type or namespace name 'Pack' could not be found
Runtime\Shell.cs(20,22): error CS0314: The type 'TPack' cannot be used as type parameter 'TKernel' in 'App<TKernel>'
Runtime\VsaShell.cs(7,35): error CS0307: The namespace 'Umpire.Vsa' cannot be used with type arguments
Runtime\VsaShellOfTArchitecture.cs(8,31): error CS0246: The type or namespace name 'VsaArchitecture' could not be found
```

Cause: `Shell<TPack>`, `VsaShell` (`Shell<Vsa<UnityHost>>`) and `VsaShell<TArchitecture>` use `Pack` and `Vsa<...>`. preview.25 has `App<TKernel>` only. The architecture is not a runtime type argument now: the app class names its kernel, and a custom architecture comes from `Block<T>`, an `AssemblyMetadata` entry or the `umpire.architecture` key. `VsaArchitecture` is in `Umpire.Vsa.Definition.dll`, which the runtime does not hold. The host is not a type argument now: the shell gives a host instance to `AppBuilder.WithHost`.

Options:

1. `Shell<TKernel>` and `VsaShell : Shell<VsaKernel>`. Remove `VsaShell<TArchitecture>`. A custom architecture uses `.umpireconfig` or `AssemblyMetadata`. A custom host comes from a virtual `CreateHost()` on the shell.
2. Keep the name `VsaShell<TArchitecture>`, and let it add the `AssemblyMetadata` entry. This needs `Umpire.Vsa.Definition.dll` in the package, only for the type name.
3. Ask vsa-template for a compatibility type. The user refused a shim for vsa-unity (vsa-template `docs/handover/open-questions.md`, B2).

### B2. An app runs one time only

Cause: `App.Start(string[])` is removed. `AppBuilder<TApp>.Run()` starts the app, and a second run of the same app or host throws "already ran". `Shell.Run()` starts the same app again after `Shell.Stop()`.

Options:

1. `Shell.Run()` makes a new app and a new host for each run. The public API stays.
2. Remove the restart: `Run` and `Stop` become one start and one stop for each shell.

### B3. The module, settings and argument hooks moved from the host to the builder

Errors:

```text
Runtime\UnityHost.cs(36,43): error CS0115: 'UnityHost.Configuration(string[])': no suitable method found to override
Runtime\UnityHost.cs(43,68): error CS0115: 'UnityHost.Settings(AppTypes)': no suitable method found to override
Runtime\UnityHost.cs(58,37): error CS0507: cannot change access modifiers when overriding 'protected' inherited member 'AppHost.Start(IServiceProvider, AppStop)'
```

Cause: `UnityHost(params Module[])` set `ModuleProvider`, and `UnityHost.Settings` gave `AssetSettings` and the `UnitySettings` classes. Both are builder calls now (`WithModules`, `WithSettings`). `IConfiguration` is gone, and `Assets/SampleApp/Check.cs` and `Tests/Runtime/ShellTests.cs` read it from the services. The process arguments go through `Arguments(string[])` and `HostArguments` now.

Options:

1. The shell owns the builder chain: it calls `WithModules` and `WithSettings`. A derived shell gives the modules, not a derived host. `UnityHost` keeps only `Configure`, `Start` and `Arguments`.
2. `UnityHost` keeps the module list and the settings as properties, and the shell reads them into the builder. This keeps the `GameHost : UnityHost` sample shape.

The `IConfiguration` tests and the `CHECK argument` lines must change to `HostArguments`. Not checked: the container registers `HostArguments` as a service.

### B4. Logging has no `AddLogging`

Cause: the archive has no `Microsoft.Extensions.Logging.dll` now, so `services.AddLogging(... AddProvider(new UnityLogProvider()))` cannot compile. The template doc says: give an `ILoggerFactory` in `UnityHost.Configure`.

Option: add a small `UnityLoggerFactory : ILoggerFactory` that uses `UnityLogProvider`. The direction is clear, but it is a new public type. It is not in this branch, because B1 to B3 come first.

## Decisions

| Blocker | Decision |
|---|---|
| B1 | Option 1. `Shell<TKernel> where TKernel : Kernel, new()` and `VsaShell : Shell<VsaKernel>`. `VsaShell<TArchitecture>` goes. The kernel selects the architecture (`VsaKernel` → `VsaArchitecture`). A game shell names no architecture and no host. `DiceArchitecture` stays in `Definition/` for its own rules |
| B2 | Public `StartApp()` and `StopApp()`. The public `Run()` and `Stop()` go. A private `Run()` makes a new host and a new `AppBuilder` chain for each start, so `StartApp()` after `StopApp()` is a full reset. A serialized bool "Auto-start app" (default true): the Unity message `Start()` calls `StartApp()` when it is true. `Awake` keeps the owner claim, `DontDestroyOnLoad` and the static claim, but does not start the app. `SessionBus` and the tests change to `StartApp()` and `StopApp()` |
| B3 | Confirmed by the user ("B3 i agree with your approach"). The shell is the entry and owns the builder chain. `protected virtual AppBuilder<ShellApp> Compose(AppBuilder<ShellApp> app) => app;` for custom links. The package adds its links as extension methods on `AppBuilder<TApp>` (`WithUnitySettings(assets)`, `WithUnityServices()`). The default modules are `ScannedModules`. `DiceHost`, `SampleHost` and `TestSuiteHost` go, or their module list moves to a `Compose` override. `UnityHost : AppHost` keeps only platform work: `Configure`, `Start` and `Dispose` for the app scope and the view injection, `Arguments`. `IConfiguration` reads change to `HostArguments` |
| B4 | Add `UnityLoggerFactory : ILoggerFactory`, given in `WithUnityServices()` or in `UnityHost.Configure` |

A later direction of the user put the B3 links and B4 after the basic pass: first a basic shell over the plain `LocalHost`, then the Unity links again (see "The basic pass" and "Disabled for the basic pass").

Open question for the user, from the parent: should `UnityHost` derive from `LocalHost`? That needs a protected scope hook in vsa-template, so it is not in this migration.

Findings for the B2 timing change (the app starts in `Start`, after each `Awake`):

- No runtime code and no sample reads `Shell.Services` in `Awake` or `OnEnable`.
- The tests that add a shell with `AddComponent` and assert at once must call `StartApp()`, or wait one frame.
- `ViewInjector` binds the loaded scenes when the app starts. The shell has execution order -10000, so its `Start` runs before the `Start` of the views. A view that reads its target in `OnEnable` does not get it. No view does that now.

Findings for the app scope (B3):

- `PresenterScope` is gone. `LocalHost.Start` shows the new shape: make a scope, set `ScopeContext.Context` to `SynchronizationContext.Current`, then call `JoinRouter()` on the scope. `UnityHost.Start` must do the same before the view injection.

## Blocker B5: the definition code has no place in Unity

Errors (first compile):

```text
Runtime\UnityHost.cs(7,14): error CS0234: The type or namespace name 'Architecture' does not exist in the namespace 'Umpire'
Runtime\VsaShellOfTArchitecture.cs(8,31): error CS0246: The type or namespace name 'VsaArchitecture' could not be found
```

Cause: in preview.24, `Umpire.dll` held the definition API (`Umpire.Architecture`, `VsaArchitecture`, `Layer`, `RuleBook`). In preview.25 these types are in `definition/netstandard2.0/Umpire.Definition.dll` and `Umpire.Vsa.Definition.dll`, "check-time code, not for the runtime". The template builds each `Definition/` project as its own DLL, and the engine reads it from `umpire-definitions/`. Unity has no such build step.

Definition code in this project:

| File | Assembly now | Content |
|---|---|---|
| `Assets/DiceGame/Definition/DiceArchitecture.cs` | `Assembly-CSharp` (no asmdef), so also the player | Rules of the dice game |
| `Assets/TestSuite/App/Packs/TestSuite/Definition/TestSuiteArchitecture.cs` | `VSA.TestSuite` | A new layer `CliCommand` and its rules |
| `Assets/TestSuite/App/Packs/TestSuite/Definition/CliCommand.cs` | `VSA.TestSuite` | `record CliCommand : Layer` |

The B1 decision keeps `DiceArchitecture` in `Definition/`. But it does not say how Unity compiles it, and the TestSuite needs its custom layer.

Options:

1. An Editor-only asmdef in each `Definition/` folder, and the two definition DLLs vendored as Editor-only plugins. The player gets no check-time code. Not known: the engine analyzer in the Unity compiler must find a definition that the runtime assembly does not reference. If it does not, only the `VsaArchitecture` rules run in Unity, and the custom rules of Dice and TestSuite do nothing until the engine runs for Unity.
2. Vendor the two definition DLLs as runtime plugins, and keep the definition code in the runtime assemblies. This is the preview.24 shape. The player then holds check-time code, against the template rule.
3. Take the definition code out of the Unity compile (for example to a folder with a `~` suffix) until vsa-unity runs the engine. The custom rules of Dice and TestSuite stop.

For options 1 and 2, `update-umpire.ps1` must also copy `definition/netstandard2.0/`.

## Checks after the basic pass

| Item | Result |
|---|---|
| The engine analyzer loads in the Unity compiler | Yes. It reports `UMP010101`, `UMP010105` and `UMP010106` warnings, and no `CS8032` or `UMP010003` |
| `Umpire.dll` in `Runtime/Plugins/` and in `Runtime/Analyzers/` | No "Multiple precompiled assemblies" error |
| The new `System.Memory`, `System.Buffers`, `System.Numerics.Vectors`, `System.Threading.Tasks.Extensions` DLLs | No compile conflict. The Mono and IL2CPP players build |
| The rule IDs in the package `.globalconfig` files | The package assemblies get no `UMP` warning, so the IDs still match |
| `UMP` warnings in `Assets/StatusLab/` and `Assets/SampleApp/` | Warnings only. Not compared with preview.24 |
| IL2CPP: open handlers closed over struct type arguments (vsa-template #382) | `typeArguments=Deck,Hand` passes. The send of these commands is blocked by B6 |
| The `engine/net8.0` rule engine | Not checked: vsa-unity has no step that runs it |
| `UmpireConfig` reflection binding under stripping (vsa-template #388) | Not checked: the basic pass has no settings |
