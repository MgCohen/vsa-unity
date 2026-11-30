using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umpire.Kernels;
using Umpire.Unity.Tests.Probe;

namespace Umpire.Unity.Tests {
    // The default chain of the shell has WithUnitySettings: the settings assets, then the UnitySettings classes.
    public sealed class SettingsTests {
        [TearDown]
        public void DestroyTheShells() => Shells.DestroyAll();

        [Test]
        public void A_settings_asset_on_the_shell_gives_the_module_settings() {
            var shell = Shells.Add(autoStart: false);
            shell.SettingsAssets.Add(ProbeSettingsAsset.With("asset"));

            shell.StartApp();

            Assert.That(Shell.Services.GetRequiredService<ProbeSettings>().Source, Is.EqualTo("asset"));
        }

        [Test]
        public void The_first_asset_for_a_module_wins() {
            var shell = Shells.Add(autoStart: false);
            shell.SettingsAssets.Add(null);
            shell.SettingsAssets.Add(ProbeSettingsAsset.With("first"));
            shell.SettingsAssets.Add(ProbeSettingsAsset.With("second"));

            shell.StartApp();

            Assert.That(Shell.Services.GetRequiredService<ProbeSettings>().Source, Is.EqualTo("first"));
        }

        [Test]
        public void Without_an_asset_a_UnitySettings_class_gives_the_module_settings() {
            Shells.Start();

            Assert.That(Shell.Services.GetRequiredService<ProbeSettings>().Source, Is.EqualTo("code"));
        }

        [Test]
        public void A_change_of_the_assets_applies_at_the_next_start() {
            var shell = Shells.Start();
            shell.SettingsAssets.Add(ProbeSettingsAsset.With("asset"));

            Assert.That(Shell.Services.GetRequiredService<ProbeSettings>().Source, Is.EqualTo("code"));

            shell.StopApp();
            shell.StartApp();

            Assert.That(Shell.Services.GetRequiredService<ProbeSettings>().Source, Is.EqualTo("asset"));
        }
    }

    // The settings of the probe module in code. The shell assembly is a source of UnitySettings classes.
    public sealed class ProbeCodeSettings : UnitySettings {
        public override TSettings Get<TSettings>(Module module) =>
            module is ProbeModule ? new ProbeSettings { Source = "code" } as TSettings : null;
    }
}
