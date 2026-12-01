using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Umpire.Binding;
using Umpire.Kernels;
using UnityEngine;

namespace Umpire.Unity {
    // The host of a Unity app: the LocalHost of the template, with the arguments of the shell. LocalHost has no
    // constructor with arguments, so this class sets Args.
    // A player adds the arguments of its process after the shell arguments, so the process arguments win.
    // The Editor does not: its process arguments belong to the Editor, not to the app.
    sealed class UnityHost : LocalHost {
        readonly Assembly shellAssembly;

        public UnityHost(string[] arguments, Assembly shellAssembly) {
            this.shellAssembly = shellAssembly;
            Args = Application.isEditor
                ? arguments
                : arguments.Concat(Environment.GetCommandLineArgs().Skip(1)).ToArray();
        }

        // The binder of the app scope: the scope that SendAsync and the events use. Null when the app does not run.
        internal IBinder Binder => AppScope?.GetRequiredService<IBinder>();

        // The Umpire logs go to the Unity console. Without an ILoggerFactory, Umpire uses the null logger.
        // Register an instance, as the null logger of Umpire is: a lazy singleton takes the container lock, and on
        // IL2CPP that lock can throw SynchronizationLockException (vsa-template#458). The factory holds no
        // resources, so the container need not dispose it.
        // The scene binder needs IBinder and a registration of the target of each Bound<T> class.
        protected override void Configure(IServiceCollection services, AppTypes types) {
            base.Configure(services, types);
            services.AddSingleton<ILoggerFactory>(new UnityLoggerFactory());
            services.AddBinding();
            AddSceneTargets(services, types);
        }

#if ENABLE_IL2CPP
        // vsa-template#458: IL2CPP has no JIT, so the DI expression engine runs in the interpreter, where it fails.
        protected override IServiceProvider BuildProvider(IServiceCollection services) =>
            DiEngine.UseReflection(base.BuildProvider(services));
#endif

        // Registers the T of each Bound<T> class of the app as scoped, if T has no registration: one target for each
        // app scope, as for a presenter. A scene controller then needs no registration. The host runs after the
        // modules, so a module registration wins, for example AddFactory<T>() for one target for each behaviour.
        // The binder asks the factory of T first, so a factory with no registration of T also wins.
        void AddSceneTargets(IServiceCollection services, AppTypes types) {
            var behaviours = types.Declared()
                .Concat(TypesOf(shellAssembly))
                .Where(type => type.IsClass && !type.IsAbstract && typeof(IBoundBehaviour).IsAssignableFrom(type))
                .Distinct();
            foreach (var behaviour in behaviours) {
                var target = TargetOf(behaviour);
                if (target != null && target.IsClass && !target.IsAbstract && !target.ContainsGenericParameters) {
                    services.TryAdd(ServiceDescriptor.Scoped(target, target));
                }
            }
        }

        static Type TargetOf(Type behaviour) {
            for (var type = behaviour; type != null; type = type.BaseType) {
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Bound<>)) {
                    return type.GetGenericArguments()[0];
                }
            }
            return null;
        }

        // The shell class is often in an assembly with no module, so AppTypes does not read it.
        static IEnumerable<Type> TypesOf(Assembly assembly) {
            if (assembly == null) {
                return Enumerable.Empty<Type>();
            }
            try {
                return assembly.GetTypes();
            } catch (ReflectionTypeLoadException e) {
                return e.Types.Where(type => type != null);
            }
        }
    }
}
