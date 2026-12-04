using System.Collections.Generic;
using UnityEngine;

namespace DsBasic
{
    /// <summary>Atom stack: a small flex. It places its direct children (row or column) with a gap,
    /// padding, justify and align. A child can grow. The width and the height are fixed, "content", or
    /// not set (see Measure). A box on the same object adds its line width to the padding,
    /// as CSS box-sizing: border-box does.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class DsStack : MonoBehaviour, IDsItem
    {
        public bool column;
        public float gap;
        public Vector4 padding; // top, right, bottom, left
        public string justify = "start", align = "center";
        public string width = "", height = ""; // "" (not set), "content" or a number in px
        public float grow;

        public float Grow => grow;
        RectTransform Rect => (RectTransform)transform;

        /// <summary>Sets the layout fields from resolved values. get(name, fallback) gives one field.</summary>
        public void Configure(System.Func<string, string, string> get)
        {
            column = get("direction", "row") == "column";
            width = get("width", "");
            height = get("height", "");
            padding = DsValue.Sides(get("padding", "0"));
            gap = DsValue.Number(get("gap", "0"));
            justify = get("justify", "start");
            align = get("align", "center");
            grow = DsValue.Number(get("grow", "0"));
        }

        Vector4 Inset()
        {
            var box = GetComponent<DsBox>();
            return box == null ? padding : padding + box.lineWidth;
        }

        List<(RectTransform rect, IDsItem item)> Children()
        {
            var list = new List<(RectTransform, IDsItem)>();
            foreach (Transform c in transform)
                if (c.gameObject.activeSelf && c is RectTransform r) list.Add((r, c.GetComponent<IDsItem>()));
            return list;
        }

        static Vector2 SizeOf((RectTransform rect, IDsItem item) c) => c.item != null ? c.item.Measure() : c.rect.rect.size;

        public Vector2 Measure()
        {
            var inset = Inset();
            float main = 0, cross = 0;
            var kids = Children();
            foreach (var c in kids)
            {
                var s = SizeOf(c);
                main += column ? s.y : s.x;
                cross = Mathf.Max(cross, column ? s.x : s.y);
            }
            if (kids.Count > 1) main += gap * (kids.Count - 1);
            float cw = column ? cross : main, ch = column ? main : cross;
            // As CSS: no height is the content height. No width is the content width in a parent stack (a flex item),
            // and the rect width out of a stack (a block fills its container).
            bool inStack = transform.parent != null && transform.parent.GetComponent<DsStack>() != null;
            float contentW = cw + inset.w + inset.y, contentH = ch + inset.x + inset.z;
            return new Vector2(Size(width, contentW, inStack ? contentW : Rect.rect.width), Size(height, contentH, contentH));
        }

        static float Size(string mode, float content, float current) =>
            mode == "content" ? content : string.IsNullOrEmpty(mode) ? current : DsValue.Number(mode);

        /// <summary>Sets the own size (if fixed or content), then places the children and lays out each child stack.</summary>
        public void Layout()
        {
            var size = Measure();
            Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
            var inset = Inset();
            float innerMain = column ? size.y - inset.x - inset.z : size.x - inset.w - inset.y;
            float innerCross = column ? size.x - inset.w - inset.y : size.y - inset.x - inset.z;

            var kids = Children();
            var sizes = new List<Vector2>();
            float used = 0, grows = 0;
            foreach (var c in kids)
            {
                var s = SizeOf(c);
                sizes.Add(s);
                used += column ? s.y : s.x;
                grows += c.item?.Grow ?? 0;
            }
            if (kids.Count > 1) used += gap * (kids.Count - 1);
            float free = innerMain - used;
            float pos = grows > 0 ? 0 : justify == "center" ? free / 2 : justify == "end" ? free : 0;

            for (int i = 0; i < kids.Count; i++)
            {
                var (rect, item) = kids[i];
                var s = sizes[i];
                float g = item?.Grow ?? 0;
                float m = (column ? s.y : s.x) + (g > 0 ? free * g / grows : 0);
                float c = column ? s.x : s.y;
                float off = align == "center" ? (innerCross - c) / 2 : align == "end" ? innerCross - c : 0;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = column ? new Vector2(inset.w + off, -(inset.x + pos)) : new Vector2(inset.w + pos, -(inset.x + off));
                rect.sizeDelta = column ? new Vector2(c, m) : new Vector2(m, c);
                pos += m + gap;
                var inner = rect.GetComponent<DsStack>() ?? (rect.GetComponent<DsFrame>() != null && rect.childCount > 0 ? rect.GetChild(0).GetComponent<DsStack>() : null);
                inner?.Layout();
            }
        }
    }
}
