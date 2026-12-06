using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UiJson.Editor
{
    /// <summary>Reads the layer files in Assets/UISpike/Json and builds Unity assets from them:
    /// primitives.json + themes/&lt;t&gt;.json → theme set, styles/&lt;s&gt;.json → style set,
    /// components/&lt;c&gt;.json → prefab, screen.json → scene.
    /// Each name maps to a Unity type or asset. A name with no match gives a warning or an error.</summary>
    public static class UiJsonImporter
    {
        public const string JsonDir = "Assets/UISpike/Json";
        public const string BuiltDir = "Assets/UISpike/Built";
        public const string DefaultTheme = "default";
        const string Tag = "[UiJson]";

        public sealed class Result
        {
            public List<string> built = new List<string>();
            public List<string> warnings = new List<string>();
        }

        [MenuItem("Tools/UI JSON/Build all")]
        public static void BuildMenu() => BuildAll();

        public static Result BuildAll()
        {
            var result = new Result();
            Directory.CreateDirectory(BuiltDir);
            var screen = $"{JsonDir}/screen.json";
            var themeName = File.Exists(screen) ? (string)JObject.Parse(File.ReadAllText(screen))["theme"] ?? DefaultTheme : DefaultTheme;
            foreach (var file in Directory.GetFiles($"{JsonDir}/themes", "*.json").OrderBy(x => x))
                result.built.Add(AssetDatabase.GetAssetPath(BuildTheme(Path.GetFileNameWithoutExtension(file))));
            var theme = AssetDatabase.LoadAssetAtPath<UiTokenSet>(ThemeAsset(themeName))
                ?? throw new UiJsonException($"screen: no theme \"{themeName}\" in {JsonDir}/themes");
            foreach (var path in Directory.GetFiles($"{JsonDir}/components", "*.json").OrderBy(x => x))
                result.built.Add(BuildComponent(path.Replace('\\', '/'), theme, result.warnings));
            if (File.Exists(screen)) result.built.Add(BuildScreen(screen, theme, result.warnings));
            AssetDatabase.SaveAssets();
            return result;
        }

        static void Warn(List<string> warnings, string text)
        {
            warnings.Add(text);
            Debug.LogWarning($"{Tag} {text}");
        }

        // ---------- theme: primitives + one theme ----------
        public static string ThemeAsset(string theme) => $"{BuiltDir}/theme-{theme}.asset";
        public static string StyleAsset(string style) => $"{BuiltDir}/style-{style}.asset";

        public static UiTokenSet BuildTheme(string theme)
        {
            var themePath = $"{JsonDir}/themes/{theme}.json";
            if (!File.Exists(themePath)) throw new UiJsonException($"No theme file {themePath}");
            var set = ScriptableObject.CreateInstance<UiTokenSet>();
            set.source = $"primitives.json + themes/{theme}.json";
            set.tokens = ReadThemeTokens(theme);
            foreach (var t in set.tokens) set.Final(t.path); // a missing target or a loop stops the build here
            return Save(set, ThemeAsset(theme));
        }

        public static List<UiToken> ReadThemeTokens(string theme) =>
            ReadTokens(JObject.Parse(File.ReadAllText($"{JsonDir}/primitives.json")))
                .Concat(ReadTokens(JObject.Parse(File.ReadAllText($"{JsonDir}/themes/{theme}.json")))).ToList();

        /// <summary>DTCG groups → tokens "group.name". A font family list becomes "A, B".</summary>
        public static List<UiToken> ReadTokens(JObject root)
        {
            var list = new List<UiToken>();
            foreach (var group in root.Properties())
            foreach (var item in ((JObject)group.Value).Properties())
                list.Add(new UiToken { path = $"{group.Name}.{item.Name}", type = (string)item.Value["$type"], value = Text(item.Value["$value"]) });
            return list;
        }

        static string Text(JToken v) =>
            v is JArray arr ? string.Join(", ", arr.Select(x => (string)x))
            : v.Type == JTokenType.Float || v.Type == JTokenType.Integer ? Convert.ToString(((JValue)v).Value, CultureInfo.InvariantCulture)
            : (string)v;

        // An existing asset keeps its GUID, so the prefabs that refer to it stay correct.
        static UiTokenSet Save(UiTokenSet set, string assetPath)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UiTokenSet>(assetPath);
            if (asset == null) { AssetDatabase.CreateAsset(set, assetPath); asset = set; }
            else { EditorUtility.CopySerialized(set, asset); UnityEngine.Object.DestroyImmediate(set); EditorUtility.SetDirty(asset); }
            asset.Rebuild();
            return asset;
        }

        // ---------- component + its style ----------
        public static string BuildComponent(string componentPath, UiTokenSet theme, List<string> warnings)
        {
            var json = JObject.Parse(File.ReadAllText(componentPath));
            var name = (string)json["component"];
            if ((string)json["extends"] != "html:button")
                throw new UiJsonException($"{name}: extends \"{json["extends"]}\" has no Unity match. Known: html:button.");

            var styleName = (string)json["style"];
            var stylePath = $"{JsonDir}/styles/{styleName}.json";
            if (!File.Exists(stylePath)) throw new UiJsonException($"{name}: no style file {stylePath}");
            var style = JObject.Parse(File.ReadAllText(stylePath));
            if ((string)style["for"] != name) Warn(warnings, $"{name}: style \"{styleName}\" is for \"{style["for"]}\".");

            var parts = new List<UiPart>();
            var rootGo = MakeNode(json["parts"], null, null, parts);
            rootGo.name = name;
            try { return BuildParts(name, (string)json["slot"], styleName, stylePath, style, rootGo, parts, theme, warnings); }
            catch { UnityEngine.Object.DestroyImmediate(rootGo); throw; }
        }

        // parts: "id" (a leaf) or { "id": [children] }
        static GameObject MakeNode(JToken node, Transform parent, string parentId, List<UiPart> parts)
        {
            var id = node is JObject o ? o.Properties().Single().Name : (string)node;
            var go = new GameObject(id, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            parts.Add(new UiPart { id = id, parent = parentId, rect = (RectTransform)go.transform });
            if (node is JObject obj)
                foreach (var child in (JArray)obj[id]) MakeNode(child, go.transform, id, parts);
            return go;
        }

        static string BuildParts(string name, string slot, string styleName, string stylePath, JObject style, GameObject rootGo,
            List<UiPart> parts, UiTokenSet theme, List<string> warnings)
        {
            // the style set: local tokens, then the theme
            var set = ScriptableObject.CreateInstance<UiTokenSet>();
            set.source = $"styles/{styleName}.json";
            set.fallback = theme;
            set.tokens = ((JObject)style["tokens"]).Properties().Select(p => new UiToken { path = p.Name, value = Text(p.Value) }).ToList();
            foreach (var t in set.tokens) set.Final(t.path);

            // patches: part → state key → properties
            var patches = new List<UiPatch>();
            var behaviors = new List<(string part, string state, string[] not, string value)>();
            var boxParts = new HashSet<string>();
            int order = 0;
            foreach (var partProp in ((JObject)style["parts"]).Properties())
            {
                var partId = partProp.Name;
                if (parts.All(x => x.id != partId))
                    throw new UiJsonException($"{name}: style \"{styleName}\" has the unknown part \"{partId}\" ({stylePath})");
                foreach (var keyProp in ((JObject)partProp.Value).Properties())
                {
                    var words = keyProp.Name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    var states = words.Where(w => !w.StartsWith("!")).ToArray();
                    if (states.Length > 1) throw new UiJsonException($"{name}: state key \"{keyProp.Name}\" has more than one state ({stylePath})");
                    var patch = new UiPatch
                    {
                        part = partId,
                        state = states.FirstOrDefault(),
                        not = words.Where(w => w.StartsWith("!")).Select(w => w.Substring(1)).ToArray(),
                        rank = words.Length,
                        order = order++,
                    };
                    foreach (var prop in ((JObject)keyProp.Value).Properties())
                    {
                        var value = Text(prop.Value);
                        if (prop.Name == "behavior") { behaviors.Add((partId, patch.state, patch.not, value)); continue; }
                        foreach (var (longName, longValue) in Expand(prop.Name, value))
                        {
                            if (!UiProperties.Known.TryGetValue(longName, out var group))
                            {
                                Warn(warnings, $"{name}: style property \"{longName}\" has no Unity applier. Patch skipped for it. ({stylePath})");
                                continue;
                            }
                            if (group == UiProperties.Box) boxParts.Add(partId);
                            set.Resolve(longValue); // a missing token stops the build with its path
                            patch.set.Add(new UiProp { name = longName, value = longValue });
                        }
                    }
                    patches.Add(patch);
                }
            }

            // graphics: a box for each part with box properties, a text for the slot part
            foreach (var part in parts)
            {
                if (boxParts.Contains(part.id)) part.rect.gameObject.AddComponent<UiBox>();
                if (part.id == slot)
                {
                    var t = part.rect.gameObject.AddComponent<TextMeshProUGUI>();
                    t.text = "Label";
                    t.raycastTarget = false;
                }
            }

            // behaviors
            var known = TypeCache.GetTypesWithAttribute<UiBehaviorAttribute>()
                .ToDictionary(t => ((UiBehaviorAttribute)Attribute.GetCustomAttribute(t, typeof(UiBehaviorAttribute))).Name);
            foreach (var b in behaviors)
            {
                var w = Split(b.value, ' ');   // "press {press-duration} ease-out"
                if (!known.TryGetValue(w[0], out var type))
                {
                    Warn(warnings, $"{name}: behavior \"{w[0]}\" has no Unity match. Known: {string.Join(", ", known.Keys.OrderBy(x => x))}. ({stylePath})");
                    continue;
                }
                var c = (UiBehaviour)rootGo.AddComponent(type);
                c.part = b.part;
                c.state = b.state;
                c.not = b.not;
                c.duration = w.Count > 1 ? w[1] : "0s";
                c.easing = w.Count > 2 ? w[2] : "ease";
                set.Resolve(c.duration);
            }

            // all references resolve: now the style set can replace the saved one
            set = Save(set, StyleAsset(styleName));

            var button = rootGo.AddComponent<UiStyledButton>();
            button.component = name;
            button.tokens = set;
            button.parts = parts;
            button.patches = patches;
            button.transition = Selectable.Transition.None;
            button.font = FindFont(name, patches, set, warnings);
            button.targetGraphic = parts.Select(x => x.rect.GetComponent<UiBox>()).FirstOrDefault(x => x != null);
            button.Restyle();

            var path = $"{BuiltDir}/{name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(rootGo, path);
            UnityEngine.Object.DestroyImmediate(rootGo);
            Debug.Log($"{Tag} {name}: built {path} ({warnings.Count(w => w.StartsWith(name + ":"))} warnings)");
            return path;
        }

        /// <summary>Style shorthands → the longhand properties of UiProperties.Known.
        /// inset "t r b l" ("auto" = no value), align "x [y]", inset-shadow "x y [blur [spread]] color, ..." → "x|y|blur|spread|color;...".</summary>
        public static IEnumerable<(string, string)> Expand(string name, string value)
        {
            switch (name)
            {
                case "inset":
                    var v = Split(value, ' ');
                    var sides = new[] { "top", "right", "bottom", "left" };
                    for (int i = 0; i < 4; i++) if (v[i] != "auto") yield return ($"inset-{sides[i]}", v[i]);
                    break;
                case "align":
                    var a = Split(value, ' ');
                    yield return ("align-x", a[0]);
                    yield return ("align-y", a.Count > 1 ? a[1] : a[0]);
                    break;
                case "inset-shadow":
                    if (value == "none") { yield return (name, "none"); break; }
                    var shadows = Split(value, ',').Select(one =>
                    {
                        var w = Split(one, ' ');
                        var color = w[w.Count - 1];
                        string At(int i) => i < w.Count - 1 ? w[i] : "0";
                        return $"{At(0)}|{At(1)}|{At(2)}|{At(3)}|{color}";
                    });
                    yield return (name, string.Join(";", shadows));
                    break;
                default:
                    yield return (name, value);
                    break;
            }
        }

        /// <summary>Splits a text at a separator that is not inside parentheses.</summary>
        public static List<string> Split(string text, char separator)
        {
            var parts = new List<string>();
            var sb = new StringBuilder();
            int depth = 0;
            foreach (var ch in text)
            {
                if (ch == '(') depth++;
                if (ch == ')') depth--;
                if (ch == separator && depth == 0) { parts.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            parts.Add(sb.ToString());
            return parts.Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }

        // font-family + font-weight → a TMP font asset named "<family>-<weight name> SDF"
        static TMP_FontAsset FindFont(string name, List<UiPatch> patches, UiTokenSet tokens, List<string> warnings)
        {
            string Prop(string key) => patches.Where(p => p.part == "root" && string.IsNullOrEmpty(p.state))
                .SelectMany(p => p.set).LastOrDefault(x => x.name == key)?.value;
            var family = Prop("font-family"); var weight = Prop("font-weight");
            if (family == null) return null;
            family = tokens.Resolve(family);
            var w = weight == null ? 400 : (int)UiValue.Number(tokens.Resolve(weight));
            var weightName = new Dictionary<int, string> { { 400, "Regular" }, { 500, "Medium" }, { 600, "SemiBold" }, { 700, "Bold" } }
                .TryGetValue(w, out var n) ? n : "Regular";
            var wanted = $"{family}-{weightName} SDF";
            var guid = AssetDatabase.FindAssets($"t:TMP_FontAsset {wanted}").FirstOrDefault();
            var font = guid == null ? null : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (font == null) Warn(warnings, $"{name}: font \"{wanted}\" has no TMP font asset. The text uses the TMP default.");
            return font;
        }

        // ---------- screen ----------
        public const string ScreenScene = BuiltDir + "/UiJsonScreen.unity";

        public static string BuildScreen(string jsonPath, UiTokenSet tokens, List<string> warnings)
        {
            var json = JObject.Parse(File.ReadAllText(jsonPath));
            var size = (JArray)json["size"];
            // NewScene unloads the assets that no open scene refers to. A theme set made in this build is one of them.
            var tokensPath = AssetDatabase.GetAssetPath(tokens);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!string.IsNullOrEmpty(tokensPath)) tokens = AssetDatabase.LoadAssetAtPath<UiTokenSet>(tokensPath);

            var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2((int)size[0], (int)size[1]);
            scaler.matchWidthOrHeight = 0.5f;

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            bg.SetParent(canvasGo.transform, false);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
            var bgValue = (string)json["background"];
            var img = bg.GetComponent<Image>();
            img.raycastTarget = false;
            if (bgValue != null && bgValue.StartsWith("radial-gradient", StringComparison.Ordinal))
            {
                Warn(warnings, $"screen: background \"radial-gradient\" has no Unity applier. It uses the image Assets/UISpike/Art/bg.png.");
                img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UISpike/Art/bg.png");
            }
            else if (bgValue != null) img.color = UiValue.Color(tokens.Resolve(bgValue));

            foreach (JObject node in json["nodes"])
            {
                var comp = (string)node["component"];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{BuiltDir}/{comp}.prefab");
                if (prefab == null) throw new UiJsonException($"screen: node \"{node["id"]}\" uses the unknown component \"{comp}\"");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvasGo.transform);
                go.name = (string)node["id"];
                var rt = (RectTransform)go.transform;
                var anchor = ((string)node["anchor"]).Split('-');   // "bottom-right"
                var a = new Vector2(anchor[1] == "right" ? 1 : 0, anchor[0] == "bottom" ? 0 : 1);
                rt.anchorMin = rt.anchorMax = rt.pivot = a;
                float Inset(string side) => node[$"inset-{side}"] == null ? 0f : UiValue.Number(tokens.Resolve((string)node[$"inset-{side}"]));
                rt.anchoredPosition = new Vector2(a.x == 1 ? -Inset("right") : Inset("left"), a.y == 0 ? Inset("bottom") : -Inset("top"));
                var text = go.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null && node["text"] != null) text.text = (string)node["text"];
            }

            EditorSceneManager.SaveScene(scene, ScreenScene);
            return ScreenScene;
        }
    }
}
