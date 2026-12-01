using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Umpire.Unity.Editor.Checks {
    // The parts of one engine call that need no Editor state: the blocks, the arguments, the state folder and the
    // severity of an output line. UmpireBuild runs the call.
    internal static class EngineCall {
        public const string ConfigFile = ".umpireconfig";
        const string DefaultState = "State";
        static readonly Regex StatePath = new Regex(@"^\s*umpire\.state\.path\s*=\s*""([^""]*)""", RegexOptions.Multiline);

        // Each folder with a .umpireconfig file is one block: one app class, one State/ folder. Unity ignores the
        // file, because its name starts with a dot. Folders that end with ~ are hidden from Unity, so they hold no block.
        public static IReadOnlyList<string> Blocks(string projectRoot) {
            var assets = Path.Combine(projectRoot, "Assets");
            var found = Directory.Exists(assets)
                ? Directory.EnumerateFiles(assets, ConfigFile, SearchOption.AllDirectories)
                : Enumerable.Empty<string>();
            var root = Path.Combine(projectRoot, ConfigFile);
            if (File.Exists(root)) {
                found = found.Prepend(root);
            }
            return found.Select(Path.GetDirectoryName)
                .Where(folder => !folder.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(part => part.EndsWith("~")))
                .Select(Normal).Distinct().ToList();
        }

        public static string Arguments(string engine, string block, string bin, IEnumerable<string> references) =>
            $"{Quote(engine)} jobs build --project {Quote(block)} --block {Quote(block)} --bin {Quote(bin)}"
            + $" --references {Quote(string.Join(";", references.Select(Normal)))}";

        // The value of umpire.state.path starts at the folder of .umpireconfig. With no value, it is State/.
        public static string StateFolder(string block) {
            var config = Path.Combine(block, ConfigFile);
            var text = File.Exists(config) ? File.ReadAllText(config) : "";
            var match = StatePath.Match(text);
            var path = match.Success && match.Groups[1].Value.Length > 0 ? match.Groups[1].Value : DefaultState;
            return Normal(Path.GetFullPath(Path.Combine(block, path)));
        }

        public static LogType Severity(string line) =>
            line.Contains(": error ") ? LogType.Error
            : line.Contains(": warning ") ? LogType.Warning
            : LogType.Log;

        static string Normal(string path) => path.Replace('\\', '/').TrimEnd('/');

        static string Quote(string value) => "\"" + Normal(value) + "\"";
    }
}
