using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DsBasic
{
    /// <summary>A component made of atoms (layer 7) with variants (layer 8). Each part has fields: a style name
    /// (surface or type) and layout values. A variant value is a patch of part fields. Apply() resolves the
    /// fields with the styles and the theme, sets the atoms, and lays out the root stack.</summary>
    public sealed class DsComponent : MonoBehaviour
    {
        [Serializable]
        public class Part
        {
            public string id, parent;
            public RectTransform rect;
            public List<DsField> fields = new List<DsField>();
        }

        [Serializable]
        public class PartPatch
        {
            public string part;
            public List<DsField> fields = new List<DsField>();
        }

        /// <summary>One value of one variant axis. The first value of an axis is its default.</summary>
        [Serializable]
        public class VariantValue
        {
            public string axis, value;
            public List<PartPatch> patches = new List<PartPatch>();
        }

        public string component;
        public DsStyles styles;
        public DsTokens theme;
        public List<Part> parts = new List<Part>();
        public List<VariantValue> variantValues = new List<VariantValue>();
        /// <summary>The selected value of each axis that is not at its default.</summary>
        public List<DsField> variant = new List<DsField>();

        readonly List<string> states = new List<string>();
        public IReadOnlyList<string> States => states;

        public IEnumerable<string> Axes => variantValues.Select(v => v.axis).Distinct();

        public string VariantOf(string axis) =>
            variant.Where(v => v.name == axis).Select(v => v.value).FirstOrDefault()
            ?? variantValues.First(v => v.axis == axis).value;

        public void SetVariant(string axis, string value)
        {
            if (!variantValues.Any(v => v.axis == axis && v.value == value))
                throw new DsException($"{component}: no variant {axis}={value}");
            variant.RemoveAll(v => v.name == axis);
            variant.Add(new DsField(axis, value));
            Apply();
        }

        public void SetTheme(DsTokens set)
        {
            theme = set;
            Apply();
        }

        /// <summary>The state list, as the CSS state keys use it: hover, active, focus-visible, disabled.</summary>
        public void SetStates(IEnumerable<string> list)
        {
            states.Clear();
            states.AddRange(list ?? Enumerable.Empty<string>());
            Apply();
        }

        public void SetSlot(string part, string text)
        {
            Find(part).rect.GetComponent<DsText>().Tmp.text = text;
            Apply();
        }

        public Part Find(string id) => parts.FirstOrDefault(p => p.id == id) ?? throw new DsException($"{component}: no part {id}");

        /// <summary>The fields of each part for the selected variant: the default fields, then the patch of each axis.</summary>
        public Dictionary<string, Dictionary<string, string>> Fields()
        {
            var result = parts.ToDictionary(p => p.id, p => p.fields.ToDictionary(f => f.name, f => f.value));
            foreach (var axis in Axes)
            {
                var value = variantValues.First(v => v.axis == axis && v.value == VariantOf(axis));
                foreach (var patch in value.patches)
                foreach (var f in patch.fields) result[patch.part][f.name] = f.value;
            }
            return result;
        }

        void OnEnable()
        {
            if (styles != null && theme != null) Apply();
        }

        public void Apply()
        {
            if (styles == null || theme == null) return;
            var fields = Fields();
            var inks = new Dictionary<string, Color32>();
            foreach (var part in parts)
            {
                var f = fields[part.id];
                string Get(string name, string fallback = "") => f.TryGetValue(name, out var v) ? theme.Resolve(v) : fallback;

                var box = part.rect.GetComponent<DsBox>();
                if (box != null)
                {
                    var s = styles.SurfaceFields(f["surface"], states);
                    string S(string name, string fallback) => s.TryGetValue(name, out var v) ? theme.Resolve(v) : fallback;
                    box.fill = DsValue.Color(S("fill", "transparent"));
                    box.ink = DsValue.Color(S("ink", "#000000"));
                    box.line = DsValue.Color(S("line", "transparent"));
                    box.lineWidth = DsValue.Sides(S("line-width", "0"));
                    box.radius = DsValue.Number(S("radius", "0"));
                    box.ring = DsValue.Color(S("ring", "transparent"));
                    box.ringWidth = DsValue.Number(S("ring-width", "0"));
                    box.SetDirty();
                }
                // CSS color inherits: the ink of the nearest box up the part tree.
                inks[part.id] = box != null ? box.ink : part.parent != null && inks.TryGetValue(part.parent, out var up) ? up : new Color32(0, 0, 0, 255);

                var stack = part.rect.GetComponent<DsStack>();
                if (stack != null)
                {
                    stack.width = Get("width");
                    stack.height = Get("height");
                    stack.padding = DsValue.Sides(Get("padding", "0"));
                    stack.gap = DsValue.Number(Get("gap", "0"));
                    stack.justify = Get("justify", "start");
                    stack.align = Get("align", "center");
                    stack.grow = DsValue.Number(Get("grow", "0"));
                }

                var text = part.rect.GetComponent<DsText>();
                if (text != null)
                {
                    var t = styles.Type(f["type"]);
                    text.Apply(DsValue.Number(theme.Resolve(t["size"])), DsValue.Number(theme.Resolve(t["leading"])),
                        inks[part.id], Get("text-align", "start"), DsValue.Number(Get("grow", "0")));
                }
            }
            parts[0].rect.GetComponent<DsStack>()?.Layout();
        }
    }
}
