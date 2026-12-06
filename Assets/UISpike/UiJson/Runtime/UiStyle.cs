using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UiJson
{
    [Serializable]
    public sealed class UiProp
    {
        public string name;
        public string value;
    }

    /// <summary>One patch of a style: part + state key → property values. The values keep the token references.
    /// rank = the number of conditions in the state key ("active !disabled" = 2). A higher rank wins, then the later patch.</summary>
    [Serializable]
    public sealed class UiPatch
    {
        public string part;
        public string state;
        public string[] not = Array.Empty<string>();
        public int rank;
        public int order;
        public List<UiProp> set = new List<UiProp>();
    }

    [Serializable]
    public sealed class UiPart
    {
        public string id;
        public string parent;
        public RectTransform rect;
    }

    /// <summary>The fixed list of style properties. Each property has one applier group.
    /// The importer gives a warning for a property that is not in this list.</summary>
    public static class UiProperties
    {
        public const string Layout = "layout", Box = "box", Text = "text";

        public static readonly Dictionary<string, string> Known = new Dictionary<string, string>
        {
            { "width", Layout }, { "height", Layout },
            { "inset-left", Layout }, { "inset-right", Layout }, { "inset-top", Layout }, { "inset-bottom", Layout },
            { "radius", Box }, { "background", Box }, { "inset-shadow", Box }, { "brightness", Box },
            { "color", Text }, { "font-family", Text }, { "font-weight", Text }, { "font-size", Text },
            { "letter-spacing", Text }, { "text-transform", Text }, { "align-x", Text }, { "align-y", Text },
        };

        // CSS inherits these to the text of child parts.
        public static readonly HashSet<string> Inherited = new HashSet<string>
        {
            "color", "font-family", "font-weight", "font-size", "letter-spacing", "text-transform",
        };

        /// <summary>Encodes an inset-shadow list: "x|y|blur|spread|color" for each shadow, joined by ";". An empty list is "none".</summary>
        public static List<UiBox.Shadow> Shadows(string resolved)
        {
            var list = new List<UiBox.Shadow>();
            if (string.IsNullOrEmpty(resolved) || resolved == "none") return list;
            foreach (var one in resolved.Split(';'))
            {
                var f = one.Split('|');
                list.Add(new UiBox.Shadow
                {
                    x = UiValue.Number(f[0]), y = UiValue.Number(f[1]), blur = UiValue.Number(f[2]),
                    spread = UiValue.Number(f[3]), color = UiValue.Color(f[4]),
                });
            }
            return list;
        }

        /// <summary>Applies the final values of one state to the parts. A property with no value gets its initial value.</summary>
        public static void Apply(UiTokenSet tokens, List<UiPart> parts, Dictionary<string, Dictionary<string, string>> values, TMP_FontAsset font)
        {
            var empty = new Dictionary<string, string>();
            foreach (var part in parts)
            {
                if (part.rect == null) continue;
                var v = values.TryGetValue(part.id, out var d) ? d : empty;
                string R(string key) => v.TryGetValue(key, out var x) ? tokens.Resolve(x) : null;
                float? N(string key) { var x = R(key); return x == null ? (float?)null : UiValue.Number(x); }

                // layout
                var rt = part.rect;
                if (string.IsNullOrEmpty(part.parent)) // Unity serializes a null string as ""
                {
                    var size = rt.sizeDelta;
                    rt.sizeDelta = new Vector2(N("width") ?? size.x, N("height") ?? size.y);
                }
                else
                {
                    float? l = N("inset-left"), r = N("inset-right"), t = N("inset-top"), b = N("inset-bottom"), w = N("width"), h = N("height");
                    Vector2 aMin, aMax, pivot, sd, pos;
                    if (l.HasValue && w.HasValue && !r.HasValue) { aMin.x = aMax.x = 0; pivot.x = 0; sd.x = w.Value; pos.x = l.Value; }
                    else if (r.HasValue && w.HasValue && !l.HasValue) { aMin.x = aMax.x = 1; pivot.x = 1; sd.x = w.Value; pos.x = -r.Value; }
                    else { aMin.x = 0; aMax.x = 1; pivot.x = 0.5f; sd.x = -((l ?? 0) + (r ?? 0)); pos.x = ((l ?? 0) - (r ?? 0)) / 2f; }
                    if (t.HasValue && h.HasValue && !b.HasValue) { aMin.y = aMax.y = 1; pivot.y = 1; sd.y = h.Value; pos.y = -t.Value; }
                    else if (b.HasValue && h.HasValue && !t.HasValue) { aMin.y = aMax.y = 0; pivot.y = 0; sd.y = h.Value; pos.y = b.Value; }
                    else { aMin.y = 0; aMax.y = 1; pivot.y = 0.5f; sd.y = -((t ?? 0) + (b ?? 0)); pos.y = ((b ?? 0) - (t ?? 0)) / 2f; }
                    rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.sizeDelta = sd; rt.anchoredPosition = pos;
                }

                // box
                var box = rt.GetComponent<UiBox>();
                if (box != null)
                {
                    box.radius = N("radius") ?? 0f;
                    var bg = R("background");
                    if (bg != null) { UiValue.Background(bg, out var top, out var bottom); box.fillTop = top; box.fillBottom = bottom; }
                    else box.fillTop = box.fillBottom = new Color32(0, 0, 0, 0);
                    box.shadows = Shadows(R("inset-shadow"));
                    box.brightness = N("brightness") ?? 1f;
                    box.SetDirty();
                }

                // text: the own values, then the inherited values of the parents
                var text = rt.GetComponent<TextMeshProUGUI>();
                if (text != null)
                {
                    var all = new Dictionary<string, string>();
                    for (var p = part; p != null; p = string.IsNullOrEmpty(p.parent) ? null : parts.Find(x => x.id == p.parent))
                    {
                        if (!values.TryGetValue(p.id, out var pv)) continue;
                        foreach (var kv in pv)
                            if (!all.ContainsKey(kv.Key) && (p == part || UiProperties.Inherited.Contains(kv.Key))) all[kv.Key] = kv.Value;
                    }
                    var parentId = part.parent;
                    if (!string.IsNullOrEmpty(parentId) && values.TryGetValue(parentId, out var pa))
                    {
                        // flex alignment of the parent places this child
                        if (pa.TryGetValue("align-x", out var ax)) all["align-x"] = ax;
                        if (pa.TryGetValue("align-y", out var ay)) all["align-y"] = ay;
                    }
                    string T(string key) => all.TryGetValue(key, out var x) ? tokens.Resolve(x) : null;
                    if (font != null) text.font = font;
                    var fs = T("font-size"); if (fs != null) text.fontSize = UiValue.Number(fs);
                    var ls = T("letter-spacing");
                    float spacing = ls == null ? 0f : UiValue.Number(ls);
                    text.characterSpacing = spacing / text.fontSize * 100f;
                    text.margin = new Vector4(0, 0, spacing, 0); // CSS adds the spacing after the last letter too
                    text.fontStyle = T("text-transform") == "uppercase" ? FontStyles.UpperCase : FontStyles.Normal;
                    var c = T("color"); if (c != null) text.color = UiValue.Color(c);
                    bool cx = T("align-x") == "center", cy = T("align-y") == "center";
                    text.horizontalAlignment = cx ? HorizontalAlignmentOptions.Center : HorizontalAlignmentOptions.Left;
                    text.verticalAlignment = cy ? VerticalAlignmentOptions.Middle : VerticalAlignmentOptions.Top;
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                }
            }
        }
    }
}
