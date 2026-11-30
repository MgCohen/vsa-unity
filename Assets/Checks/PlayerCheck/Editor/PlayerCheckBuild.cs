using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the player of the player check. player-check.ps1 calls Build with -executeMethod PlayerCheckBuild.Build.
// The scene of the check is Basic.unity with the check object and a settings asset: copies that git ignores.
public static class PlayerCheckBuild {
    const string BasicScene = "Assets/Samples/Basic/Basic.unity";
    const string Scene = "Assets/Checks/PlayerCheck/PlayerCheck.unity";
    const string SettingsAsset = "Assets/Checks/PlayerCheck/CheckProbeSettings.asset";

    public static void Build() {
        var output = Argument("-checkOutput") ?? Path.GetFullPath("PlayerCheck/Player");
        var useBackend = Enum.Parse<ScriptingImplementation>(Argument("-checkBackend") ?? "IL2CPP");
        var useStripping = Enum.Parse<ManagedStrippingLevel>(Argument("-checkStripping") ?? "Minimal");
        MakeSceneFromBasicSample();
        var target = NamedBuildTarget.Standalone;
        var backend = PlayerSettings.GetScriptingBackend(target);
        var stripping = PlayerSettings.GetManagedStrippingLevel(target);
        BuildReport report;
        try {
            PlayerSettings.SetScriptingBackend(target, useBackend);
            PlayerSettings.SetManagedStrippingLevel(target, useStripping);
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { Scene },
                locationPathName = Path.Combine(output, "PlayerCheck.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
        } finally {
            PlayerSettings.SetScriptingBackend(target, backend);
            PlayerSettings.SetManagedStrippingLevel(target, stripping);
            AssetDatabase.SaveAssets();
        }
        var summary = report.summary;
        Debug.Log($"CHECK build {summary.result} backend={useBackend} stripping={useStripping} "
            + $"errors={summary.totalErrors}");
        EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    static void MakeSceneFromBasicSample() {
        var scene = EditorSceneManager.OpenScene(BasicScene, OpenSceneMode.Single);
        var shell = UnityEngine.Object.FindFirstObjectByType<Basic.BasicShell>();
        shell.Arguments = new[] { "--Probe:Order=inspector" };
        AssetDatabase.DeleteAsset(SettingsAsset);
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<Checks.CheckProbeSettingsAsset>(), SettingsAsset);
        shell.SettingsAssets.Add(AssetDatabase.LoadAssetAtPath<Checks.CheckProbeSettingsAsset>(SettingsAsset));
        new GameObject("PlayerCheck").AddComponent<Checks.PlayerCheck>();
        EditorSceneManager.SaveScene(scene, Scene, true);
    }

    static string Argument(string name) {
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }
}
