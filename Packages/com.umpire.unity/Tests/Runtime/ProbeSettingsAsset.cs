using Umpire.Unity.Tests.Probe;
using UnityEngine;

namespace Umpire.Unity.Tests {
    // A settings asset of the probe module. Unity needs the class in a file of the same name.
    public sealed class ProbeSettingsAsset : ModuleSettingsAsset<ProbeModule, ProbeSettings> {
        [SerializeField]
        string source;

        internal static ProbeSettingsAsset With(string source) {
            var asset = ScriptableObject.CreateInstance<ProbeSettingsAsset>();
            asset.source = source;
            return asset;
        }

        protected override ProbeSettings Create() => new ProbeSettings { Source = source };
    }
}
