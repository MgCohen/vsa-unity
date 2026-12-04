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

    /// <summary>The L3 tokens of tokens.json. A value is a literal or an alias "{group.name}".
    /// The set keeps the aliases, so a change of one primitive changes each token that refers to it.</summary>
    public sealed class UiTokenSet : ScriptableObject
    {
        public string source;
        public List<UiToken> tokens = new List<UiToken>();

        static readonly Regex Alias = new Regex(@"^\{([^}]+)\}$");
        static readonly Regex Ref = new Regex(@"\{([^}]+)\}");
        Dictionary<string, UiToken> map;

        public void Rebuild() => map = null;

        UiToken Get(string path)
        {
            if (map == null)
            {
                map = new Dictionary<string, UiToken>();
                foreach (var t in tokens) map[t.path] = t;
            }
            if (!map.TryGetValue(path, out var token))
                throw new UiJsonException($"No token {path} in {source}");
            return token;
        }

        /// <summary>Follows the aliases to the token that has a value.</summary>
        public UiToken Final(string path) => Final(path, new HashSet<string>());

        UiToken Final(string path, HashSet<string> seen)
        {
            if (!seen.Add(path)) throw new UiJsonException($"Token loop at {path} in {source}");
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
                if (!seen.Add(path)) throw new UiJsonException($"Token loop at {path} in {source}");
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
