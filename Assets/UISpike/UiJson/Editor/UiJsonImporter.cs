using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UiJson.Editor
{
    /// <summary>Reads the component JSON in Assets/UISpike/Json and builds Unity assets from it:
    /// tokens.json → UiTokenSet, *.manifest.json → prefab, screen.json → scene.
    /// Each name maps to a Unity type or asset. A name with no match gives a warning or an error.</summary>
    public static class UiJsonImporter
    {
        public const string JsonDir = "Assets/UISpike/Json";
        public const string BuiltDir = "Assets/UISpike/Built";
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
            var tokens = BuildTokens($"{JsonDir}/tokens.json", $"{BuiltDir}/tokens.asset");
            result.built.Add(AssetDatabase.GetAssetPath(tokens));
            foreach (var path in Directory.GetFiles(JsonDir, "*.manifest.json").OrderBy(x => x))
                result.built.Add(BuildComponent(path.Replace('\\', '/'), tokens, result.warnings));
            var screen = $"{JsonDir}/screen.json";
            if (File.Exists(screen)) result.built.Add(BuildScreen(screen, tokens, result.warnings));
            AssetDatabase.SaveAssets();
            return result;
        }

        static void Warn(List<string> warnings, string text)
        {
            warnings.Add(text);
            Debug.LogWarning($"{Tag} {text}");
        }

        // ---------- L3 tokens ----------
        public static UiTokenSet BuildTokens(string jsonPath, string assetPath)
        {
            var root = JObject.Parse(File.ReadAllText(jsonPath));
            var set = AssetDatabase.LoadAssetAtPath<UiTokenSet>(assetPath);
            bool isNew = set == null;
            if (isNew) set = ScriptableObject.CreateInstance<UiTokenSet>();
            set.source = jsonPath;
            set.tokens = ReadTokens(root);
            set.Rebuild();
            foreach (var t in set.tokens) set.Final(t.path); // a missing target or a loop stops the build here
            if (isNew) AssetDatabase.CreateAsset(set, assetPath); else EditorUtility.SetDirty(set);
            return set;
        }

        public static List<UiToken> ReadTokens(JObject root)
        {
            var list = new List<UiToken>();
            foreach (var group in root.Properties())
            foreach (var item in ((JObject)group.Value).Properties())
            {
                var v = item.Value["$value"];
                string value = v is JArray arr ? string.Join(", ", arr.Select(x => (string)x))
                    : v.Type == JTokenType.Float || v.Type == JTokenType.Integer ? Convert.ToString(((JValue)v).Value, CultureInfo.InvariantCulture)
                    : (string)v;
                list.Add(new UiToken { path = $"{group.Name}.{item.Name}", type = (string)item.Value["$type"], value = value });
            }
            return list;
        }

        // ---------- L0, L1, L2, L4: one component ----------
        public static string BuildComponent(string manifestPath, UiTokenSet tokens, List<string> warnings)
        {
            var decl = (JObject)JObject.Parse(File.ReadAllText(manifestPath))["modules"][0]["declarations"][0];
            var name = (string)decl["name"];
            var ui = (JObject)decl["ui"];
            if ((string)ui["extends"] != "html:button")
                throw new UiJsonException($"{name}: extends \"{ui["extends"]}\" has no Unity match. Known: html:button.");

            var parts = new List<UiPart>();
            var textParts = new HashSet<string>();
            var rootGo = MakeNode((JObject)ui["anatomy"], null, null, parts, textParts);
            rootGo.name = name;
            try { return BuildParts(name, manifestPath, ui, rootGo, parts, textParts, tokens, warnings); }
            catch { UnityEngine.Object.DestroyImmediate(rootGo); throw; }
        }

        static string BuildParts(string name, string manifestPath, JObject ui, GameObject rootGo, List<UiPart> parts, HashSet<string> textParts, UiTokenSet tokens, List<string> warnings)
        {

            // L2 patches: check parts, properties and token references
            var patches = new List<UiPatch>();
            var boxParts = new HashSet<string>();
            int order = 0;
            foreach (JObject p in ui["styles"])
            {
                var partId = (string)p["on"];
                if (parts.All(x => x.id != partId))
                    throw new UiJsonException($"{name}: a patch is on the unknown part \"{partId}\" ({manifestPath})");
                var rank = (JArray)p["rank"];
                var patch = new UiPatch
                {
                    part = partId,
                    state = (string)p["if"]?["state"],
                    not = p["if"]?["not"]?.Select(x => (string)x).ToArray() ?? Array.Empty<string>(),
                    rank = new Vector3Int((int)rank[0], (int)rank[1], (int)rank[2]),
                    order = order++,
                };
                foreach (var prop in ((JObject)p["set"]).Properties())
                {
                    if (!UiProperties.Known.TryGetValue(prop.Name, out var group))
                    {
                        Warn(warnings, $"{name}: style property \"{prop.Name}\" has no Unity applier. Patch skipped for it. ({manifestPath})");
                        continue;
                    }
                    if (group == UiProperties.Box) boxParts.Add(partId);
                    string value = prop.Value is JArray shadows
                        ? (shadows.Count == 0 ? "none" : string.Join(";", shadows.Select(s => $"{s["x"]}|{s["y"]}|{s["blur"]}|{s["spread"]}|{s["color"]}")))
                        : (string)prop.Value;
                    tokens.Resolve(value); // a missing token stops the build with its path
                    patch.set.Add(new UiProp { name = prop.Name, value = value });
                }
                patches.Add(patch);
            }

            // graphics: a box for each part with box properties, a text for the slot part
            foreach (var part in parts)
            {
                if (boxParts.Contains(part.id)) part.rect.gameObject.AddComponent<UiBox>();
                if (textParts.Contains(part.id))
                {
                    var t = part.rect.gameObject.AddComponent<TextMeshProUGUI>();
                    t.text = "Label";
                    t.raycastTarget = false;
                }
            }

            var button = rootGo.AddComponent<UiStyledButton>();
            button.component = name;
            button.tokens = tokens;
            button.parts = parts;
            button.patches = patches;
            button.transition = Selectable.Transition.None;
            button.font = FindFont(name, patches, tokens, warnings);
            var firstBox = parts.Select(x => x.rect.GetComponent<UiBox>()).FirstOrDefault(x => x != null);
            button.targetGraphic = firstBox;

            // L4 behaviors
            var known = TypeCache.GetTypesWithAttribute<UiBehaviorAttribute>()
                .ToDictionary(t => ((UiBehaviorAttribute)Attribute.GetCustomAttribute(t, typeof(UiBehaviorAttribute))).Name);
            foreach (JObject b in ui["behaviors"] ?? new JArray())
            {
                var bName = (string)b["name"];
                if (!known.TryGetValue(bName, out var type))
                {
                    Warn(warnings, $"{name}: behavior \"{bName}\" has no Unity match. Known: {string.Join(", ", known.Keys.OrderBy(x => x))}. ({manifestPath})");
                    continue;
                }
                var c = (UiBehaviour)rootGo.AddComponent(type);
                c.part = (string)b["on"];
                c.state = (string)b["if"]?["state"];
                c.not = b["if"]?["not"]?.Select(x => (string)x).ToArray() ?? Array.Empty<string>();
                c.duration = (string)b["duration"];
                c.easing = (string)b["easing"];
                tokens.Resolve(c.duration);
            }

            button.Restyle();
            var path = $"{BuiltDir}/{name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(rootGo, path);
            UnityEngine.Object.DestroyImmediate(rootGo);
            Debug.Log($"{Tag} {name}: built {path} ({warnings.Count(w => w.StartsWith(name + ":"))} warnings)");
            return path;
        }

        static GameObject MakeNode(JObject node, Transform parent, string parentId, List<UiPart> parts, HashSet<string> textParts)
        {
            var id = (string)node["id"];
            var go = new GameObject(id, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            parts.Add(new UiPart { id = id, parent = parentId, rect = (RectTransform)go.transform });
            if (node["slot"] != null) textParts.Add(id);
            foreach (JObject child in node["children"] ?? new JArray())
                MakeNode(child, go.transform, id, parts, textParts);
            return go;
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

        // ---------- L5 screen ----------
        public const string ScreenScene = BuiltDir + "/UiJsonScreen.unity";

        public static string BuildScreen(string jsonPath, UiTokenSet tokens, List<string> warnings)
        {
            var json = JObject.Parse(File.ReadAllText(jsonPath));
            var size = (JArray)json["size"];
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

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
