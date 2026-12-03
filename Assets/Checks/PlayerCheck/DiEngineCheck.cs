using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace Checks {
    // The checks of the cause of the extra-app failure (docs/il2cpp-second-app-stop/RESULTS.md).
    // They read internal members of Microsoft.Extensions.DependencyInjection and System.Linq.Expressions. If a member
    // is not there (a different build, or the linker removed it), the value is "missing".
    static class DiEngineCheck {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        // The DI engine of a provider: DynamicServiceProviderEngine compiles an expression tree for a service after its
        // second resolve. RuntimeServiceProviderEngine only uses reflection.
        public static string EngineOf(IServiceProvider provider) {
            var root = provider as ServiceProvider ?? provider?.GetType().GetProperty("RootProvider", Any)?.GetValue(provider) as ServiceProvider;
            if (root == null) {
                return "missing (" + provider?.GetType().Name + ")";
            }
            var engine = typeof(ServiceProvider).GetField("_engine", Any)?.GetValue(root);
            return engine?.GetType().Name ?? "missing";
        }

        // The engine of a plain provider, with no Umpire code.
        public static string DefaultEngine() => EngineOf(new ServiceCollection().BuildServiceProvider());

        // "interpreted" if Expression.Compile gives a delegate of the System.Linq.Expressions interpreter (no JIT).
        public static string ExpressionCompile() {
            var probe = Expression.Lambda<Func<int>>(Expression.Constant(1)).Compile();
            return probe.Target?.GetType().Name == "LightLambda" ? "interpreted" : "compiled";
        }

        // The shared boxed false of System.Linq.Expressions. The interpreter uses this object as the start value of a
        // bool variable. vsa-template#458: IL2CPP writes the ref bool of Monitor.Enter(object, ref bool) into it, so
        // after the first interpreted lock it holds true.
        public static string BoxedFalse() {
            var utils = typeof(Expression).Assembly.GetType("System.Linq.Expressions.Utils");
            var field = utils?.GetField("BoxedFalse", Any);
            return field == null ? "missing" : field.GetValue(null)?.ToString() ?? "null";
        }

        // The lock of a scoped resolve, as the DI expression engine makes it: Monitor.Enter(sync, ref taken) in a try,
        // Monitor.Exit(sync) in the finally if taken. Three runs: "ok" or the exception type for each run.
        public static string InterpretedLock() {
            var sync = Expression.Constant(new object());
            var taken = Expression.Variable(typeof(bool), "taken");
            var enter = typeof(Monitor).GetMethod(nameof(Monitor.Enter), new[] { typeof(object), typeof(bool).MakeByRefType() });
            var exit = typeof(Monitor).GetMethod(nameof(Monitor.Exit), new[] { typeof(object) });
            var body = Expression.Block(typeof(int), new[] { taken },
                Expression.TryFinally(
                    Expression.Block(Expression.Call(enter, sync, taken), Expression.Constant(1)),
                    Expression.IfThen(taken, Expression.Call(exit, sync))));
            var run = Expression.Lambda<Func<int>>(body).Compile();
            return string.Join(",", Enumerable.Range(0, 3).Select(_ => Try(() => run())));
        }

        static string Try(Action action) {
            try {
                action();
                return "ok";
            } catch (Exception e) {
                return e.GetType().Name;
            }
        }

        // A plain DI provider with no Umpire code: one scoped service, resolved three times in one scope. The dynamic
        // engine compiles the resolver on a thread pool thread after the second resolve, so the check waits for it.
        public static string ScopedResolve() {
            var provider = new ServiceCollection().AddScoped<ScopedProbe>().BuildServiceProvider();
            var scope = provider.CreateScope();
            var results = new string[3];
            for (var i = 0; i < 3; i++) {
                results[i] = Try(() => scope.ServiceProvider.GetRequiredService<ScopedProbe>());
                if (i == 1) {
                    Thread.Sleep(1000);
                }
            }
            return string.Join(",", results);
        }

        sealed class ScopedProbe {
        }
    }
}
