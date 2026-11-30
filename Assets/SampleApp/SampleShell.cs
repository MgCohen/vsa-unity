using Umpire.Unity;
using UnityEngine;

namespace SampleApp {
    // The shell of the IL2CPP check. ScannedModules finds the Sample module.
    public sealed class SampleShell : VsaShell {
        protected override void OnStop() => Debug.Log("CHECK stopped");
    }
}
