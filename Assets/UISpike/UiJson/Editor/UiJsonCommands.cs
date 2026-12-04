using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Unity.Pipeline;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UiJson.Editor
{
    /// <summary>CLI commands of the spike: "uijson build" and "uijson capture".</summary>
    static class UiJsonCommands
    {
        const string Group = "uijson";
        const string CaptureDir = "Design/ui-json/captures";

        public static readonly (string name, string[] states)[] States =
        {
            ("normal", new string[0]), ("hover", new[] { "hover" }), ("active", new[] { "active" }),
            ("focus-visible", new[] { "focus-visible" }), ("disabled", new[] { "disabled" }),
            ("active+focus-visible", new[] { "active", "focus-visible" }),
        };

        [CliGroupCommand(Group, "Build the token set, the component prefabs and the screen from Assets/UISpike/Json")]
        internal static ExitCode Build(CommandContext cmd)
        {
            var r = UiJsonImporter.BuildAll();
            cmd.Result.WriteRecord(new { built = r.built, warnings = r.warnings });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Render the screen and each button state to PNG, and compare with the HTML captures")]
        internal static ExitCode Capture(CommandContext cmd,
            [CliArg("theme", "The theme of the button. Not default: files get the suffix -<theme>")] string theme = UiJsonImporter.DefaultTheme)
        {
            var report = CaptureAll(theme);
            cmd.Result.WriteRecord(report);
            return ExitCode.Success;
        }

        public static Dictionary<string, object> CaptureAll(string theme = UiJsonImporter.DefaultTheme)
        {
            var suffix = theme == UiJsonImporter.DefaultTheme ? "" : "-" + theme;
            EditorSceneManager.OpenScene(UiJsonImporter.ScreenScene, OpenSceneMode.Single);
            var cam = Camera.main;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            var canvas = Object.FindAnyObjectByType<Canvas>();
            canvas.enabled = false; canvas.enabled = true;
            var button = Object.FindAnyObjectByType<UiStyledButton>();
            if (suffix != "")
            {
                var set = AssetDatabase.LoadAssetAtPath<UiTokenSet>(UiJsonImporter.ThemeAsset(theme))
                    ?? throw new UiJsonException($"No built theme {theme}. Run \"uijson build\" first.");
                button.SetTheme(set);
            }
            Directory.CreateDirectory($"{CaptureDir}/unity{suffix}");

            var full = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
            void Render()
            {
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                full.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                full.Apply();
                RenderTexture.active = null;
            }

            // the button box in screen pixels, top-left origin (as in the browser)
            int[] Box(RectTransform r)
            {
                var c = new Vector3[4];
                r.GetWorldCorners(c);
                var a = cam.WorldToScreenPoint(c[0]); var b = cam.WorldToScreenPoint(c[2]);
                return new[] { Mathf.RoundToInt(a.x), Mathf.RoundToInt(1080 - b.y), Mathf.RoundToInt(b.x - a.x), Mathf.RoundToInt(b.y - a.y) };
            }

            var report = new Dictionary<string, object>();
            var states = new Dictionary<string, object>();
            var rows = new List<(Texture2D html, Texture2D unity)>();
            button.Force(new string[0]);
            Render();
            File.WriteAllBytes($"{CaptureDir}/unity{suffix}/screen.png", full.EncodeToPNG());
            var box = Box((RectTransform)button.transform);
            report["buttonBox"] = box;
            report["screen"] = Compare($"{CaptureDir}/html{suffix}/screen.png", full);

            foreach (var (name, list) in States)
            {
                button.Force(list);
                Render();
                var crop = new Texture2D(box[2], box[3], TextureFormat.RGBA32, false);
                crop.SetPixels(full.GetPixels(box[0], 1080 - box[1] - box[3], box[2], box[3]));
                crop.Apply();
                File.WriteAllBytes($"{CaptureDir}/unity{suffix}/button-{name}.png", crop.EncodeToPNG());
                var face = button.parts.First(p => p.id == "face").rect;
                var fb = Box(face);
                states[name] = new Dictionary<string, object>
                {
                    ["faceBox"] = new[] { fb[0] - box[0], fb[1] - box[1], fb[2], fb[3] },
                    ["compare"] = Compare($"{CaptureDir}/html{suffix}/button-{name}.png", crop),
                };
                var html = new Texture2D(2, 2);
                html.LoadImage(File.ReadAllBytes($"{CaptureDir}/html{suffix}/button-{name}.png"));
                rows.Add((html, crop));
            }
            button.Force(null);
            report["states"] = states;
            File.WriteAllBytes($"{CaptureDir}/compare-states{suffix}.png", Sheet(rows).EncodeToPNG());
            File.WriteAllText($"{CaptureDir}/compare{suffix}.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            EditorSceneManager.OpenScene(UiJsonImporter.ScreenScene, OpenSceneMode.Single); // drop the forced state
            return report;
        }

        /// <summary>Mean and max color difference (0 to 255, RGB) and the share of pixels with a difference above 24.</summary>
        static Dictionary<string, object> Compare(string htmlPath, Texture2D unity)
        {
            var html = new Texture2D(2, 2);
            html.LoadImage(File.ReadAllBytes(htmlPath));
            if (html.width != unity.width || html.height != unity.height)
                return new Dictionary<string, object> { ["error"] = $"size {html.width}x{html.height} != {unity.width}x{unity.height}" };
            var a = html.GetPixels32(); var b = unity.GetPixels32();
            double sum = 0; int max = 0, over = 0;
            for (int i = 0; i < a.Length; i++)
            {
                int d = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b));
                sum += (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b)) / 3.0;
                if (d > max) max = d;
                if (d > 24) over++;
            }
            return new Dictionary<string, object>
            {
                ["mean"] = System.Math.Round(sum / a.Length, 2), ["max"] = max,
                ["over24"] = System.Math.Round(100.0 * over / a.Length, 2),
            };
        }

        // One row for each state: HTML, Unity, difference x4.
        static Texture2D Sheet(List<(Texture2D html, Texture2D unity)> rows)
        {
            int w = rows[0].html.width, h = rows[0].html.height, gap = 8;
            var sheet = new Texture2D(w * 3 + gap * 4, (h + gap) * rows.Count + gap, TextureFormat.RGBA32, false);
            var fill = Enumerable.Repeat(new Color32(32, 32, 32, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(fill);
            for (int r = 0; r < rows.Count; r++)
            {
                int y = sheet.height - (r + 1) * (h + gap);
                var a = rows[r].html.GetPixels32(); var b = rows[r].unity.GetPixels32();
                var d = new Color32[a.Length];
                for (int i = 0; i < a.Length; i++)
                    d[i] = new Color32((byte)Mathf.Min(255, Mathf.Abs(a[i].r - b[i].r) * 4), (byte)Mathf.Min(255, Mathf.Abs(a[i].g - b[i].g) * 4), (byte)Mathf.Min(255, Mathf.Abs(a[i].b - b[i].b) * 4), 255);
                sheet.SetPixels32(gap, y, w, h, a);
                sheet.SetPixels32(gap * 2 + w, y, w, h, b);
                sheet.SetPixels32(gap * 3 + w * 2, y, w, h, d);
            }
            sheet.Apply();
            return sheet;
        }
    }
}
