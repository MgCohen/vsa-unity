using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace UiJson
{
    [Serializable]
    public sealed class UiToken
    {
        public string path;
        public string type;
        public string value;
    }

    public sealed class UiJsonException : Exception
    {
        public UiJsonException(string message) : base(message) { }
    }

    /// <summary>A set of tokens. A value is a literal or an alias "{path}".
    /// A theme set holds primitives.json + themes/*.json ("prim.gold-300", "sem.action-top").
    /// A style set holds the local tokens of a style ("top") and uses the theme set as its fallback.
    /// The set keeps the aliases, so a change of one primitive changes each token that refers to it.</summary>
    public sealed class UiTokenSet : ScriptableObject
    {
        public string source;
        public UiTokenSet fallback;
        public List<UiToken> tokens = new List<UiToken>();

        static readonly Regex Alias = new Regex(@"^\{([^}]+)\}$");
        static readonly Regex Ref = new Regex(@"\{([^}]+)\}");
        Dictionary<string, UiToken> map;

        public void Rebuild() => map = null;

        Dictionary<string, UiToken> Map
        {
            get
            {
                if (map != null) return map;
                map = new Dictionary<string, UiToken>();
                foreach (var t in tokens) map[t.path] = t;
                return map;
            }
        }

        string Sources => fallback == null ? source : $"{source} + {fallback.Sources}";

        /// <summary>This set first, then the fallback.</summary>
        UiToken Get(string path)
        {
            for (var set = this; set != null; set = set.fallback)
                if (set.Map.TryGetValue(path, out var token)) return token;
            throw new UiJsonException($"No token {path} in {Sources}");
        }

        /// <summary>Follows the aliases to the token that has a value.</summary>
        public UiToken Final(string path) => Final(path, new HashSet<string>());

        UiToken Final(string path, HashSet<string> seen)
        {
            if (!seen.Add(path)) throw new UiJsonException($"Token loop at {path} in {Sources}");
            var t = Get(path);
            var m = Alias.Match(t.value);
            return m.Success ? Final(m.Groups[1].Value, seen) : t;
        }

        /// <summary>The chain of one token, for example "button.top → sem.action-top → prim.gold-300 = #ffd760".</summary>
        public string Chain(string path)
        {
            var parts = new List<string>();
            var seen = new HashSet<string>();
            while (true)
            {
                if (!seen.Add(path)) throw new UiJsonException($"Token loop at {path} in {Sources}");
                var t = Get(path);
                var m = Alias.Match(t.value);
                if (!m.Success) return string.Join(" → ", parts.ToArray()) + (parts.Count > 0 ? " → " : "") + path + " = " + t.value;
                parts.Add(path);
                path = m.Groups[1].Value;
            }
        }

        /// <summary>Replaces each {ref} in a value text with the final value. A font family list gives its first name.</summary>
        public string Resolve(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return Ref.Replace(text, m =>
            {
                var t = Final(m.Groups[1].Value);
                return t.type == "fontFamily" ? t.value.Split(',')[0].Trim() : t.value;
            });
        }
    }
}
