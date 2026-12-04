using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using DsBasic.Editor;

namespace DsBasic.Tests
{
    /// <summary>Unity values against the browser samples (out/samples-&lt;theme&gt;.json), one layer at a time.</summary>
    public class DsBasicTests
    {
        static readonly string[] ThemeNames = { "light", "dark" };

        [OneTimeSetUp]
        public void Build() => DsBasicImporter.BuildAll();

        // A dirty scene makes the next test run wait on a hidden save prompt: drop the changes of a test.
        [TearDown]
        public void DropSceneChanges()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        }

        static DsTokens Theme(string t) => AssetDatabase.LoadAssetAtPath<DsTokens>(DsBasicImporter.ThemeAsset(t));
        static DsStyles Styles => AssetDatabase.LoadAssetAtPath<DsStyles>(DsBasicImporter.StylesAsset);
        static JObject Samples(string theme) => JObject.Parse(File.ReadAllText($"{DsBasicImporter.JsonDir}/samples-{theme}.json"));

        static void SameColor(Color32 want, string css, string at)
        {
            var got = DsValue.Color(css);
            if (want.a == 0 && got.a == 0) return;
            Assert.That(Mathf.Abs(want.r - got.r) <= 1 && Mathf.Abs(want.g - got.g) <= 1 && Mathf.Abs(want.b - got.b) <= 1 && Mathf.Abs(want.a - got.a) <= 2,
                $"{at}: Unity {want}, browser {css}");
        }

        // ---------- layers 1 to 3: each CSS variable the browser computed = the Unity resolved value ----------
        [TestCaseSource(nameof(ThemeNames))]
        public void TokensAndStylesEqualTheBrowser(string theme)
        {
            var set = Theme(theme); var styles = Styles; int n = 0;
            foreach (var p in ((JObject)Samples(theme)["tokens"]).Properties())
            {
                var name = p.Name.Substring(2); var css = (string)p.Value; string raw = null;
                var layer = name.Substring(0, name.IndexOf('-')); var rest = name.Substring(layer.Length + 1);
                if (layer == "prim" || layer == "sem") set.TryGet($"{layer}.{rest}", out raw);
                else if (layer == "type")
                {
                    var t = styles.types.First(x => rest.StartsWith(x.name + "-") && x.fields.Any(f => rest == $"{x.name}-{f.name}"));
                    raw = t.fields.First(f => rest == $"{t.name}-{f.name}").value;
                }
                else
                    foreach (var s in styles.surfaces) foreach (var pt in s.patches) foreach (var f in pt.fields)
                    {
                        var state = string.Join("-", pt.key.Split(' ').Where(w => w != "" && !w.StartsWith("!")));
                        if ($"{s.name}{(state == "" ? "" : "-" + state)}-{f.name}" == rest) raw = f.value;
                    }
                Assert.IsNotNull(raw, $"{theme} {p.Name}: no Unity value");
                var want = set.Resolve(raw);
                if (css.StartsWith("#") || css.StartsWith("rgb") || css == "transparent") SameColor(DsValue.Color(want), css, $"{theme} {p.Name}");
                else Assert.AreEqual(css, want, $"{theme} {p.Name}");
                n++;
            }
            Assert.AreEqual(84, n);
        }

