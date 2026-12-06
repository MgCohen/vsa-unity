using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UiJson
{
    /// <summary>A rounded box with a top-to-bottom gradient, inset shadows and brightness, as in CSS.
    /// The mesh has one row of quads for each unit of height. In each row the box, the shadow holes
    /// and their edges give the quads, so the curves follow the radius with no texture.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiBox : MaskableGraphic
    {
        [Serializable]
        public struct Shadow
        {
            public float x, y, blur, spread;
            public Color32 color;
        }

        public float radius;
        public Color32 fillTop = new Color32(0, 0, 0, 0);
        public Color32 fillBottom = new Color32(0, 0, 0, 0);
        public float brightness = 1f;
        public List<Shadow> shadows = new List<Shadow>();

        public void SetDirty() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            float w = r.width, h = r.height;
            if (w <= 0 || h <= 0) return;
            float rad = Mathf.Min(radius, w / 2f, h / 2f);
            var xs = new List<float>(8);
            const float step = 1f;
            for (float top = 0; top < h; top += step)
            {
                float bottom = Mathf.Min(h, top + step);
                float yc = (top + bottom) / 2f;
                if (!Extent(0, 0, w, h, rad, yc, out float a, out float b)) continue;
                xs.Clear();
                xs.Add(a); xs.Add(b);
                foreach (var s in shadows)
                {
                    if (Hole(s, w, h, rad, yc, out float c, out float d))
                    {
                        xs.Add(Mathf.Clamp(c, a, b));
                        xs.Add(Mathf.Clamp(d, a, b));
                    }
                }
                xs.Sort();
                for (int i = 0; i + 1 < xs.Count; i++)
                {
                    float u = xs[i], v = xs[i + 1];
                    if (v - u < 1e-4f) continue;
                    var col = Pick((u + v) / 2f, yc, w, h, rad);
                    Quad(vh, r, u, v, top, bottom, col);
                }
            }
        }

        // Paints from the bottom: the fill, then each shadow from the last to the first, "source over".
        Color32 Pick(float x, float y, float w, float h, float rad)
        {
            Color c = Color32.Lerp(fillTop, fillBottom, y / h);
            for (int i = shadows.Count - 1; i >= 0; i--)
            {
                var s = shadows[i];
                bool inHole = Hole(s, w, h, rad, y, out float a, out float b) && x >= a && x <= b;
                if (!inHole) c = Over(s.color, c);
            }
            return Bright(c);
        }

        static Color Over(Color top, Color under)
        {
            float a = top.a + under.a * (1 - top.a);
            if (a <= 0) return new Color(0, 0, 0, 0);
            Color rgb = (top * top.a + under * under.a * (1 - top.a)) / a;
            rgb.a = a;
            return rgb;
        }

        Color32 Bright(Color32 c)
        {
            if (Mathf.Approximately(brightness, 1f)) return c;
            byte B(byte v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * brightness), 0, 255);
            return new Color32(B(c.r), B(c.g), B(c.b), c.a);
        }

        // The hole of an inset shadow: the box moved by (x, y) and made smaller by the spread.
        static bool Hole(Shadow s, float w, float h, float rad, float y, out float a, out float b)
        {
            return Extent(s.x + s.spread, s.y + s.spread, w - 2 * s.spread, h - 2 * s.spread, Mathf.Max(0, rad - s.spread), y, out a, out b);
        }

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

        void Quad(VertexHelper vh, Rect r, float u, float v, float top, float bottom, Color32 c)
        {
            Color32 tint = color;
            c = new Color32((byte)(c.r * tint.r / 255), (byte)(c.g * tint.g / 255), (byte)(c.b * tint.b / 255), (byte)(c.a * tint.a / 255));
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(r.x + u, r.yMax - bottom), c, Vector2.zero);
            vh.AddVert(new Vector3(r.x + u, r.yMax - top), c, Vector2.zero);
            vh.AddVert(new Vector3(r.x + v, r.yMax - top), c, Vector2.zero);
            vh.AddVert(new Vector3(r.x + v, r.yMax - bottom), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
