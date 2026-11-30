using System.Collections.Generic;
using System.Linq;
using Umpire.Kernels;

namespace Umpire.Unity {
    // Gives the settings of the first ModuleSettingsAsset for the module. The list is a copy, made when the chain is made.
    sealed class AssetSettings : ISettingsProvider {
        readonly ModuleSettingsAsset[] assets;

        internal AssetSettings(IEnumerable<ModuleSettingsAsset> assets) =>
            this.assets = assets?.Where(asset => asset != null).ToArray() ?? new ModuleSettingsAsset[0];

        public TSettings Get<TSettings>(Module module) where TSettings : class, new() {
            foreach (var asset in assets) {
                if (asset.Module == module.GetType()) {
                    return asset.Settings() as TSettings;
                }
            }
            return null;
        }
    }
}
