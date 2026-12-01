using System.IO;
using NUnit.Framework;
using Umpire.Unity.Editor.Checks;
using UnityEngine;

namespace Umpire.Unity.Editor.Tests {
    public sealed class EngineCallTests {
        string root;

        [SetUp]
        public void MakeProject() {
            root = Path.Combine(Path.GetTempPath(), "umpire-engine-call-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "Assets"));
        }

        [TearDown]
        public void DeleteProject() => Directory.Delete(root, true);

        [Test]
        public void Each_folder_with_a_config_file_is_one_block() {
            Config("Assets/Samples/Dice", "");
            Config("Assets/Samples/Basic", "");

            var blocks = EngineCall.Blocks(root);

            Assert.That(blocks, Is.EquivalentTo(new[] { Full("Assets/Samples/Dice"), Full("Assets/Samples/Basic") }));
        }

        [Test]
        public void A_config_file_at_the_project_root_is_a_block() {
            Config("", "");

            Assert.That(EngineCall.Blocks(root), Is.EqualTo(new[] { Full("") }));
        }

        [Test]
        public void A_folder_hidden_from_Unity_holds_no_block() {
            Config("Assets/Samples/Old~", "");

            Assert.That(EngineCall.Blocks(root), Is.Empty);
        }

        [Test]
        public void The_state_folder_starts_at_the_folder_of_the_config_file() {
            Config("Assets/Samples/Dice", "umpire.state.path = \"../../../State/Dice\"\n");

            Assert.That(EngineCall.StateFolder(Full("Assets/Samples/Dice")), Is.EqualTo(Full("State/Dice")));
        }

        [Test]
        public void With_no_state_path_the_state_folder_is_State() {
            Config("Assets/Samples/Dice", "umpire.check.mode = \"Error\"\n");

            Assert.That(EngineCall.StateFolder(Full("Assets/Samples/Dice")), Is.EqualTo(Full("Assets/Samples/Dice/State")));
        }

        [Test]
        public void The_arguments_name_the_block_the_bin_and_the_references() {
            var arguments = EngineCall.Arguments("C:\\e\\umpire-engine.dll", "C:\\p\\Dice", "C:\\p\\Library\\ScriptAssemblies",
                new[] { "C:\\u\\UnityEngine", "C:\\k\\Plugins" });

            Assert.That(arguments, Is.EqualTo("\"C:/e/umpire-engine.dll\" jobs build --project \"C:/p/Dice\" --block \"C:/p/Dice\""
                + " --bin \"C:/p/Library/ScriptAssemblies\" --references \"C:/u/UnityEngine;C:/k/Plugins\""));
        }

        [TestCase("Dice.cs(3,5): error UMP020101: Views cannot use Factories.", LogType.Error)]
        [TestCase("umpire-engine: warning UMP030503: The app has more than one app class.", LogType.Warning)]
        [TestCase("umpire-engine: 0 errors, 0 warnings, 812 ms.", LogType.Log)]
        public void The_severity_of_an_output_line_comes_from_its_text(string line, LogType severity) =>
            Assert.That(EngineCall.Severity(line), Is.EqualTo(severity));

        void Config(string folder, string text) {
            var path = Path.Combine(root, folder);
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, EngineCall.ConfigFile), text);
        }

        string Full(string folder) => Path.GetFullPath(Path.Combine(root, folder)).Replace('\\', '/').TrimEnd('/');
    }
}
