using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DsBasic
{
    /// <summary>Atom box: draws one surface style. Fields as in CSS: fill (background), line (border color),
    /// line width for each side (top, right, bottom, left), radius, and a ring (inset box-shadow, inside the line).
    /// The mesh has one row of quads for each unit of height, so the curves follow the radius with no texture.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DsBox : MaskableGraphic
    {
        public Color32 fill = new Color32(0, 0, 0, 0);
        public Color32 line = new Color32(0, 0, 0, 0);
        public Vector4 lineWidth; // top, right, bottom, left
        public float radius;
        public Color32 ring = new Color32(0, 0, 0, 0);
        public float ringWidth;
        /// <summary>The text color for the text atoms inside this box (CSS color, inherited).</summary>
        public Color32 ink = new Color32(0, 0, 0, 255);

        struct Band
        {
            public float x, y, spread;
            public Color32 color;
        }

        readonly List<Band> bands = new List<Band>();

        public void SetDirty() => SetVerticesDirty();

        // A band is an inset shadow with no blur: the box moved by (x, y) and made smaller by the spread is its hole.
        // A line on all sides is one band with a spread. A line on some sides is one band for each side.
        // The ring is inside the line: its spread is line + ring. The first band is on top.
        void MakeBands()
        {
            bands.Clear();
            float t = lineWidth.x, r = lineWidth.y, b = lineWidth.z, l = lineWidth.w;
            if (line.a > 0)
            {
                if (Mathf.Approximately(t, r) && Mathf.Approximately(t, b) && Mathf.Approximately(t, l))
                {
                    if (t > 0) bands.Add(new Band { spread = t, color = line });
                }
                else
                {
                    if (t > 0) bands.Add(new Band { y = t, color = line });
                    if (r > 0) bands.Add(new Band { x = -r, color = line });
                    if (b > 0) bands.Add(new Band { y = -b, color = line });
                    if (l > 0) bands.Add(new Band { x = l, color = line });
                }
            }
            if (ringWidth > 0 && ring.a > 0)
                bands.Add(new Band { spread = Mathf.Max(t, r, b, l) + ringWidth, color = ring });
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            MakeBands();
            var rect = GetPixelAdjustedRect();
            float w = rect.width, h = rect.height;
            if (w <= 0 || h <= 0) return;
            float rad = Mathf.Min(radius, w / 2f, h / 2f);
            var xs = new List<float>(8);
            for (float top = 0; top < h; top += 1f)
            {
                float bottom = Mathf.Min(h, top + 1f);
                float yc = (top + bottom) / 2f;
                if (!Extent(0, 0, w, h, rad, yc, out float a, out float bb)) continue;
                xs.Clear();
                xs.Add(a); xs.Add(bb);
                foreach (var s in bands)
                    if (Hole(s, w, h, rad, yc, out float c, out float d)) { xs.Add(Mathf.Clamp(c, a, bb)); xs.Add(Mathf.Clamp(d, a, bb)); }
                xs.Sort();
                for (int i = 0; i + 1 < xs.Count; i++)
                {
                    float u = xs[i], v = xs[i + 1];
                    if (v - u < 1e-4f) continue;
                    var col = Pick((u + v) / 2f, yc, w, h, rad);
                    if (col.a > 0) Quad(vh, rect, u, v, top, bottom, col);
                }
            }
        }

        // Paints from the bottom: the fill, then each band from the last to the first, "source over".
        Color Pick(float x, float y, float w, float h, float rad)
        {
            Color c = fill;
            for (int i = bands.Count - 1; i >= 0; i--)
            {
                bool inHole = Hole(bands[i], w, h, rad, y, out float a, out float b) && x >= a && x <= b;
                if (!inHole) c = Over(bands[i].color, c);
            }
            return c;
        }

        static Color Over(Color top, Color under)
        {
            float a = top.a + under.a * (1 - top.a);
            if (a <= 0) return new Color(0, 0, 0, 0);
            Color rgb = (top * top.a + under * under.a * (1 - top.a)) / a;
            rgb.a = a;
            return rgb;
        }

        static bool Hole(Band s, float w, float h, float rad, float y, out float a, out float b) =>
            Extent(s.x + s.spread, s.y + s.spread, w - 2 * s.spread, h - 2 * s.spread, Mathf.Max(0, rad - s.spread), y, out a, out b);

        // The x range of a rounded rectangle at the height y. y goes down from the top, as in CSS.
        static bool Extent(float x0, float y0, float w, float h, float rad, float y, out float a, out float b)
        {
            a = b = 0;
            if (w <= 0 || h <= 0 || y < y0 || y > y0 + h) return false;
            float dy = y < y0 + rad ? y0 + rad - y : y > y0 + h - rad ? y - (y0 + h - rad) : 0f;
            if (dy > rad) return false;
            float dx = rad - Mathf.Sqrt(rad * rad - dy * dy);
            a = x0 + dx;
            b = x0 + w - dx;
            return true;
        }

        void Quad(VertexHelper vh, Rect r, float u, float v, float top, float bottom, Color c)
        {
            Color32 col = c * color;
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(r.x + u, r.yMax - bottom), col, Vector2.zero);
            vh.AddVert(new Vector3(r.x + u, r.yMax - top), col, Vector2.zero);
            vh.AddVert(new Vector3(r.x + v, r.yMax - top), col, Vector2.zero);
            vh.AddVert(new Vector3(r.x + v, r.yMax - bottom), col, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
