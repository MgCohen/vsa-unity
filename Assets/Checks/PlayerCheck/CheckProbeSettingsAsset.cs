using CheckProbe;
using Umpire.Unity;
using UnityEngine;

namespace Checks {
    // The settings asset of the CheckProbe module. PlayerCheckBuild puts an asset in the Settings Assets list of the shell.
    public sealed class CheckProbeSettingsAsset : ModuleSettingsAsset<CheckProbeModule, CheckProbeSettings> {
        [SerializeField]
        string source = "asset";

        [SerializeField]
        int value = 5;

        protected override CheckProbeSettings Create() => new CheckProbeSettings { Source = source, Value = value };
    }
}
