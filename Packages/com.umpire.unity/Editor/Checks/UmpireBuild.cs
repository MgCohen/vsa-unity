using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Umpire.Unity.Editor.Checks {
    // The Unity trigger of the engine job "jobs build", in place of the MSBuild target of a .NET build. After each
    // script compile and its domain reload, it runs the engine with the .NET runtime of the Editor, for each block.
    // The job writes the architecture files to State/ and checks the model. If an architecture file changed, the
    // analyzers must see the new one, so the trigger starts one more compile.
    [InitializeOnLoad]
    internal static class UmpireBuild {
        const string Pending = "Umpire.Build.Pending";
        const string Started = "Umpire.Build.Started";
        const string Tag = "[Umpire] ";

        static UmpireBuild() {
            // A domain reload also occurs at the start of Play Mode. Only a compile sets the flag, so the job runs
            // only after a compile. The compile that adds this class happens before it can listen, so the job also
            // runs one time when the Editor session starts.
            if (!SessionState.GetBool(Started, false)) {
                SessionState.SetBool(Started, true);
                SessionState.SetBool(Pending, true);
            }
            CompilationPipeline.compilationFinished += _ => SessionState.SetBool(Pending, true);
            AssemblyReloadEvents.afterAssemblyReload += () => {
                if (SessionState.GetBool(Pending, false)) {
                    SessionState.EraseBool(Pending);
                    Run();
                }
            };
        }

        [MenuItem("Tools/Umpire/Check the model")]
        static void RunFromMenu() => Run();

        static async void Run() {
            var project = Path.GetDirectoryName(Application.dataPath);
            var engine = EngineFile();
            var blocks = EngineCall.Blocks(project);
            if (blocks.Count == 0 || !File.Exists(engine)) {
                return;
            }
            var dotnet = Path.Combine(EditorApplication.applicationContentsPath, "NetCoreRuntime",
                Application.platform == RuntimePlatform.WindowsEditor ? "dotnet.exe" : "dotnet");
            var bin = Path.Combine(project, "Library", "ScriptAssemblies");
            var changed = false;
            foreach (var block in blocks) {
                var state = Path.Combine(EngineCall.StateFolder(block), "Architectures");
                var before = Hashes(state);
                var arguments = EngineCall.Arguments(engine, block, bin, References());
                var result = await Task.Run(() => Start(dotnet, arguments, project));
                Report(block, result.Output, result.ExitCode);
                changed |= !before.SequenceEqual(Hashes(state));
            }
            if (changed) {
                CompilationPipeline.RequestScriptCompilation();
            }
        }

        static (string Output, int ExitCode) Start(string dotnet, string arguments, string folder) {
            var start = new ProcessStartInfo(dotnet, arguments) {
                WorkingDirectory = folder,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            try {
                using (var process = Process.Start(start)) {
                    var error = process.StandardError.ReadToEndAsync();
                    var output = process.StandardOutput.ReadToEnd() + error.Result;
                    process.WaitForExit();
                    return (output, process.ExitCode);
                }
            } catch (Exception e) {
                return ($"{Tag}The engine did not start: {e.Message}", -1);
            }
        }

        static void Report(string block, string output, int exitCode) {
            foreach (var line in output.Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0)) {
                Debug.unityLogger.Log(EngineCall.Severity(line), Tag + line);
            }
            if (exitCode != 0) {
                Debug.LogError($"{Tag}The check of {block} ended with exit code {exitCode}.");
            }
        }

        // The engine of the package: Editor/Engine~/umpire-engine.dll. Unity does not import a folder that ends
        // with ~, so it does not load the engine DLLs.
        static string EngineFile() {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UmpireBuild).Assembly);
            return package == null ? "" : Path.Combine(package.resolvedPath, "Editor", "Engine~", "umpire-engine.dll");
        }

        // The engine loads the app classes, so it needs the Unity DLLs and the Umpire DLLs of the package.
        static IEnumerable<string> References() {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UmpireBuild).Assembly);
            yield return Path.Combine(EditorApplication.applicationContentsPath, "Managed", "UnityEngine");
            if (package != null) {
                yield return Path.Combine(package.resolvedPath, "Runtime", "Plugins");
                yield return Path.Combine(package.resolvedPath, "Editor", "Plugins");
            }
        }

        static List<string> Hashes(string folder) {
            if (!Directory.Exists(folder)) {
                return new List<string>();
            }
            using (var sha = SHA256.Create()) {
                return Directory.GetFiles(folder, "*.architecture.json").OrderBy(file => file, StringComparer.Ordinal)
                    .Select(file => Path.GetFileName(file) + ":" + Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file))))
                    .ToList();
            }
        }
    }
}
