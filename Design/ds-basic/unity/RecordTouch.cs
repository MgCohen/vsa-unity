// Records touches on the ds-basic gallery through the real uGUI input path:
// ScriptedInput -> StandaloneInputModule -> raycast -> DsButton -> DsComponent states. Nothing calls a component directly,
// except one keyboard select (the focus ring) and one disabled button.
// Needs Play Mode in Assets/DsBasic/Built/DsGallery.unity and a 1920 x 1080 Game view.
// Run: unity command script eval --file Design/ds-basic/unity/RecordTouch.cs --timeout 300
using System.IO;
using System.Linq;
using DsBasic;
using TMPro;
using UISpike;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

const string Dir = "Temp/ds-touch-frames";
if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
Directory.CreateDirectory(Dir);

var canvasGo = GameObject.Find("Canvas");
var canvas = canvasGo.GetComponent<RectTransform>();
canvasGo.GetComponent<CanvasScaler>().scaleFactor = 2; // the gallery at 2x, so the video shows the details
var cam = Camera.main;
var es = EventSystem.current;
var module = es.GetComponent<StandaloneInputModule>();
// The automated Editor has no window focus, and the module ignores input with no focus.
typeof(EventSystem).GetMethod("OnApplicationFocus", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
    .Invoke(es, new object[] { true });
var input = es.gameObject.AddComponent<ScriptedInput>();
module.inputOverride = input;
es.SetSelectedGameObject(null);

DsComponent C(string name) => GameObject.Find(name).GetComponent<DsComponent>();
var save = C("ds-button#0"); var cancel = C("ds-button#1"); var saveSm = C("ds-button#2"); var toggle = C("theme-switch");
var sw = Object.FindAnyObjectByType<DsThemeSwitch>();
int clicks = 0;
foreach (var b in new[] { save, cancel, saveSm }) b.GetComponent<DsButton>().onClick.AddListener(() => clicks++);

// screen point of the center of a component (the canvas is Screen Space - Camera)
Vector2 At(DsComponent c)
{
    var corners = new Vector3[4];
    ((RectTransform)c.transform).GetWorldCorners(corners);
    return cam.WorldToScreenPoint((corners[0] + corners[2]) / 2);
}

var touch = new GameObject("TouchMark", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
touch.SetParent(canvas, false);
touch.anchorMin = touch.anchorMax = Vector2.zero;
var touchImg = touch.GetComponent<Image>();
touchImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
touchImg.color = new Color(1, 0.4f, 0.2f, 0.55f);
touchImg.raycastTarget = false;

var cap = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<RectTransform>();
cap.SetParent(canvas, false);
cap.anchorMin = cap.anchorMax = cap.pivot = Vector2.zero;
cap.anchoredPosition = new Vector2(24, 24);
cap.sizeDelta = new Vector2(900, 60);
var capText = cap.GetComponent<TextMeshProUGUI>();
capText.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UISpike/Fonts/Inter-SemiBold SDF.asset");
capText.fontSize = 14;
capText.color = new Color(0.5f, 0.5f, 0.5f);
capText.raycastTarget = false;

Vector2 pos = new Vector2(960, 900);
int frame = 0;
string Label(DsComponent c) => $"{c.name} [{string.Join(", ", c.States)}]";
async System.Threading.Tasks.Task Shot()
{
    input.MoveTo(pos);
    touch.anchoredPosition = pos / 2;
    int f = Time.frameCount;
    await Wait.Until(() => Time.frameCount > f);
    capText.text = $"built from Assets/DsBasic/Json   theme: {sw.Current.name}   onClick: {clicks}\n" +
        string.Join("   ", new[] { save, cancel, saveSm, toggle }.Select(Label));
    ScreenCapture.CaptureScreenshot($"{Dir}/f{frame:D4}.png");
    f = Time.frameCount;
    await Wait.Until(() => Time.frameCount > f + 1);
    frame++;
}
async System.Threading.Tasks.Task Move(Vector2 b, int n)
{
    var a = pos;
    for (int i = 1; i <= n; i++) { float t = i / (float)n; t = t * t * (3 - 2 * t); pos = Vector2.Lerp(a, b, t); await Shot(); }
}
async System.Threading.Tasks.Task Hold(int n) { for (int i = 0; i < n; i++) await Shot(); }
async System.Threading.Tasks.Task Tap(int hold)
{
    input.Press(); touch.sizeDelta = Vector2.one * 40; await Shot();
    await Hold(hold);
    input.Release(); touch.sizeDelta = Vector2.one * 28; await Shot();
}

touch.sizeDelta = Vector2.one * 28;
await Hold(8);
await Move(At(save), 14); await Hold(8); await Tap(10); await Hold(6);
await Move(At(cancel), 10); await Hold(8); await Tap(10); await Hold(6);
await Move(At(toggle), 14); await Hold(6); await Tap(6); await Hold(14);   // dark theme
await Move(At(saveSm), 14); await Hold(8); await Tap(10); await Hold(6);
await Move(new Vector2(1500, 900), 12);
es.SetSelectedGameObject(cancel.gameObject);   // a keyboard select: the focus ring
await Hold(16);
es.SetSelectedGameObject(null);
save.GetComponent<DsButton>().interactable = false;
await Hold(14);
await Move(At(toggle), 14); await Tap(6); await Hold(16);                 // light theme, the disabled button keeps its state
int clicksAtEnd = clicks;

module.inputOverride = null;
Object.Destroy(input);
Object.Destroy(touch.gameObject); Object.Destroy(cap.gameObject);
return $"{frame} frames, clicks {clicksAtEnd} (want 3), theme at end {sw.Current.name}";
