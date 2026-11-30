using System;
using System.Collections.Generic;
using System.Reflection;
using Umpire.Config;
using Umpire.Kernels;

namespace Umpire.Unity {
    public static class UnitySettingsExtensions {
        // Sets the settings sources of the app, in this order. The first source that gives settings wins:
        //   1. The settings assets, in list order.
        //   2. The UnitySettings classes of the assembly of the module and of the given assemblies, in name order.
        //   3. .umpireconfig in AppContext.BaseDirectory, the default of the template.
        // A module with no settings in a source gets new TSettings(). A later WithSettings replaces these sources.
        public static AppBuilder<TApp> WithUnitySettings<TApp>(
            this AppBuilder<TApp> app, IEnumerable<ModuleSettingsAsset> assets, params Assembly[] assemblies)
            where TApp : App {
            if (app == null) {
                throw new ArgumentNullException(nameof(app));
            }
            return app.WithSettings(
                new AssetSettings(assets),
                new UnitySettingsClasses(assemblies),
                new UmpireConfigSettings(UmpireConfig.In(AppContext.BaseDirectory)));
        }
    }
}
