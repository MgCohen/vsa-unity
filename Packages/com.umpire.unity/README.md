# com.umpire.unity

The Umpire framework (0.2.0-preview.27) for Unity 6000.6: the portable Umpire DLLs of the core and the VSA kernel, the Umpire engine analyzer, and the shell that starts an app.
A Unity app starts with one shell component on a GameObject of the first scene. The shell runs the same builder chain as a .NET app.

The VContainer bridge is off for now. See "Disabled for now".

## Install

Add the package to `Packages/manifest.json`:

```json
"com.umpire.unity": "https://github.com/MgCohen/vsa-unity.git?path=/Packages/com.umpire.unity#v0.1.0-preview.29"
```

Each release has a tag `v<version>`, the version in `package.json`. To use a later release, change the tag in the URL.

Each rule has its default values and its default severity on its class, so the package ships no rule values.

## Contents

| Path | Contains |
|---|---|
| `Runtime/Plugins/` | `Umpire.dll` (core), `Umpire.Vsa.dll` (VSA kernel), `Umpire.Binding.dll` (binder, factories) and their `netstandard2.0` third-party DLLs (8 DLLs) |
| `Analyzers/` | `Umpire.Engine.Analyzer.dll` (Roslyn 4.10) and each DLL that it loads (12 DLLs) |
| `Editor/Plugins/` | `Umpire.Definition.dll` and `Umpire.Vsa.Definition.dll`, for the Editor only: a `Definition/` asmdef compiles against them |
| `Editor/Engine~/` | The engine console `umpire-engine.dll` (`net8.0`). Unity does not load it: the model check runs it after each compile |
| `Editor/Checks/` | `UmpireBuild`: the model check after each compile |
| `Runtime/` | `Shell<TKernel>`, `Shell`, `VsaShell`, `UnityHost`, the scene binding: `Bound<T>`, `PresenterComponent<T>`, `SceneBinder`, the prefab factories: `IPrefabFactory`, `AddPrefabFactory`, the logger: `UnityLoggerFactory`, `UnityLogProvider`, and the module settings: `ModuleSettingsAsset`, `UnitySettings`, `WithUnitySettings` |
| `Runtime/Disabled~/` | The Unity links of earlier versions. Unity does not compile a folder whose name ends with `~` |
| `Tests/` | EditMode and PlayMode tests. `Tests/Disabled~/` has the tests of the disabled parts |

Unity 6 ships `System.Text.Json`, `System.Collections.Immutable` and the `Microsoft.Extensions.*.Abstractions` DLLs of DI and logging. The package does not ship a second copy, because a second copy is a compile error.

## Start the app

Put one shell on one GameObject of the first scene. Always put your own shell class in `Assets`:

```csharp
public sealed class GameShell : VsaShell {
    protected override void OnStart() => Debug.Log("The app runs.");

    protected override void OnStop() => Debug.Log("The app stopped.");
}
```

The shell names only the kernel: `VsaShell` is `Shell<VsaKernel>`, and the kernel selects the architecture (`VsaKernel` gives `VsaArchitecture`). The shell names no architecture and no host. Each shell implements `IAppEntry<TKernel>`, and the rule engine finds the app from the most derived shell class in the app code. A package from a git URL is in `Library/PackageCache`, which is not app code. So `VsaShell` itself on a GameObject runs, but the engine does not find the app (`UMP030502`).

```text
Shell.Awake                 claims the owner slot, DontDestroyOnLoad (no app start)
Shell.Start                 if "Auto-start app" is on: StartApp()
StartApp
├─ new UnityHost(Arguments)                    a LocalHost with the arguments and the Unity logger
└─ AppBuilder<ShellApp>.WithHost(host)
   ├─ .WithApp(() => new ShellApp(this))       the hooks go to the shell
   ├─ Compose(...)                             virtual: custom links
   └─ .Run()                                   ScannedModules, default settings
      └─ OnStart                               Shell.Services is set
StopApp                     app.Stop(): OnStop, then the host disposes the services
Shell.OnDestroy             Play Mode exit, player quit: StopApp()
```

