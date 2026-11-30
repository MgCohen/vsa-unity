using System;
using System.Linq;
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
    }
}
