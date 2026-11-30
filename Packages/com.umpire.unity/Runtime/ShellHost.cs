using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Umpire.Kernels;
using UnityEngine;

namespace Umpire.Unity {
    // The host of a shell: the LocalHost of the template, with the arguments of the shell. LocalHost has no
    // constructor with arguments, so this class sets Args.
    // A player adds the arguments of its process after the shell arguments, so the process arguments win.
    // The Editor does not: its process arguments belong to the Editor, not to the app.
    sealed class ShellHost : LocalHost {
        public ShellHost(string[] arguments) {
            Args = Application.isEditor
                ? arguments
                : arguments.Concat(Environment.GetCommandLineArgs().Skip(1)).ToArray();
        }

        // The Umpire logs go to the Unity console. Without an ILoggerFactory, Umpire uses the null logger.
        // The factory method needs no reflection, so the IL2CPP linker cannot strip the constructor.
        protected override void Configure(IServiceCollection services, AppTypes types) {
            base.Configure(services, types);
            services.AddSingleton<ILoggerFactory>(_ => new UnityLoggerFactory());
        }
    }
}