| `Shell` member | Use |
|---|---|
| `StartApp()` | Starts a new app: a new host, new services and a new app object. It does nothing if the app runs, or if this shell does not own the app slot |
| `StopApp()` | Stops the app. `StartApp()` can start a new app after it |
| `AutoStartApp` ("Auto-start app" in the Inspector) | Default on. `Start` calls `StartApp()`. If off, call `StartApp()` yourself |
| `Arguments` | The arguments of the host. A player adds its process arguments, and they win |
| `Host` | The `LocalHost` of the running app, else null. Send a request with `host.SendAsync(request)` |
| `State`, `IsRunning` | The state of the app of this shell: `Stopped`, `Running` or `Stopping` |
| `Services` (static) | The services of the running app, else null |
| `AppIsRunning` (static) | True while the app of the owner shell runs |
| `Owner` (static) | The shell that owns the app slot, else null |
| `SettingsAssets` ("Settings Assets" in the Inspector) | The module settings assets. See [Module settings](#module-settings) |
| `Compose(app)` (protected virtual) | Adds links to the chain, for example `WithModules`, `WithServices` or `WithStep` |
| `OnStart()`, `OnStop()` (protected virtual) | The app hooks |

- The app starts in `Start`, after each `Awake`. Do not read `Shell.Services` in `Awake` or `OnEnable`.
- A second shell disables itself and does nothing. A scene change does not stop the app.
- `HostArguments` holds `--Key=Value` and `--Key value` of the arguments. The host ignores other arguments, for example `-batchmode`. Get it with `Shell.Services.GetRequiredService<HostArguments>()`.
- `ScannedModules` finds the modules in each loaded assembly that references `Umpire.dll`, apart from assemblies that reference NUnit. The Editor loads each assembly of the project, so two apps in one project see the modules of both. To give a fixed list, override `Compose`: `app.WithModules(new FixedModules(new ScoreModule()))`.
- The module name is the last part of the namespace of the module class.
- The Umpire logs go to the Unity console. `UnityHost` registers `UnityLoggerFactory` as the `ILoggerFactory` of the app. The category is in brackets, for example `[Umpire.Messages] ...`.
- The default chain has `WithUnitySettings`. See [Module settings](#module-settings).

### Module settings

A module with settings derives from `Module<TSettings>`. The default chain of the shell asks these sources in order. The first source that gives settings wins:

| Order | Source | Where |
|---|---|---|
| 1 | A `ModuleSettingsAsset` for the module | The Settings Assets list of the shell, in list order |
| 2 | A `UnitySettings` class | The assembly of the module and the assembly of the shell, in full name order |
| 3 | `.umpireconfig` | `AppContext.BaseDirectory`. A Unity app usually has no such file |
| 4 | `new TSettings()` | The default |

Settings asset:

```csharp
// The asset class needs a file of the same name: ScoreSettingsAsset.cs.
[CreateAssetMenu(menuName = "Game/Score Settings")]
public sealed class ScoreSettingsAsset : ModuleSettingsAsset<ScoreModule, ScoreSettings> {
    [SerializeField] int maxScore = 10;

    protected override ScoreSettings Create() => new ScoreSettings { MaxScore = maxScore };
}
```

Settings class in code:

```csharp
public sealed class ScoreCodeSettings : UnitySettings {
    public override TSettings Get<TSettings>(Module module) =>
        module is ScoreModule ? new ScoreSettings { MaxScore = 3 } as TSettings : null;
}
```

- Unity serializes fields, not properties. So `Create` makes the settings object from the fields of the asset.
- The shell reads the list at `StartApp`. A change of the list applies at the next start.
- A `UnitySettings` class needs a public constructor with no parameters.
- To use other sources, override `Compose` and call `WithSettings(...)` or `WithUnitySettings(assets, assemblies)`. The last call wins.

### Limitation: no recompile during Play Mode

The app does not survive a domain reload during Play Mode. If a script changes while the game runs, exit Play Mode and enter again. Use "Recompile After Finished Playing".

| Preferences > General > Script Changes While Playing | Result |
|---|---|
| Recompile And Continue Playing | Play Mode continues, but the app is lost. Nothing responds. |
| Recompile After Finished Playing | The app keeps running. Unity compiles after the exit. |
| Stop Playing And Recompile | Play Mode stops. The next entry starts a new app. |

With "Recompile And Continue Playing", Unity unloads all C# objects and keeps only the serializable fields of components. The app is not serializable, and `Owner` and `Services` are static. After the reload, `AppIsRunning` is false, `Services` and `Owner` are null, and `OnStop` does not run. The Console shows no error.

Enter Play Mode Options with domain reload off are supported: each entry starts a new app with clean static fields. The work to limit the damage of a reload is MgCohen/vsa-unity#74.

## Scene binding

The shell binds each `Bound<T>` behaviour of the loaded scenes to a `T` of the app scope. The app scope is the one scope of `LocalHost`: `SendAsync` and the events use it too.

```mermaid
flowchart LR
  S["App start"] --> B["SceneBinder scans the scenes"]
  B --> I["IBinder.Bind(behaviour)"]
  I --> T["T from its factory, else the app scope"]
  T --> C["Bound<T>.Bind(target)"]
```

```csharp
public sealed class ScoreLabel : PresenterComponent<ScorePresenter> {
    [SerializeField] Text label;
    protected override void Render() => label.text = Presenter.Score.ToString();
}

public sealed class RollPanel : Bound<RollController> {
    protected override void OnBind() { /* Target is the controller */ }
}
```

| Item | Behavior |
|---|---|
| `Bound<T>` | Base of each bound behaviour. `OnBind`, `OnRelease`, `Target` |
| `PresenterComponent<T>` | `Bound<T>` of a presenter. `Render` runs on the main thread |
| When | At the app start, and at each scene load |
| Inactive objects | Bound too |
| Target exists | A behaviour with a target keeps it |
| Target with no registration | Scoped: one target for each app |
| App stop | Each bound behaviour releases its target |

A module registration of `T` wins over the scoped default, for example `services.AddFactory<T>()` for one target for each behaviour.

If an asmdef with `overrideReferences` derives from `Bound<T>`, add `Umpire.Binding.dll` to its `precompiledReferences`.

## Prefab factories

A prefab factory makes a copy of a prefab and binds each `IBindable<T>` behaviour of the copy before `Start`. It uses the binder of `Umpire.Binding` (`AddFactory`, `IFactory<T>`, `IBinder`).

```csharp
// In a module
services.AddPrefabFactory<Character>();                  // Character : Bound<CharacterModel>
services.AddFactory<ItemData, ItemModel>((p, data) => new ItemModel(data));
services.AddPrefabFactory<ItemData, Item>();             // Item : Bound<ItemModel>

// In a behaviour or a controller
var hero = characters.Create(characterPrefab, parent);   // IPrefabFactory<Character>
var sword = items.Create(itemPrefab, swordData);         // IPrefabFactory<ItemData, Item>
```

| Item | Behavior |
|---|---|
| Target with a factory | From that factory |
| Target with no registration | Transient: one target for each copy |
| Scoped target, for example a presenter | Shared in the scope |
| Disposable transient target | `AddPrefabFactory` throws |
| Child and inactive behaviours | Bound too, with no argument |
| Destroy of the copy | Each behaviour releases its target |

## Disabled for now

| Part | Earlier use |
|---|---|
| `Umpire.Unity.VContainer` | The VContainer bridge (`VsaLifetimeScope`, `RegisterVsa`) |
| `VsaShell<TArchitecture>`, `Shell<TPack>` | Removed: the kernel selects the architecture |

The files are in `Runtime/Disabled~/` and `Tests/Disabled~/`. The VContainer bridge has issue #90. `docs/migrations/preview.25.md` in the repository lists each part and the sample that used it.

## Analyzers

`Analyzers/` holds the engine analyzer `Umpire.Engine.Analyzer.dll` and each DLL that it loads. Each DLL has the label `RoslynAnalyzer` and no platform, so Unity uses it as an analyzer, not as a library. Roslyn loads a dependency of an analyzer only if that file is also an analyzer item, so the folder holds all 12 DLLs. If a DLL does not load, the compiler gives `UMP010003`.

| Assembly | Umpire rules | Snapshot in `State/` | Rule values from |
|---|---|---|---|
| A consumer asmdef that references an Umpire DLL, under a `.umpireconfig` | Yes | Yes | The defaults, `Assets/Default.globalconfig`, or `.umpireconfig` |
| Another consumer asmdef, `Assembly-CSharp`, `Assembly-CSharp-Editor` | Yes | No | The defaults, or `Assets/Default.globalconfig` |
| The package asmdefs, the Unity packages | Off | No | `<AsmdefName>.globalconfig` |

- The analyzer folder is outside each asmdef folder, so Unity runs the analyzers on each assembly. An app asmdef with no `Umpire.Unity` reference (for example a pure domain asmdef) gets its snapshot too.
- The analyzer saves a snapshot only for an assembly that is or references an Umpire assembly, with its source files outside `Library/` and `Packages/`. When it saves none under a `.umpireconfig`, it gives `UMP030807` with the reason.
- To change a severity, write `dotnet_diagnostic.<rule ID>.severity = <value>` in `Assets/Default.globalconfig`. A `<AsmdefName>.globalconfig` next to an asmdef replaces it for that asmdef.
- The package code is framework code, so each package asmdef sets the `UMP` rules to `none`.
- The package code is C# 9, the default language version of Unity 6000.6.

### `.umpireconfig`: one block for each app

A `.umpireconfig` file marks the root folder of one app: one block, with one app class. The analyzer finds the nearest `.umpireconfig` above the source files of an assembly, so no `csc.rsp` is necessary. Unity does not import the file, because its name starts with a dot.

```
Assets/Samples/DiceGame/.umpireconfig
umpire.paths.state = "../../../State/DiceGame"
umpire.UMP010101.max = 140
```

| Key | Use |
|---|---|
| `umpire.paths.state` | The `State/` folder of the block, relative to the folder of `.umpireconfig`. Default: `State`. Put it outside `Assets/`, so Unity does not import the JSON files |
| `umpire.UMP<id>.<value>` | A rule value |

After a value change, make a clean compile with `CompilationPipeline.RequestScriptCompilation(RequestScriptCompilationOptions.CleanBuildCache)`. A value change does not start a compile, so the old findings stay until then.

## Model check after each compile

In .NET, an MSBuild target runs the engine job `jobs build` after each build. Unity has no MSBuild, so `Editor/Checks/UmpireBuild.cs` runs the same job:

1. Unity compiles. The analyzer writes `State/Snapshots/<Assembly>.snapshot.json` for each assembly of a block.
2. After the domain reload, `UmpireBuild` runs `Editor/Engine~/umpire-engine.dll jobs build --block <block> --bin Library/ScriptAssemblies` with the .NET runtime of the Editor (`Editor/Data/NetCoreRuntime`), once for each `.umpireconfig`.
3. The job writes `State/Architectures/` and `State/Stamps/`, and checks the model. Each finding goes to the Console with the prefix `[Umpire]`.
4. If an architecture file changed, `UmpireBuild` starts one more compile, so the analyzer uses the new architecture.

- A Play Mode reload does not run the job. The menu item **Tools > Umpire > Check the model** runs it at any time.
- A custom definition goes in `Definition/` of the app folder, with an Editor-only asmdef that names `Umpire.Definition.dll` and `Umpire.Vsa.Definition.dll` in `precompiledReferences`. See `Assets/Samples/DiceGame/Definition/`.

## Code rules in Unity

- A `MonoBehaviour` uses a block namespace (`namespace X { }`), not a file-scoped namespace.
- An assembly definition (`.asmdef`) is one layer. Its references give the layers and the Umpire DLLs that the layer can use. A module asmdef with `overrideReferences` lists `Umpire.dll` and `Umpire.Vsa.dll`.
- Unity compiles app code as C# 9. A positional record or an `init` accessor needs an internal `IsExternalInit` class in the assembly (#31). The package does not ship it. Add `namespace System.Runtime.CompilerServices { static class IsExternalInit { } }` in one file of the assembly.
- Definition code (`VsaArchitecture`, `Layer`, `RuleBook`) is not in the runtime DLLs. It compiles only in an Editor-only `Definition/` asmdef (see "Model check after each compile").

## Rule engine

Unity does not run the Umpire rule engine (#8). The archive of preview.25 has the engine in `engine/net8.0/`, but vsa-unity does not vendor it and has no step that runs it.

## IL2CPP

The package supports managed stripping Minimal only. The package has no `link.xml`, and Umpire has no linker markers.

| Player of the player check | Stripping | Result |
|---|---|---|
| Mono | Minimal | Pass |
| IL2CPP | Minimal | One known failure: a scoped resolve throws `SynchronizationLockException` in `Microsoft.Extensions.DependencyInjection` (MgCohen/vsa-template#458). The other lines pass |

- `./player-check.ps1 -Backend Mono2x` in the repository is a fast linker check: the Unity linker also runs for Mono.

## Open questions

The open questions are GitHub issues: https://github.com/MgCohen/vsa-unity/issues. For example, the package id is #26.

- Unity CI: a Unity license in GitHub Actions needs a license secret. The Unity checks run on a dev computer only.
- The package keeps the Umpire DLLs in git, because Unity cannot restore NuGet packages. `update-umpire.ps1` copies them from the template release archive (#68).
