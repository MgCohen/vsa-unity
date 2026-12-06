using System;
using System.Globalization;
using UnityEngine;

namespace DsBasic
{
    public class DsException : Exception
    {
        public DsException(string message) : base(message) { }
    }

    /// <summary>Reads resolved CSS values: colors, lengths and lists of four sides.</summary>
    public static class DsValue
    {
        /// <summary>"#rrggbb", "#rrggbbaa", "transparent" or "rgb(a)(...)".</summary>
        public static Color32 Color(string text)
        {
            text = text.Trim().ToLowerInvariant();
            if (text == "transparent") return new Color32(0, 0, 0, 0);
            if (text.StartsWith("#") && (text.Length == 7 || text.Length == 9))
            {
                byte H(int i) => byte.Parse(text.Substring(i, 2), NumberStyles.HexNumber);
                return new Color32(H(1), H(3), H(5), text.Length == 9 ? H(7) : (byte)255);
            }
            if (text.StartsWith("rgb"))
            {
                var p = text.Substring(text.IndexOf('(') + 1).TrimEnd(')').Split(new[] { ',', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries);
                float a = p.Length > 3 ? Number(p[3]) : 1f;
                return new Color32((byte)Number(p[0]), (byte)Number(p[1]), (byte)Number(p[2]), (byte)Mathf.RoundToInt(a * 255));
            }
            throw new DsException($"Not a color: \"{text}\"");
        }

        /// <summary>"16px", "0", "1.25" or "600" → the number.</summary>
        public static float Number(string text)
        {
            text = text.Trim();
            if (text.EndsWith("px")) text = text.Substring(0, text.Length - 2);
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                throw new DsException($"Not a number: \"{text}\"");
            return v;
        }

        /// <summary>CSS sides "a [b [c [d]]]" → (top, right, bottom, left).</summary>
        public static Vector4 Sides(string text)
        {
            var p = text.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            float t = Number(p[0]);
            float r = p.Length > 1 ? Number(p[1]) : t;
            float b = p.Length > 2 ? Number(p[2]) : t;
            float l = p.Length > 3 ? Number(p[3]) : r;
            return new Vector4(t, r, b, l);
        }
    }
}
