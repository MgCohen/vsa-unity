using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Umpire.Kernels;
using UnityEngine;

namespace Umpire.Unity {
    // The host of a Unity app: the LocalHost of the template, with the arguments of the shell. LocalHost has no
    // constructor with arguments, so this class sets Args.
    // A player adds the arguments of its process after the shell arguments, so the process arguments win.
    // The Editor does not: its process arguments belong to the Editor, not to the app.
    sealed class UnityHost : LocalHost {
        public UnityHost(string[] arguments) {
            Args = Application.isEditor
                ? arguments
                : arguments.Concat(Environment.GetCommandLineArgs().Skip(1)).ToArray();
        }

        // The Umpire logs go to the Unity console. Without an ILoggerFactory, Umpire uses the null logger.
        // Register an instance, as the null logger of Umpire is: a lazy singleton takes the container lock, and on
        // IL2CPP that lock can throw SynchronizationLockException (vsa-template#458). The factory holds no
        // resources, so the container need not dispose it.
        protected override void Configure(IServiceCollection services, AppTypes types) {
            base.Configure(services, types);
            services.AddSingleton<ILoggerFactory>(new UnityLoggerFactory());
        }

#if ENABLE_IL2CPP
        // vsa-template#458: IL2CPP has no JIT, so the DI expression engine runs in the interpreter, where it fails.
        protected override IServiceProvider BuildProvider(IServiceCollection services) =>
            DiEngine.UseReflection(base.BuildProvider(services));
#endif
    }
}