        // ---------- layers 4 to 8: each instance, state and theme ----------
        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var theme in ThemeNames)
            foreach (var inst in ((JObject)Samples(theme)["instances"]).Properties())
            foreach (var state in ((JObject)inst.Value["states"]).Properties())
                yield return new TestCaseData(theme, inst.Name, state.Name).SetName($"Instance {theme} {inst.Name} {state.Name}");
        }

        [TestCaseSource(nameof(Cases))]
        public void InstanceEqualsTheBrowser(string theme, string id, string state)
        {
            var inst = (JObject)Samples(theme)["instances"][id];
            var got = (JObject)inst["states"][state];
            var gallery = (JArray)JObject.Parse(File.ReadAllText($"{DsBasicImporter.JsonDir}/gallery.json"))["instances"];
            var g = gallery.First(x => (string)x["id"] == id);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DsBasicImporter.PrefabPath((string)inst["component"]));
            var go = Object.Instantiate(prefab);
            try
            {
                var c = go.GetComponent<DsComponent>();
                var rect = (RectTransform)go.transform;
                if (string.IsNullOrEmpty(go.GetComponent<DsStack>().width)) rect.sizeDelta = new Vector2(DsBasicImporter.FrameWidth, rect.sizeDelta.y);
                c.theme = Theme(theme);
                foreach (var v in ((JObject)g["variant"]).Properties()) c.SetVariant(v.Name, (string)v.Value);
                foreach (var s in ((JObject)g["slots"]).Properties()) c.SetSlot(s.Name, (string)s.Value);
                c.SetStates(state == "normal" ? new string[0] : state.Split('+'));
                var at = $"{theme} {id} {state}";

                var root = (JObject)got["root"];
                var box = go.GetComponent<DsBox>();
                SameColor(box.fill, (string)root["fill"], at + " fill");
                SameColor(box.ink, (string)root["ink"], at + " ink");
                var lw = root["line-width"].Select(x => (float)x).ToArray();
                Assert.AreEqual(new Vector4(lw[0], lw[1], lw[2], lw[3]), box.lineWidth, at + " line-width");
                if (lw.Any(x => x > 0)) SameColor(box.line, (string)root["line"], at + " line");
                Assert.AreEqual((float)root["radius"], box.radius, 0.01, at + " radius");
                var shadow = (string)root["shadow"];
                if (box.ringWidth > 0)
                {
                    StringAssert.EndsWith($" 0px 0px 0px {box.ringWidth}px inset", shadow, at + " ring");
                    SameColor(box.ring, shadow.Substring(0, shadow.IndexOf(')') + 1), at + " ring color");
                }
                else Assert.That(shadow == "none" || shadow.Contains(" 0px 0px 0px 0px") || shadow.StartsWith("rgba(0, 0, 0, 0)"), $"{at} ring: none, browser {shadow}");

                // the stack math: root size, then each part box relative to the root (text widths ±1 px: TMP and the browser measure the glyphs)
                var rb = root["box"].Select(x => (float)x).ToArray();
                Assert.AreEqual(rb[2], rect.rect.width, 1.0, at + " root width");
                Assert.AreEqual(rb[3], rect.rect.height, 0.01, at + " root height");
                foreach (var part in c.parts.Skip(1))
                {
                    var pg = (JObject)got[part.id];
                    var pb = pg["box"].Select(x => (float)x).ToArray();
                    var r = part.rect;
                    Assert.AreEqual(pb[0], r.anchoredPosition.x, 0.5, $"{at} {part.id} x");
                    Assert.AreEqual(pb[1], -r.anchoredPosition.y, 0.01, $"{at} {part.id} y");
                    Assert.AreEqual(pb[2], r.rect.width, 1.0, $"{at} {part.id} width");
                    Assert.AreEqual(pb[3], r.rect.height, 0.01, $"{at} {part.id} height");
                    var text = part.rect.GetComponent<DsText>();
                    Assert.AreEqual((float)pg["size"], text.Tmp.fontSize, 0.01, $"{at} {part.id} size");
                    SameColor(text.Tmp.color, (string)pg["ink"], $"{at} {part.id} ink");
                    var align = (string)pg["text-align"] == "left" ? "start" : (string)pg["text-align"];
                    Assert.AreEqual(align, text.align, $"{at} {part.id} text-align");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---------- a page: column and row stacks with gaps, swatches of each color token ----------
        [TestCaseSource(nameof(ThemeNames))]
        public void TokenPageEqualsTheBrowser(string theme)
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(DsBasicImporter.GalleryScene);
            var sw = Object.FindAnyObjectByType<DsThemeSwitch>();
            sw.Set(sw.themes.FindIndex(t => t.name == "theme-" + theme));
            var page = GameObject.Find("page tokens").GetComponent<DsStack>();
            var got = (JObject)Samples(theme)["pages"]["tokens"];
            var size = ((RectTransform)page.transform).rect.size;
            var pb = got["page"]["box"].Select(x => (float)x).ToArray();
            Assert.AreEqual(new Vector2(pb[2], pb[3]), size, $"{theme} page size");
            int n = 0;
            foreach (var rect in page.GetComponentsInChildren<RectTransform>().Where(r => r != page.transform))
            {
                // the position relative to the page: each rect has a top-left anchor and pivot
                var pos = Vector2.zero;
                for (var t = rect; t != page.transform; t = (RectTransform)t.parent) pos += t.anchoredPosition;
                var g = (JObject)got[rect.name];
                Assert.IsNotNull(g, $"{theme} {rect.name}: no browser value");
                var b = g["box"].Select(x => (float)x).ToArray();
                Assert.AreEqual(new Vector4(b[0], b[1], b[2], b[3]), new Vector4(pos.x, -pos.y, rect.rect.width, rect.rect.height), $"{theme} {rect.name} box");
                var box = rect.GetComponent<DsBox>();
                if (box != null)
                {
                    SameColor(box.fill, (string)g["fill"], $"{theme} {rect.name} fill");
                    Assert.AreEqual((float)g["radius"], box.radius, $"{theme} {rect.name} radius");
                }
                n++;
            }
            Assert.AreEqual(28, n, "2 rows and 26 swatches");
        }

        // ---------- an Inspector edit of a token reaches the components at once, in Edit Mode ----------
        [Test]
        public void InspectorEditOfATokenAppliesTheComponents()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(DsBasicImporter.GalleryScene);
            var prim = AssetDatabase.LoadAssetAtPath<DsTokens>(DsBasicImporter.TokensAsset("primitives"));
            var save = GameObject.Find("ds-button#0").GetComponent<DsBox>();
            var swatch = GameObject.Find("prim.blue-500").GetComponent<DsBox>();
            void Set(string value)
            {
                var so = new SerializedObject(prim);
                var entries = so.FindProperty("entries");
                for (int i = 0; i < entries.arraySize; i++)
                    if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "prim.blue-500")
                        entries.GetArrayElementAtIndex(i).FindPropertyRelative("value").stringValue = value;
                so.ApplyModifiedProperties(); // as the Inspector does: this calls OnValidate
            }
            try
            {
                Set("#e5484d");
                Assert.AreEqual("#e5484d", prim.Resolve("{prim.blue-500}"), "the cache has the new value");
                Assert.AreEqual(new Color32(0xe5, 0x48, 0x4d, 255), save.fill, "the button (sem.accent → prim.blue-500)");
                Assert.AreEqual(new Color32(0xe5, 0x48, 0x4d, 255), swatch.fill, "the swatch of the token page");
            }
            finally { Set("#2f6bff"); }
            Assert.AreEqual(new Color32(0x2f, 0x6b, 0xff, 255), save.fill, "the undo of the edit");
        }

        // ---------- the layers stay apart ----------
        [Test]
        public void ThemesChangeOnlyTheSemanticLayer()
        {
            var light = Theme("light"); var dark = Theme("dark");
            Assert.AreSame(light.fallback, dark.fallback, "both themes use the same primitives");
            Assert.That(light.entries.Concat(dark.entries).All(e => e.name.StartsWith("sem.")));
            CollectionAssert.AreEquivalent(light.entries.Select(e => e.name), dark.entries.Select(e => e.name), "each theme file is complete");
        }

        [Test]
        public void ChainShowsEachLayer() =>
            Assert.AreEqual("{sem.accent} → {prim.blue-500} → #2f6bff", Theme("light").Chain("{sem.accent}"));

        [Test]
        public void ComponentsShareAtomsAndStylesNotEachOther()
        {
            var bar = AssetDatabase.LoadAssetAtPath<GameObject>(DsBasicImporter.PrefabPath("ds-title-bar"));
            Assert.IsNull(bar.GetComponentInChildren<DsButton>(true), "no button inside the title bar");
            Assert.AreSame(Styles, bar.GetComponent<DsComponent>().styles);
        }

        [Test]
        public void HigherRankWinsThenFileOrder()
        {
            var f = Styles.SurfaceFields("action", new[] { "hover", "active", "focus-visible" });
            Assert.AreEqual("{sem.accent-press}", f["fill"], "active is after hover in the file, same rank");
            Assert.AreEqual("{sem.focus}", f["ring"]);
            var d = Styles.SurfaceFields("action", new[] { "hover", "disabled" });
            Assert.AreEqual("{sem.disabled}", d["fill"], "hover !disabled does not match");
        }

        [Test]
        public void MissingThemeTokenStopsTheBuild()
        {
            var theme = ScriptableObject.CreateInstance<DsTokens>();
            theme.source = "test theme"; theme.fallback = Theme("light").fallback;
            theme.entries.Add(new DsTokens.Entry { name = "sem.accent", value = "{prim.blue-500}" });
            var e = Assert.Throws<DsException>(() => DsBasicImporter.Validate(Styles, theme));
            StringAssert.Contains("No token sem.", e.Message);
            Object.DestroyImmediate(theme);
        }

        [Test]
        public void VariantSelectsAnotherStyleOrALayoutValue()
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DsBasicImporter.PrefabPath("ds-button")));
            try
            {
                var c = go.GetComponent<DsComponent>();
                c.SetVariant("size", "sm");
                var f = c.Fields();
                Assert.AreEqual("{prim.size-8}", f["root"]["height"]);
                Assert.AreEqual("label-sm", f["label"]["type"]);
                Assert.AreEqual("action", f["root"]["surface"], "the kind axis stays at its default");
                Assert.Throws<DsException>(() => c.SetVariant("size", "xl"));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
