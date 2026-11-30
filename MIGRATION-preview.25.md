# Migration to vsa-template 0.2.0-preview.25

Status: **stopped at a blocker**. The vendor step works. The package `com.umpire.unity` does not compile, because preview.25 removed the pack app types and moved the module and settings hooks from `AppHost` to `AppBuilder`. A fix needs design decisions about the public shell API of vsa-unity.

| Item | Value |
|---|---|
| From | 0.2.0-preview.24 |
| To | 0.2.0-preview.25 (vsa-template `9eb4297a`, 294 commits after preview.24) |
| Branch | `migrate/preview.25` |
| Batch compile | Exit 1, 43 errors (`Umpire.Unity` and the sample assemblies) |
| `run-tests.ps1`, `il2cpp-check.ps1` | Not run: the project does not compile |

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

## Not checked

The compile stopped in `Umpire.Unity`, so these items are not known yet:

- The engine analyzer loads in the Unity compiler (no `CS8032` or `UMP010003` in the log, but no assembly that uses it compiled).
- The new `System.Memory`, `System.Buffers`, `System.Numerics.Vectors` and `System.Threading.Tasks.Extensions` DLLs do not conflict with the `netstandard2.1` profile of Unity.
- The rule IDs in `Umpire.Unity.globalconfig` and `Umpire.Unity.Editor.globalconfig` are still valid.
- The `engine/net8.0` rule engine: vsa-unity has no step that runs it. The template notes that `--stage Build` is removed (`UMP030401`).
- IL2CPP: struct type arguments with `MakeGenericType` (vsa-template #382), and the `UmpireConfig` reflection binding under stripping (#388).
