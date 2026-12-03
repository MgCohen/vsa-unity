# Issue text for vsa-template

**Issue:** [vsa-template#477](https://github.com/MgCohen/vsa-template/issues/477)

**Title:** Unity IL2CPP: a bare LocalHost provider throws SynchronizationLockException (#458 is fixed only in UnityHost)

---

In a Unity IL2CPP player, a provider that `AppHost.BuildProvider` makes uses the dynamic DI engine. After some resolves, a scoped resolve throws `SynchronizationLockException: Object is not locked`. #458 found the cause. vsa-unity#101 fixed it only in `UnityHost`, so each other host still fails: a bare `LocalHost`, a test host, a custom host.

## Error

From the vsa-unity IL2CPP player check (`./player-check.ps1`, stock Editor 6000.6.6f1, Umpire 0.2.0-preview.27). The check starts the Raw sample (a bare `LocalHost`) two times beside the shell app:

```text
CHECK extra-app-1=pong extra 1; stopped
CHECK extra-app-2=pong extra 2; stop threw SynchronizationLockException: Object is not locked.

  at System.Linq.Expressions.Interpreter.EnterTryCatchFinallyInstruction.Run (...)
  at Microsoft.Extensions.DependencyInjection.ServiceProvider.GetService (...)
  at Umpire.Kernels.LocalHost.Dispose ()
  at Umpire.Kernels.App.Stop (...)
```

## Cause

```text
AppHost.BuildProvider → services.BuildServiceProvider()
  └─ DI 8.0.1 netstandard2.0 build → always DynamicServiceProviderEngine
       └─ after the 2nd resolve of a service: Expression.Compile of a resolver
            └─ IL2CPP has no JIT → System.Linq.Expressions interpreter
                 └─ Monitor.Enter(sync, ref taken): IL2CPP writes true into the shared Utils.BoxedFalse
                      └─ each later interpreted lock → SynchronizationLockException
```

The first interpreted lock in the process passes. It changes the shared box, so each later interpreted lock fails, in each provider. The proof lines of the player check:

| CHECK line | IL2CPP value |
|---|---|
| `di-engine-default` | `DynamicServiceProviderEngine` |
| `expression-compile` | `interpreted` |
| `boxed-false-after-extra-2` | `True` |
| `interpreted-lock` (3 runs, first in process) | `ok,SynchronizationLockException,SynchronizationLockException` |
| `di-scoped-resolve` (plain DI, no Umpire) | `ok,ok,SynchronizationLockException` |

The netstandard2.1 and .NET builds of DI select `RuntimeServiceProviderEngine` when the runtime cannot compile code. The netstandard2.0 build does not have this check. The `Microsoft.Extensions.DependencyInjection.DisableDynamicEngine` switch has no effect on the netstandard2.0 build.

## Fix

Move the engine choice of vsa-unity `DiEngine` into the kernel, so that each `AppHost` provider gets it:

```csharp
protected virtual IServiceProvider BuildProvider(IServiceCollection services) {
    provider = services.BuildServiceProvider();
    DiEngine.UseReflectionIfInterpreted(provider);
    return provider;
}
```

`DiEngine.UseReflectionIfInterpreted` compiles one small lambda, one time. If the delegate target is the interpreter `LightLambda`, it sets `ServiceProvider._engine` to `RuntimeServiceProviderEngine.Instance`. If the DI members are not there, it throws a clear error. With a JIT, it does nothing.

The patch: `docs/il2cpp-second-app-stop/vsa-template-fix.patch` in vsa-unity (branch `claude/il2cpp-di-engine` of a local vsa-template copy). It adds `src/framework/Kernel/Hosts/DiEngine.cs`, one line in `AppHost`, `DiEngineTests` and one row in `docs/composition.md`.

## Results

| Check | Result |
|---|---|
| `dotnet test tests/Composition.Tests` | 289 of 289 pass |
| vsa-unity IL2CPP player check, `Umpire.dll` from preview.27 + fix | Pass. `extra-app-1` and `extra-app-2` stop. |
| vsa-unity `run-tests.ps1`, same DLL | EditMode 49 of 49, PlayMode 48 of 48 |

## Notes

- A Unity player must keep `RuntimeServiceProviderEngine` (the linker removes it). The `link.xml` of com.umpire.unity does this.
- After a release with the fix, vsa-unity can delete its own `DiEngine` and the `BuildProvider` override of `UnityHost`.
- Other option: put the netstandard2.1 DI build in the release archive (option 2 of #458). DI then selects the reflection engine itself, with no internal members. vsa-unity uses this build as its workaround.
