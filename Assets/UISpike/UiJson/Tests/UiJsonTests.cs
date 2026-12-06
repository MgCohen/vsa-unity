using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UiJson.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UiJson.Tests
{
    /// <summary>Unity side of the component JSON spike. Run "uijson build" first: the tests use the built prefab.</summary>
    public class UiJsonTests
    {
        const string Json = UiJsonImporter.JsonDir;
        GameObject canvasGo, esGo;
        UiStyledButton button;
        static readonly Dictionary<string, JObject> samples = new Dictionary<string, JObject>();

        [SetUp]
        public void SetUp()
        {
            esGo = new GameObject("EventSystem", typeof(EventSystem));
            // EventSystem has no [ExecuteAlways], so Edit Mode never calls its OnEnable, which registers it as current.
            typeof(EventSystem).GetMethod("OnEnable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(esGo.GetComponent<EventSystem>(), null);
            canvasGo = new GameObject("Canvas", typeof(Canvas));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{UiJsonImporter.BuiltDir}/ds-button.prefab");
            Assert.That(prefab, Is.Not.Null, "Run \"uijson build\" first");
            button = Object.Instantiate(prefab, canvasGo.transform).GetComponent<UiStyledButton>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(canvasGo);
            typeof(EventSystem).GetMethod("OnDisable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(esGo.GetComponent<EventSystem>(), null);
            Object.DestroyImmediate(esGo);
        }

        static readonly string[] Themes = { "default", "mint" };

        static JObject Samples(string theme)
        {
            if (!samples.TryGetValue(theme, out var s))
                samples[theme] = s = JObject.Parse(File.ReadAllText($"{Json}/samples{(theme == "default" ? "" : "-" + theme)}.json"));
            return s;
        }

        static IEnumerable<TestCaseData> SampleStates => Themes.SelectMany(t =>
            Samples(t)["states"].Cast<JProperty>().Select(p => new TestCaseData(t, p.Name)));

        RectTransform Part(string id) => button.parts.First(p => p.id == id).rect;

        // A part box relative to the root, in CSS coordinates (y down).
        float[] CssBox(RectTransform part)
        {
            var root = (RectTransform)button.transform;
            var c = new Vector3[4];
            part.GetWorldCorners(c);
            Vector2 min = root.InverseTransformPoint(c[0]), max = root.InverseTransformPoint(c[2]);
            var r = root.rect;
            return new[] { min.x - r.xMin, r.yMax - max.y, max.x - min.x, max.y - min.y }.Select(v => Mathf.Round(v * 100f) / 100f).ToArray();
        }

        static float[] Floats(JToken t) => t.Select(x => (float)x).ToArray();
        static string Hex(string css) => UiValue.Hex(UiValue.Color(css));

        // ---------- step 4 and 5: the Unity values equal the browser samples ----------
        [TestCaseSource(nameof(SampleStates))]
        public void ValuesEqualBrowserSamples(string theme, string state)
        {
            if (theme != UiJsonImporter.DefaultTheme)
                button.SetTheme(AssetDatabase.LoadAssetAtPath<UiTokenSet>(UiJsonImporter.ThemeAsset(theme)));
            button.Force(state == "normal" ? new string[0] : state.Split('+'));
            var s = Samples(theme)["states"][state];
            var root = (RectTransform)button.transform;

            Assert.That(new[] { root.sizeDelta.x, root.sizeDelta.y }, Is.EqualTo(Floats(s["root"]["box"]).Skip(2).ToArray()), "root size");
            Assert.That(CssBox(Part("lip")), Is.EqualTo(Floats(s["lip"]["box"])), "lip box");
            Assert.That(CssBox(Part("face")), Is.EqualTo(Floats(s["face"]["box"])), "face box");

            var lip = Part("lip").GetComponent<UiBox>();
            Assert.That(UiValue.Hex(lip.fillTop), Is.EqualTo(Hex((string)s["lip"]["background"])), "lip color");

            var face = Part("face").GetComponent<UiBox>();
            var grad = Regex.Matches((string)s["face"]["background-image"], @"rgba?\([^)]+\)").Cast<Match>().Select(m => Hex(m.Value)).ToArray();
            Assert.That(new[] { UiValue.Hex(face.fillTop), UiValue.Hex(face.fillBottom) }, Is.EqualTo(grad), "face gradient");
            Assert.That(face.radius, Is.EqualTo(float.Parse(((string)s["face"]["radius"]).Replace("px", ""))), "radius");

            var filter = (string)s["face"]["filter"];
            Assert.That(face.brightness, Is.EqualTo(filter == "none" ? 1f : float.Parse(Regex.Match(filter, @"[\d.]+").Value)).Within(1e-4f), "brightness");

            var shadowText = (string)s["face"]["box-shadow"];
            var html = shadowText == "none" ? new string[0] : Regex.Split(shadowText, @",(?![^(]*\))").Select(x =>
            {
                var col = Regex.Match(x, @"rgba?\([^)]+\)").Value;
                var n = Regex.Matches(x.Replace(col, ""), @"-?[\d.]+px").Cast<Match>().Select(m => m.Value.Replace("px", "")).ToArray();
                return $"{n[0]} {n[1]} {n[2]} {n[3]} {Hex(col)}";
            }).ToArray();
            var unity = face.shadows.Select(x => $"{x.x} {x.y} {x.blur} {x.spread} {UiValue.Hex(x.color)}").ToArray();
            Assert.That(unity, Is.EqualTo(html), "face shadows");

            var label = Part("label").GetComponent<TextMeshProUGUI>();
            Assert.That(UiValue.Hex(label.color), Is.EqualTo(Hex((string)s["label"]["color"])), "label color");

            var anim = (string)s["face"]["animation-name"];
            var on = button.States;
            var playing = button.GetComponents<UiBehaviour>().Where(b => b.Matches(on)).Select(b => b.GetType() == typeof(PressBehavior) ? "press" : b.GetType().Name).ToArray();
            Assert.That(playing, Is.EqualTo(anim == "none" ? new string[0] : new[] { anim }), "behavior");
        }

        [Test]
        public void ThemeChangesOnlyTheSemanticLayer()
        {
            var face = Part("face").GetComponent<UiBox>();
            var gold = UiValue.Hex(face.fillTop);
            button.SetTheme(AssetDatabase.LoadAssetAtPath<UiTokenSet>(UiJsonImporter.ThemeAsset("mint")));
            Assert.That(button.tokens.Chain("top"), Is.EqualTo("top → sem.action-top → prim.mint-300 = #6ff2c2"));
            Assert.That(UiValue.Hex(face.fillTop), Is.Not.EqualTo(gold));
            var style = AssetDatabase.LoadAssetAtPath<UiTokenSet>(UiJsonImporter.StyleAsset("button"));
            Assert.That(style.fallback, Is.EqualTo(Theme), "the saved style set keeps the default theme");
        }

        // ---------- errors and warnings ----------
        static UiTokenSet Tokens(params (string path, string value)[] items)
        {
            var set = ScriptableObject.CreateInstance<UiTokenSet>();
            set.source = "test";
            set.tokens = items.Select(i => new UiToken { path = i.path, type = "color", value = i.value }).ToList();
            return set;
        }

        static UiTokenSet Theme => AssetDatabase.LoadAssetAtPath<UiTokenSet>(UiJsonImporter.ThemeAsset(UiJsonImporter.DefaultTheme));

        [Test]
        public void MissingThemeTokenStopsTheBuild()
        {
            var set = ScriptableObject.CreateInstance<UiTokenSet>();
            set.source = "a theme without sem.action-top";
            set.tokens = UiJsonImporter.ReadThemeTokens(UiJsonImporter.DefaultTheme).Where(t => t.path != "sem.action-top").ToList();
            var e = Assert.Throws<UiJsonException>(() => UiJsonImporter.BuildComponent($"{Json}/components/ds-button.json", set, new List<string>()));
            Assert.That(e.Message, Does.Contain("No token sem.action-top"));
            Assert.That(Object.FindObjectsByType<UiStyledButton>(FindObjectsSortMode.None).Count(b => b.transform.parent == null), Is.Zero, "the importer removes its partial object");
            var saved = AssetDatabase.LoadAssetAtPath<UiTokenSet>(UiJsonImporter.StyleAsset("button"));
            Assert.That(saved.fallback, Is.EqualTo(Theme), "a failed build does not change the saved style set");
        }

        [Test]
        public void TokenLoopIsAnError()
        {
            var set = Tokens(("a.x", "{a.y}"), ("a.y", "{a.x}"));
            var e = Assert.Throws<UiJsonException>(() => set.Final("a.x"));
            Assert.That(e.Message, Does.Contain("Token loop at a.x"));
        }

        [Test]
        public void ChainKeepsEachLayer()
        {
            var style = AssetDatabase.LoadAssetAtPath<UiTokenSet>(UiJsonImporter.StyleAsset("button"));
            Assert.That(button.tokens, Is.EqualTo(style), "the button uses its style set");
            Assert.That(style.Chain("top"), Is.EqualTo("top → sem.action-top → prim.gold-300 = #ffd760"));
        }

        [Test]
        public void UnknownBehaviorGivesOneWarningAndBuilds()
        {
            var warnings = new List<string>();
            LogAssert.Expect(LogType.Warning, new Regex("behavior \"wobble\" has no Unity match. Known: press"));
            var path = UiJsonImporter.BuildComponent($"{Json}/components/ds-button-wobble.json", Theme, warnings);
            Assert.That(warnings.Count, Is.EqualTo(1));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab.GetComponent<UiStyledButton>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<UiBehaviour>(), Is.Null);
        }

        // ---------- the four defects of the DsSelectable sketches ----------
        [Test]
        public void LabelReturnsToItsRestPlace()
        {
            var label = Part("label");
            button.Force(new string[0]);
            var rest = CssBox(label);
            button.Force("active");
            Assert.That(CssBox(label)[1], Is.EqualTo(rest[1] + 8f), "the label moves with the face");
            button.Force(new string[0]);
            Assert.That(CssBox(label), Is.EqualTo(rest));
        }

        [Test]
        public void PressedFaceMovesDown()
        {
            button.Force("active");
            Assert.That(Part("face").anchoredPosition.y, Is.EqualTo(-8f), "uGUI y goes up, so CSS top 8 is -8");
            Assert.That(CssBox(Part("face"))[1], Is.EqualTo(8f));
        }

        PointerEventData Pointer() => new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

        [Test]
        public void HoverReturnsAfterAClick()
        {
            button.Force(null);
            var go = button.gameObject;
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
            Assert.That(button.States, Is.EquivalentTo(new[] { "hover", "active" }));
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerUpHandler);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(go), "the click selects the button");
            Assert.That(button.States, Is.EquivalentTo(new[] { "hover" }), "selected by a pointer: no focus ring");
        }

        [Test]
        public void KeyboardSelectIsFocusVisible()
        {
            button.Force(null);
            EventSystem.current.SetSelectedGameObject(button.gameObject);
            Assert.That(button.States, Is.EquivalentTo(new[] { "focus-visible" }));
            Assert.That(Part("face").GetComponent<UiBox>().shadows.Count, Is.EqualTo(2), "ring and shine");
        }
    }
}
