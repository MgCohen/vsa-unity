using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace UiJson
{
    /// <summary>Reads a resolved value text: numbers with px, calc(), colors, gradient(), shadow lists.</summary>
    public static class UiValue
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static float Number(string s)
        {
            s = s.Trim();
            if (s.StartsWith("calc(", StringComparison.Ordinal) && s.EndsWith(")", StringComparison.Ordinal)) s = s.Substring(5, s.Length - 6);
            int i = 0;
            float v = Expr(s, ref i);
            Skip(s, ref i);
            if (i != s.Length) throw new UiJsonException($"Cannot read the number \"{s}\"");
            return v;
        }

        /// <summary>A duration in seconds: "80ms" or "0.08s".</summary>
        public static float Seconds(string s)
        {
            s = s.Trim();
            if (s.EndsWith("ms", StringComparison.Ordinal)) return float.Parse(s.Substring(0, s.Length - 2), Inv) / 1000f;
            if (s.EndsWith("s", StringComparison.Ordinal)) return float.Parse(s.Substring(0, s.Length - 1), Inv);
            return Number(s);
        }

        static void Skip(string s, ref int i) { while (i < s.Length && s[i] == ' ') i++; }

        static float Expr(string s, ref int i)
        {
            float v = Term(s, ref i);
            while (true)
            {
                Skip(s, ref i);
                if (i >= s.Length || (s[i] != '+' && s[i] != '-')) return v;
                char op = s[i++];
                float r = Term(s, ref i);
                v = op == '+' ? v + r : v - r;
            }
        }

        static float Term(string s, ref int i)
        {
            float v = Atom(s, ref i);
            while (true)
            {
                Skip(s, ref i);
                if (i >= s.Length || (s[i] != '*' && s[i] != '/')) return v;
                char op = s[i++];
                float r = Atom(s, ref i);
                v = op == '*' ? v * r : v / r;
            }
        }

        static float Atom(string s, ref int i)
        {
            Skip(s, ref i);
            if (i < s.Length && s[i] == '(')
            {
                i++;
                float v = Expr(s, ref i);
                Skip(s, ref i);
                i++;
                return v;
            }
            int start = i;
            if (i < s.Length && s[i] == '-') i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
            if (start == i) throw new UiJsonException($"Cannot read the number \"{s}\"");
            float n = float.Parse(s.Substring(start, i - start), Inv);
            if (i + 1 < s.Length && s[i] == 'p' && s[i + 1] == 'x') i += 2;
            return n;
        }

        public static Color32 Color(string s)
        {
            s = s.Trim();
            if (s == "transparent") return new Color32(0, 0, 0, 0);
            if (s.StartsWith("#", StringComparison.Ordinal))
            {
                byte H(int at) => byte.Parse(s.Substring(at, 2), NumberStyles.HexNumber, Inv);
                if (s.Length == 7) return new Color32(H(1), H(3), H(5), 255);
                if (s.Length == 9) return new Color32(H(1), H(3), H(5), H(7));
            }
            if (s.StartsWith("rgb", StringComparison.Ordinal))
            {
                var inner = s.Substring(s.IndexOf('(') + 1).TrimEnd(')');
                var p = inner.Split(',');
                byte C(int k) => (byte)Mathf.RoundToInt(float.Parse(p[k].Trim(), Inv));
                byte a = p.Length > 3 ? (byte)Mathf.RoundToInt(float.Parse(p[3].Trim(), Inv) * 255f) : (byte)255;
                return new Color32(C(0), C(1), C(2), a);
            }
            throw new UiJsonException($"Cannot read the color \"{s}\"");
        }

        public static string Hex(Color32 c) => $"#{c.r:x2}{c.g:x2}{c.b:x2}{c.a:x2}";

        /// <summary>Splits at commas that are not inside parentheses.</summary>
        public static List<string> Args(string s)
        {
            var list = new List<string>();
            int depth = 0, start = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '(') depth++;
                else if (s[i] == ')') depth--;
                else if (s[i] == ',' && depth == 0) { list.Add(s.Substring(start, i - start).Trim()); start = i + 1; }
            }
            list.Add(s.Substring(start).Trim());
            return list;
        }

        /// <summary>A background: a color, or "gradient(down, from, to)". Returns the top and the bottom color.</summary>
        public static void Background(string s, out Color32 top, out Color32 bottom)
        {
            s = s.Trim();
            if (s.StartsWith("gradient(", StringComparison.Ordinal))
            {
                var a = Args(s.Substring(9, s.Length - 10));
                if (a[0] != "down") throw new UiJsonException($"Only gradient(down, ...) is supported, not \"{s}\"");
                top = Color(a[1]);
                bottom = Color(a[2]);
                return;
            }
            top = bottom = Color(s);
        }
    }
}
