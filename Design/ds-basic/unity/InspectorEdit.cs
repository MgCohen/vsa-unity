// Edits one primitive as the Inspector does (SerializedObject, then ApplyModifiedProperties), in Edit Mode,
// and renders the gallery before the edit, after the edit, and after the undo of the edit.
// The output folder name comes from Temp/ds-phase.txt (for example "before-fix" or "after-fix").
// Run: unity command script eval --file Design/ds-basic/unity/InspectorEdit.cs --timeout 120
using System.IO;
using System.Linq;
using DsBasic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

var phase = File.ReadAllText("Temp/ds-phase.txt").Trim();
var dir = $"Design/ds-basic/captures/inspector-edit/{phase}";
Directory.CreateDirectory(dir);
EditorSceneManager.OpenScene("Assets/DsBasic/Built/DsGallery.unity");
var prim = AssetDatabase.LoadAssetAtPath<DsTokens>("Assets/DsBasic/Built/primitives.asset");
var save = GameObject.Find("ds-button#0").GetComponent<DsBox>();

var cam = Camera.main;
var rt = new RenderTexture(900, 420, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
var tex = new Texture2D(900, 420, TextureFormat.RGBA32, false);
void Shot(string name)
{
    var old = cam.targetTexture;
    cam.targetTexture = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
    Canvas.ForceUpdateCanvases();
    cam.Render();
    RenderTexture.active = cam.targetTexture;
    tex.ReadPixels(new Rect(0, 720 - 420, 900, 420), 0, 0);
    tex.Apply();
    RenderTexture.active = null;
    Object.DestroyImmediate(cam.targetTexture);
    cam.targetTexture = old;
    File.WriteAllBytes($"{dir}/{name}.png", tex.EncodeToPNG());
}

// one Inspector edit: the value of the entry prim.blue-500
void SetBlue500(string value)
{
    var so = new SerializedObject(prim);
    var entries = so.FindProperty("entries");
    for (int i = 0; i < entries.arraySize; i++)
    {
        var e = entries.GetArrayElementAtIndex(i);
        if (e.FindPropertyRelative("name").stringValue == "prim.blue-500") e.FindPropertyRelative("value").stringValue = value;
    }
    so.ApplyModifiedProperties();
}

string Fill() => ColorUtility.ToHtmlStringRGB(save.fill);
var log = new System.Collections.Generic.List<string>();
Shot("1-start"); log.Add($"start: Save fill #{Fill()}");
SetBlue500("#e5484d");
Shot("2-edited"); log.Add($"after the edit to #e5484d: Save fill #{Fill()}, resolve {prim.Resolve("{prim.blue-500}")}");
SetBlue500("#2f6bff");
Shot("3-restored"); log.Add($"after the undo to #2f6bff: Save fill #{Fill()}");
EditorSceneManager.OpenScene("Assets/DsBasic/Built/DsGallery.unity"); // drop the scene changes
File.WriteAllText($"{dir}/log.txt", string.Join("\n", log) + "\n");
return string.Join(" | ", log);
