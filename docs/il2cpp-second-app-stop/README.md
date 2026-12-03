# IL2CPP: the stop of a second extra app throws

This branch checks one question: does the problem come from the patched Editor of the `claude/csharp-unions-unity-2cbfe1` branch, or from Umpire? It uses the **stock** Editor `6000.6.6f1` and plain C# 9 code only.

## Result

The problem comes from Umpire (or from Microsoft DI in IL2CPP). The patched Editor is not the cause.

| CHECK line | Result |
|---|---|
| `extra-app-1` | `pong extra 1; stopped`: pass |
| `extra-app-2` | `pong extra 2; stop threw SynchronizationLockException: Object is not locked.`: **fail** |

Full output: [player-check.txt](player-check.txt).

## The check

`PlayerCheck.CheckExtraApp` runs two times. Each run:

1. Starts a `Raw.RawSample` app (the `Sample` module over its own `LocalHost`) beside the shell app.
2. Sends one ping.
3. Stops the app.

The request works in both runs. The stop works in run 1 and throws in run 2.

## The stack

The union branch has the full stack in `docs/csharp-patch/results/player-check-1-unions-then-modern.txt`:

```
SynchronizationLockException: Object is not locked.
  at System.Linq.Expressions.Interpreter.EnterTryCatchFinallyInstruction.Run (...)
  at Microsoft.Extensions.DependencyInjection.ServiceProvider.GetService (...)
  at Umpire.Kernels.LocalHost.Dispose ()
  at Umpire.Kernels.App.RunStopSteps (...)
  at Umpire.Kernels.App.StopNow (...)
  at Umpire.Kernels.App.Stop (...)
```

IL2CPP has no JIT, so Microsoft DI runs its compiled resolvers through the expression interpreter. A `lock` in an interpreted resolver fails on exit. Probably the second app gets the compiled resolver and the first app does not, but this branch does not prove that.

## Run it

```powershell
./player-check.ps1
```

The Editor Mono tests do not show the problem: they start and stop many apps, and they pass.
