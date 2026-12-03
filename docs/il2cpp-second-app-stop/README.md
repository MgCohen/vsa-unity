# IL2CPP: the stop of a second extra app throws

The cause is the netstandard2.0 build of Microsoft DI 8.0.1 together with an IL2CPP defect in the expression interpreter (vsa-template#458). Umpire changes the DI engine only in `UnityHost`, so a bare `LocalHost` provider still fails. The real fix is in vsa-template (`AppHost`). This branch uses the netstandard2.1 DI build as a workaround, and all checks pass.

## Results

| Run | Setup | `extra-app-1` | `extra-app-2` | Player check | Tests |
|---|---|---|---|---|---|
| [0-baseline](results/0-baseline.txt) | Release DLLs | pass | **fail** | fail | not run |
| [1-proof](results/1-proof.txt) | Release DLLs + proof lines | pass | **fail** | fail | not run |
| [2-template-fix](#the-vsa-template-fix) | `Umpire.dll` with the fix | pass | pass | pass | 49/49, 48/48 |
| [3-workaround](results/3-workaround.txt) | DI netstandard2.1 build | pass | pass | pass | [49/49, 48/48](results/3-workaround-tests.txt) |
| [3-workaround-mono](results/3-workaround-mono.txt) | Same, Mono player | pass | pass | pass | not run |

[0-first-run](results/0-first-run.txt) is the first run on the `claude/il2cpp-second-app-stop` branch. The test XML files are in [results](results).

## Cause

```text
LocalHost (AppHost.BuildProvider) → services.BuildServiceProvider()
  └─ DI 8.0.1 netstandard2.0 build → always DynamicServiceProviderEngine
       └─ after the 2nd resolve of a service: Expression.Compile of a resolver (thread pool)
            └─ IL2CPP has no JIT → System.Linq.Expressions interpreter
                 └─ Monitor.Enter(sync, ref taken): IL2CPP writes true into the shared Utils.BoxedFalse
                      └─ each later interpreted lock → SynchronizationLockException in LocalHost.Dispose
```

`UnityHost` sets the reflection engine on IL2CPP (`DiEngine.UseReflection`, vsa-unity#101). The Raw sample uses a bare `LocalHost`, so its provider keeps the dynamic engine.

### The proof lines

`PlayerCheck` writes these lines ([DiEngineCheck.cs](../../Assets/Checks/PlayerCheck/DiEngineCheck.cs)). Values from [1-proof](results/1-proof.txt) and [2-template-fix](#the-vsa-template-fix):

| CHECK line | Shows | IL2CPP value |
|---|---|---|
| `di-engine-default` | Engine of a plain provider | `DynamicServiceProviderEngine` |
| `di-engine-shell` | Engine of the shell provider | `RuntimeServiceProviderEngine` |
| `expression-compile` | Compile mode | `interpreted` |
| `boxed-false-after-extra-2` | Shared interpreter box | `True` (expected `False`) |
| `interpreted-lock` | DI lock shape, 3 runs | `ok,SynchronizationLockException,SynchronizationLockException` |
| `di-scoped-resolve` | Plain DI, no Umpire | `ok,ok,SynchronizationLockException` |

- `interpreted-lock` in run 2 is the first interpreted lock of the process. It passes one time, then fails. This is the shared box.
- `di-scoped-resolve` fails with no Umpire code. Umpire is not the cause, but each `AppHost` provider gets the defect.
- A PowerShell check on .NET showed that the netstandard2.0 build keeps `DynamicServiceProviderEngine` when the `Microsoft.Extensions.DependencyInjection.DisableDynamicEngine` switch is true. `ServiceProviderOptions` has no engine option.
- `LocalHost.Dispose` is not the cause. It is only the first resolve after the box changes.

## The vsa-template fix

`AppHost.BuildProvider` gives the provider the reflection engine if `Expression.Compile` is interpreted. Then each host gets it, not only `UnityHost`.

| Item | Location |
|---|---|
| Patch (main) | [vsa-template-fix.patch](vsa-template-fix.patch) |
| Issue | [vsa-template#477](https://github.com/MgCohen/vsa-template/issues/477), text in [vsa-template-issue.md](vsa-template-issue.md) |
| Branch, main | `claude/il2cpp-di-engine` (cdff9956), local copy `C:\Dev\vsa-template.wt\il2cpp-di-engine` |
| Branch, preview.27 | `claude/il2cpp-di-engine-preview27` (1af79a1e), same copy |
| Player check | vsa-unity branch `claude/il2cpp-template-fix` |

The vsa-unity branch `claude/il2cpp-template-fix` has the `Umpire.dll` of a local build of 1af79a1e. Its results are in `docs/il2cpp-second-app-stop/results/2-template-fix*.txt` of that branch. The template tests pass: `dotnet test tests/Composition.Tests`, 289 of 289.

## The workaround in this branch

`Packages/com.umpire.unity/Runtime/Plugins/Microsoft.Extensions.DependencyInjection.dll` is the netstandard2.1 build of DI 8.0.1 (96 040 bytes), from the NuGet package. On IL2CPP this build selects `RuntimeServiceProviderEngine` for each provider (`di-engine-default` in [3-workaround](results/3-workaround.txt)). On Mono it keeps the dynamic engine, and the Mono player passes.

> **Warning:** Do not run `update-umpire.ps1` before a release with the vsa-template fix (vsa-template#477). The script copies the netstandard2.0 DI build from the archive, and `extra-app-2` fails again.

## Run it

```powershell
./player-check.ps1
```

```powershell
./run-tests.ps1
```

## Open questions

- Why does app 1 pass? After app 1, `BoxedFalse` is `False`, so app 1 ran no interpreted lock. DI compiles a resolver on a thread pool thread, so the first use of a compiled resolver depends on time. This branch does not prove this.
