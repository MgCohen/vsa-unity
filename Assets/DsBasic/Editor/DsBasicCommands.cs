using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Unity.Pipeline;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DsBasic.Editor
{
    /// <summary>CLI commands: "dsbasic build" and "dsbasic capture".</summary>
    static class DsBasicCommands
    {
        const string Group = "dsbasic";
        const string CaptureDir = "Design/ds-basic/captures";
        const int W = 1280, H = 720;

        public static readonly (string name, string[] states)[] ButtonStates =
        {
            ("normal", new string[0]), ("hover", new[] { "hover" }), ("active", new[] { "active" }),
            ("focus-visible", new[] { "focus-visible" }), ("disabled", new[] { "disabled" }),
            ("active+focus-visible", new[] { "active", "focus-visible" }),
        };

        public static (string name, string[] states)[] StatesOf(DsComponent c) =>
            c.GetComponent<DsButton>() != null ? ButtonStates : new[] { ("normal", new string[0]) };

        [CliGroupCommand(Group, "Build the token sets, the styles, the component prefabs and the gallery from Assets/DsBasic/Json")]
        internal static ExitCode Build(CommandContext cmd)
        {
            var r = DsBasicImporter.BuildAll();
            cmd.Result.WriteRecord(new { built = r.built, warnings = r.warnings });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Render the gallery and each instance and state in each theme, and compare with the HTML captures")]
        internal static ExitCode Capture(CommandContext cmd)
        {
            cmd.Result.WriteRecord(CaptureAll());
            return ExitCode.Success;
        }

        public static Dictionary<string, object> CaptureAll()
        {
            EditorSceneManager.OpenScene(DsBasicImporter.GalleryScene, OpenSceneMode.Single);
            var cam = Camera.main;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            var sw = Object.FindAnyObjectByType<DsThemeSwitch>();
            var gallery = GameObject.Find("Gallery").GetComponent<DsStack>();
            var full = new Texture2D(W, H, TextureFormat.RGBA32, false);
            void Render()
            {
                gallery.Layout();
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                full.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                full.Apply();
                RenderTexture.active = null;
            }
            // the box in screen pixels, top-left origin (as in the browser)
            int[] Box(RectTransform r)
            {
                var c = new Vector3[4];
                r.GetWorldCorners(c);
                var a = cam.WorldToScreenPoint(c[0]); var b = cam.WorldToScreenPoint(c[2]);
                return new[] { Mathf.RoundToInt(a.x), Mathf.RoundToInt(H - b.y), Mathf.RoundToInt(b.x - a.x), Mathf.RoundToInt(b.y - a.y) };
            }

            var report = new Dictionary<string, object>();
            var instances = Object.FindObjectsByType<DsComponent>(FindObjectsSortMode.None).Where(c => c.name.Contains("#"))
                .OrderBy(c => int.Parse(c.name.Split('#')[1])).ToList();
            for (int ti = 0; ti < sw.themes.Count; ti++)
            {
                sw.Set(ti);
                var theme = sw.themes[ti].name.Replace("theme-", "");
                Directory.CreateDirectory($"{CaptureDir}/unity-{theme}");
                Render();
                File.WriteAllBytes($"{CaptureDir}/unity-{theme}/page.png", Crop(full, new[] { 0, 0, 900, 200 }).EncodeToPNG());
                var rows = new List<(string label, Texture2D html, Texture2D unity)>();
                var results = new Dictionary<string, object>();
                foreach (var c in instances)
                foreach (var (state, list) in StatesOf(c))
                {
                    c.SetStates(list);
                    Render();
                    var file = $"{c.name.Replace('#', '-')}-{state}.png";
                    var crop = Crop(full, Box((RectTransform)c.transform));
                    File.WriteAllBytes($"{CaptureDir}/unity-{theme}/{file}", crop.EncodeToPNG());
                    var html = new Texture2D(2, 2);
                    html.LoadImage(File.ReadAllBytes($"{CaptureDir}/html-{theme}/{file}"));
                    results[$"{c.name} {state}"] = Compare(html, crop);
                    rows.Add(($"{c.name} {state}", html, crop));
                    c.SetStates(null);
                }
                foreach (var page in Object.FindObjectsByType<DsStack>(FindObjectsSortMode.None).Where(p => p.name.StartsWith("page ")))
                {
                    var file = $"page-{page.name.Substring(5)}.png";
                    var crop = Crop(full, Box((RectTransform)page.transform));
                    File.WriteAllBytes($"{CaptureDir}/unity-{theme}/{file}", crop.EncodeToPNG());
                    var html = new Texture2D(2, 2);
                    html.LoadImage(File.ReadAllBytes($"{CaptureDir}/html-{theme}/{file}"));
                    results[page.name] = Compare(html, crop);
                    rows.Add((page.name, html, crop));
                }
                File.WriteAllBytes($"{CaptureDir}/compare-{theme}.png", Sheet(rows).EncodeToPNG());
                var means = results.Values.Cast<Dictionary<string, object>>().Select(r => (double)r["mean"]).ToList();
                report[theme] = new Dictionary<string, object> { ["meanMin"] = means.Min(), ["meanMax"] = means.Max(), ["items"] = results };
            }
            File.WriteAllText($"{CaptureDir}/compare.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            EditorSceneManager.OpenScene(DsBasicImporter.GalleryScene, OpenSceneMode.Single); // drop the changes
            return report.ToDictionary(k => k.Key, k => (object)((Dictionary<string, object>)k.Value).Where(x => x.Key != "items").ToDictionary(x => x.Key, x => x.Value));
        }

        static Texture2D Crop(Texture2D full, int[] box)
        {
            var crop = new Texture2D(box[2], box[3], TextureFormat.RGBA32, false);
            crop.SetPixels(full.GetPixels(box[0], full.height - box[1] - box[3], box[2], box[3]));
            crop.Apply();
            return crop;
        }

        /// <summary>Mean and max color difference (0 to 255, RGB) on the shared area, the share of pixels above 24, and the sizes.</summary>
        static Dictionary<string, object> Compare(Texture2D html, Texture2D unity)
        {
            int w = Mathf.Min(html.width, unity.width), h = Mathf.Min(html.height, unity.height);
            double sum = 0; int max = 0, over = 0;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // both images: row 0 is the bottom; align the tops
                Color32 a = html.GetPixel(x, html.height - h + y), b = unity.GetPixel(x, unity.height - h + y);
                int d = Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
                sum += (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / 3.0;
                if (d > max) max = d;
                if (d > 24) over++;
            }
            return new Dictionary<string, object>
            {
                ["mean"] = System.Math.Round(sum / (w * h), 2), ["max"] = max, ["over24"] = System.Math.Round(100.0 * over / (w * h), 2),
                ["html"] = $"{html.width}x{html.height}", ["unity"] = $"{unity.width}x{unity.height}",
            };
        }

        // One row for each instance and state: HTML, Unity, difference x4.
        static Texture2D Sheet(List<(string label, Texture2D html, Texture2D unity)> rows)
        {
            int w = rows.Max(r => Mathf.Max(r.html.width, r.unity.width)), gap = 8;
            int height = rows.Sum(r => Mathf.Max(r.html.height, r.unity.height) + gap) + gap;
            var sheet = new Texture2D(w * 3 + gap * 4, height, TextureFormat.RGBA32, false);
            sheet.SetPixels32(Enumerable.Repeat(new Color32(128, 128, 128, 255), sheet.width * sheet.height).ToArray());
            int top = gap;
            foreach (var (_, html, unity) in rows)
            {
                int rh = Mathf.Max(html.height, unity.height);
                int y = sheet.height - top - rh;
                sheet.SetPixels32(gap, y + rh - html.height, html.width, html.height, html.GetPixels32());
                sheet.SetPixels32(gap * 2 + w, y + rh - unity.height, unity.width, unity.height, unity.GetPixels32());
                int dw = Mathf.Min(html.width, unity.width), dh = Mathf.Min(html.height, unity.height);
                var d = new Color32[dw * dh];
                for (int yy = 0; yy < dh; yy++)
                for (int xx = 0; xx < dw; xx++)
                {
                    Color32 a = html.GetPixel(xx, html.height - dh + yy), b = unity.GetPixel(xx, unity.height - dh + yy);
                    d[yy * dw + xx] = new Color32((byte)Mathf.Min(255, Mathf.Abs(a.r - b.r) * 4), (byte)Mathf.Min(255, Mathf.Abs(a.g - b.g) * 4), (byte)Mathf.Min(255, Mathf.Abs(a.b - b.b) * 4), 255);
                }
                sheet.SetPixels32(gap * 3 + w * 2, y + rh - dh, dw, dh, d);
                top += rh + gap;
            }
            sheet.Apply();
            return sheet;
        }
    }
}
