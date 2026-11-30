using System.IO;
using System.Linq;
using NUnit.Framework;
using Umpire.Kernels;
using Umpire.Vsa.Composition;
using UnityEditor;

namespace Umpire.Unity.Editor.Tests {
    public sealed class EmptyApp : App<VsaKernel> {
    }

    public sealed class AppBuilderTests {
        // The template chain in Edit Mode. ScannedModules does not read a test assembly, so the app gives no modules.
        [Test]
        public void An_app_over_LocalHost_starts_and_stops_in_Edit_Mode() {
            var app = AppBuilder<EmptyApp>.WithHost(new LocalHost()).WithModules(new FixedModules()).Run();
            Assert.That(app.State, Is.EqualTo(AppState.Running));

            app.Stop();

            Assert.That(app.State, Is.EqualTo(AppState.Stopped));
        }
    }

    public sealed class ShellEditModeTests {
        // Unity sends the Reset message when a component is added in the Editor. A static method with that name
        // logs "Failed to call static function Reset".
        [Test]
        public void A_shell_added_in_Edit_Mode_logs_no_error() {
            var go = new UnityEngine.GameObject("Shell");
            try {
                go.AddComponent<VsaShell>();

                UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
            } finally {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    public sealed class AnalyzerTests {
        const string Folder = "Packages/com.umpire.unity/Runtime/Analyzers";
        const string Entry = Folder + "/Umpire.Engine.Analyzer.dll";

        // The engine analyzer and each DLL that it loads. Roslyn loads a dependency only if it is an analyzer item.
        static string[] Analyzers() =>
            Directory.GetFiles(Folder, "*.dll").Select(path => path.Replace('\\', '/')).OrderBy(path => path).ToArray();

        [Test]
        public void The_analyzer_folder_has_the_engine_analyzer() =>
            Assert.That(Analyzers(), Does.Contain(Entry));

        [TestCaseSource(nameof(Analyzers))]
        public void The_analyzer_DLL_has_the_RoslynAnalyzer_label(string analyzer) =>
            Assert.That(AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(analyzer)), Does.Contain("RoslynAnalyzer"));

        [TestCaseSource(nameof(Analyzers))]
        public void The_analyzer_DLL_is_not_in_a_player_or_the_editor(string analyzer) {
            var plugin = (PluginImporter)AssetImporter.GetAtPath(analyzer);

            Assert.That(plugin.GetCompatibleWithAnyPlatform(), Is.False);
            Assert.That(plugin.GetCompatibleWithEditor(), Is.False);
        }

        [TestCaseSource(nameof(Analyzers))]
        public void The_analyzers_run_on_an_assembly_that_references_Umpire_Unity(string analyzer) {
            var rsp = Directory.GetFiles("Library/Bee/artifacts", "Umpire.Unity.Editor.Tests.rsp", SearchOption.AllDirectories);
            var name = Path.GetFileName(analyzer).Replace(".", "\\.");

            Assert.That(rsp, Is.Not.Empty);
            Assert.That(File.ReadAllText(rsp[0]),
                Does.Match("-analyzer:\"[^\"]*com\\.umpire\\.unity[^\"]*/Runtime/Analyzers/" + name + "\""));
        }
    }
}
