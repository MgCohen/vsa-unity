using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DsBasic.Editor
{
    /// <summary>Builds Unity assets from the ds-basic layer files in Assets/DsBasic/Json:
    /// token sets (primitives, one for each theme), the style set, one prefab for each component, and the gallery scene.</summary>
    public static class DsBasicImporter
    {
        public const string JsonDir = "Assets/DsBasic/Json";
        public const string BuiltDir = "Assets/DsBasic/Built";
        public const string GalleryScene = BuiltDir + "/DsGallery.unity";
        public const string DefaultTheme = "light";
        public const float FrameWidth = 360; // the .frame width of the sample page: the parent of a title bar
        const string Tag = "[DsBasic]";

        public static string TokensAsset(string name) => $"{BuiltDir}/{name}.asset";
        public static string ThemeAsset(string theme) => TokensAsset("theme-" + theme);
        public static string StylesAsset => $"{BuiltDir}/styles.asset";
        public static string PrefabPath(string component) => $"{BuiltDir}/{component}.prefab";
        public static IEnumerable<string> Themes => Directory.GetFiles($"{JsonDir}/themes", "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(t => t != DefaultTheme);

        public static (List<string> built, List<string> warnings) BuildAll()
        {
            var built = new List<string>(); var warnings = new List<string>();
            Directory.CreateDirectory(BuiltDir);
            var prim = BuildTokens("primitives", "primitives.json", null);
            built.Add(TokensAsset("primitives"));
            var themes = new List<DsTokens>();
            foreach (var t in Themes)
            {
                themes.Add(BuildTokens("theme-" + t, $"themes/{t}.json", prim));
                built.Add(ThemeAsset(t));
            }
            var styles = BuildStyles();
            foreach (var t in themes) Validate(styles, t); // a missing token in one theme stops the build here
            built.Add(StylesAsset);
            foreach (var path in Directory.GetFiles($"{JsonDir}/components", "*.json").OrderBy(p => p))
                built.Add(BuildComponent(path, styles, themes[0], warnings));
            AssetDatabase.SaveAssets();
            built.Add(BuildGallery(themes.Select(t => AssetDatabase.GetAssetPath(t)).ToList()));
            AssetDatabase.SaveAssets();
            return (built, warnings);
        }

        static void Warn(List<string> warnings, string text)
        {
            warnings.Add(text);
            Debug.LogWarning($"{Tag} {text}");
        }

        static JObject Read(string file) => JObject.Parse(File.ReadAllText($"{JsonDir}/{file}"));

        // ---------- layers 1 and 2: token sets ----------
        /// <summary>{"prim": {"gray-0": "#fff"}} → entry "prim.gray-0". The "theme" name field is not a token.</summary>
        public static DsTokens BuildTokens(string name, string file, DsTokens fallback)
        {
            var set = ScriptableObject.CreateInstance<DsTokens>();
            set.source = file;
            set.fallback = fallback;
            foreach (var group in Read(file).Properties().Where(p => p.Value is JObject))
            foreach (var item in ((JObject)group.Value).Properties())
                set.entries.Add(new DsTokens.Entry { name = $"{group.Name}.{item.Name}", value = (string)item.Value });
            foreach (var e in set.entries) set.Resolve(e.value); // a missing target or a loop stops the build here
            return Save(set, TokensAsset(name));
        }

        // ---------- layer 3: styles ----------
        public static DsStyles BuildStyles()
        {
            var json = Read("styles.json");
            var set = ScriptableObject.CreateInstance<DsStyles>();
            set.source = "styles.json";
            foreach (var t in ((JObject)json["type"]).Properties())
                set.types.Add(new DsStyles.TypeStyle { name = t.Name, fields = Fields((JObject)t.Value) });
            foreach (var s in ((JObject)json["surface"]).Properties())
            {
                var surface = new DsStyles.Surface { name = s.Name };
                int order = 0;
                foreach (var key in ((JObject)s.Value).Properties())
                    surface.patches.Add(new DsStyles.Patch { key = key.Name, rank = DsStyles.RankOf(key.Name), order = order++, fields = Fields((JObject)key.Value) });
                set.surfaces.Add(surface);
            }
            return Save(set, StylesAsset);
        }

        static List<DsField> Fields(JObject o) => o.Properties().Select(p => new DsField(p.Name, (string)p.Value)).ToList();

        /// <summary>Each style value must resolve in the theme.</summary>
        public static void Validate(DsStyles styles, DsTokens theme)
        {
            foreach (var t in styles.types) foreach (var f in t.fields) Check($"type {t.name}.{f.name}", f.value);
            foreach (var s in styles.surfaces) foreach (var p in s.patches) foreach (var f in p.fields) Check($"surface {s.name} \"{p.key}\" {f.name}", f.value);
            void Check(string where, string value)
            {
                try { theme.Resolve(value); }
                catch (DsException e) { throw new DsException($"{where} = {value}: {e.Message}"); }
            }
        }

        // An existing asset keeps its GUID, so the prefabs that refer to it stay correct.
        static T Save<T>(T set, string path) where T : ScriptableObject
        {
            set.name = Path.GetFileNameWithoutExtension(path); // CopySerialized also copies the name
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) { AssetDatabase.CreateAsset(set, path); asset = set; }
            else { EditorUtility.CopySerialized(set, asset); UnityEngine.Object.DestroyImmediate(set); EditorUtility.SetDirty(asset); }
            (asset as DsTokens)?.Rebuild();
            return asset;
        }

        // ---------- layers 7 and 8: components ----------
        static readonly string[] NotFields = { "atoms", "in", "slot", "role" };

        public static string BuildComponent(string path, DsStyles styles, DsTokens theme, List<string> warnings)
        {
            var json = JObject.Parse(File.ReadAllText(path));
            var name = (string)json["component"];
            var go = new GameObject(name, typeof(RectTransform));
            try
            {
                var comp = go.AddComponent<DsComponent>();
                comp.component = name; comp.styles = styles; comp.theme = theme;
                foreach (var p in ((JObject)json["parts"]).Properties())
                {
                    var o = (JObject)p.Value;
                    var parent = (string)o["in"];
                    RectTransform rect;
                    if (parent == null) rect = (RectTransform)go.transform;
                    else
                    {
                        rect = new GameObject(p.Name, typeof(RectTransform)).GetComponent<RectTransform>();
                        rect.SetParent(comp.Find(parent).rect, false);
                    }
                    var atoms = ((string)o["atoms"] ?? "").Split(' ');
                    foreach (var atom in atoms)
                    {
                        switch (atom)
                        {
                            case "box": rect.gameObject.AddComponent<DsBox>().raycastTarget = true; break;
                            case "stack": rect.gameObject.AddComponent<DsStack>(); break;
                            case "text":
                                var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
                                tmp.raycastTarget = false;
                                tmp.font = FindFont(styles, (string)o["type"], theme, name, warnings) ?? tmp.font;
                                tmp.text = (string)o["slot"] ?? p.Name;
                                rect.gameObject.AddComponent<DsText>();
                                break;
                            default: throw new DsException($"{name}.{p.Name}: no atom \"{atom}\"");
                        }
                    }
                    comp.parts.Add(new DsComponent.Part
                    {
                        id = p.Name, parent = parent, rect = rect,
                        fields = o.Properties().Where(x => !NotFields.Contains(x.Name)).Select(x => new DsField(x.Name, (string)x.Value)).ToList(),
                    });
                    if ((string)o["role"] == "button") go.AddComponent<DsButton>();
                }
                foreach (var axis in ((JObject)json["variants"]).Properties())
                foreach (var value in ((JObject)axis.Value).Properties())
                    comp.variantValues.Add(new DsComponent.VariantValue
                    {
                        axis = axis.Name, value = value.Name,
                        patches = ((JObject)value.Value).Properties().Select(x => new DsComponent.PartPatch { part = x.Name, fields = Fields((JObject)x.Value) }).ToList(),
                    });
                comp.Apply();
                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(name));
                return PrefabPath(name);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>The TMP font for a type style: "Family-Weight SDF", for example "Inter-SemiBold SDF".</summary>
        static TMP_FontAsset FindFont(DsStyles styles, string type, DsTokens theme, string component, List<string> warnings)
        {
            if (type == null) return null;
            var t = styles.Type(type);
            var family = theme.Resolve(t["font"]).Split(',')[0].Trim().Trim('"', '\'');
            var weight = (int)DsValue.Number(theme.Resolve(t["weight"]));
            var names = new Dictionary<int, string> { { 400, "Regular" }, { 500, "Medium" }, { 600, "SemiBold" }, { 700, "Bold" } };
            var wanted = $"{family}-{(names.TryGetValue(weight, out var n) ? n : "Regular")} SDF";
            var guid = AssetDatabase.FindAssets($"t:TMP_FontAsset {wanted}").FirstOrDefault();
            var font = guid == null ? null : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (font == null) Warn(warnings, $"{component}: type {type} needs the font \"{wanted}\". No TMP font asset has this name. The text uses the TMP default.");
            return font;
        }

        // ---------- the gallery scene ----------
        /// <summary>The instances of the sample page in the same order: one row for each component, then a theme button.</summary>
        public static string BuildGallery(List<string> themePaths)
        {
            // NewScene unloads the assets that no open scene refers to: load the assets again after it.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var themes = themePaths.Select(AssetDatabase.LoadAssetAtPath<DsTokens>).ToList();

            var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.orthographic = true;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvasGo.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            var gallery = Stack("Gallery", canvasGo.transform, column: true);
            gallery.padding = new Vector4(24, 24, 24, 24);
            var rt = (RectTransform)gallery.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = Vector2.zero;

            var json = Read("gallery.json");
            var rows = new Dictionary<string, DsStack>();
            foreach (var inst in (JArray)json["instances"])
            {
                var component = (string)inst["component"];
                if (!rows.TryGetValue(component, out var row)) rows[component] = row = Stack("Row " + component, gallery.transform, column: false);
                var c = Instance(component, (string)inst["id"], row.transform);
                foreach (var v in ((JObject)inst["variant"]).Properties()) c.SetVariant(v.Name, (string)v.Value);
                foreach (var s in ((JObject)inst["slots"]).Properties()) c.SetSlot(s.Name, (string)s.Value);
            }

            var controls = Stack("Row controls", gallery.transform, column: false);
            var toggle = Instance("ds-button", "theme-switch", controls.transform);
            toggle.SetVariant("kind", "quiet");
            toggle.SetSlot("label", "Switch theme");
            var sw = canvasGo.AddComponent<DsThemeSwitch>();
            sw.themes = themes;
            UnityEventTools.AddPersistentListener(toggle.GetComponent<DsButton>().onClick, sw.Next);
            gallery.Layout();
            // The pages go under the gallery, 24 px apart.
            float y = gallery.Measure().y;
            foreach (var path in Directory.GetFiles($"{JsonDir}/pages", "*.json").OrderBy(p => p))
            {
                var page = BuildPage(path, canvasGo.transform, themes[0]);
                var pr = (RectTransform)page.transform;
                pr.anchoredPosition = new Vector2(24, -y);
                y += page.Measure().y;
            }
            sw.Set(0);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), GalleryScene);
            return GalleryScene;
        }

        /// <summary>A page: a tree of stacks and swatches. A node gets the fields of its classes, then its own fields.</summary>
        public static DsStack BuildPage(string path, Transform parent, DsTokens theme)
        {
            var json = JObject.Parse(File.ReadAllText(path));
            var classes = (JObject)json["classes"];
            RectTransform Node(JObject n, Transform under)
            {
                var f = new Dictionary<string, string>();
                foreach (var c in ((string)n["class"] ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    foreach (var p in ((JObject)classes[c]).Properties()) f[p.Name] = (string)p.Value;
                foreach (var p in n.Properties().Where(p => p.Value.Type == JTokenType.String)) f[p.Name] = (string)p.Value;
                string Get(string name, string fallback) => f.TryGetValue(name, out var v) ? theme.Resolve(v) : fallback;
                var go = new GameObject(f.TryGetValue("id", out var id) ? id : "page " + (string)json["page"], typeof(RectTransform));
                var rect = (RectTransform)go.transform;
                rect.SetParent(under, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                if (f["atoms"] == "stack") go.AddComponent<DsStack>().Configure(Get);
                if (f["atoms"] == "box")
                {
                    var box = go.AddComponent<DsBox>();
                    box.raycastTarget = false;
                    box.radius = DsValue.Number(Get("radius", "0"));
                    rect.sizeDelta = new Vector2(DsValue.Number(Get("width", "0")), DsValue.Number(Get("height", "0")));
                    var sw = go.AddComponent<DsSwatch>();
                    sw.fill = f["fill"];
                    sw.Apply(theme);
                }
                if (n["children"] is JArray kids) foreach (JObject k in kids) Node(k, rect);
                return rect;
            }
            var root = Node((JObject)json["root"], parent).GetComponent<DsStack>();
            root.Layout();
            return root;
        }

        static DsStack Stack(string name, Transform parent, bool column)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<DsStack>();
            s.column = column; s.gap = 24; s.align = "start"; s.width = "content"; s.height = "content";
            return s;
        }

        static DsComponent Instance(string component, string name, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(component)) ?? throw new DsException($"No prefab {PrefabPath(component)}");
            // A component with no width fills its container. As on the sample page, it gets a frame of FrameWidth.
            bool fills = string.IsNullOrEmpty(prefab.GetComponent<DsComponent>().Find("root").fields.FirstOrDefault(f => f.name == "width").value);
            if (fills)
            {
                var frame = new GameObject("frame " + name, typeof(RectTransform), typeof(DsFrame)).GetComponent<RectTransform>();
                frame.SetParent(parent, false);
                parent = frame;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = Vector2.zero;
            if (fills) rect.sizeDelta = new Vector2(FrameWidth, rect.sizeDelta.y);
            return go.GetComponent<DsComponent>();
        }
    }
}
