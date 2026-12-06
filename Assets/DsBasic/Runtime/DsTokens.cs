using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DsBasic
{
    /// <summary>One token layer: primitives, or the roles of one theme. A theme set falls back to the primitives.
    /// A value can refer to other tokens with "{layer.name}", also inside a longer value ("0 {prim.space-4}").</summary>
    [CreateAssetMenu(menuName = "DsBasic/Tokens")]
    public sealed class DsTokens : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string name, value;
        }

        public string source;
        public List<Entry> entries = new List<Entry>();
        public DsTokens fallback;

        Dictionary<string, string> map;
        static readonly Regex Ref = new Regex(@"\{([a-z]+\.[a-z0-9-]+)\}");

        /// <summary>A change of the entries of a set (for example an Inspector edit). The Editor applies the components again.</summary>
        public static event Action<DsTokens> Changed;

        public void Rebuild() => map = null;

        // The Inspector calls OnValidate after each edit. The cache is not serialized, so it keeps the old values until this call.
        void OnValidate()
        {
            Rebuild();
            Changed?.Invoke(this);
        }

        /// <summary>True if this set is the given set, or falls back to it.</summary>
        public bool Uses(DsTokens set)
        {
            for (var s = this; s != null; s = s.fallback)
                if (s == set) return true;
            return false;
        }

        public bool TryGet(string name, out string value)
        {
            for (var set = this; set != null; set = set.fallback)
            {
                if (set.map == null)
                {
                    set.map = new Dictionary<string, string>();
                    foreach (var e in set.entries) set.map[e.name] = e.value;
                }
                if (set.map.TryGetValue(name, out value)) return true;
            }
            value = null;
            return false;
        }

        /// <summary>Replaces each "{a.b}" with its final value. A missing token or a loop is an error.</summary>
        public string Resolve(string raw) => Resolve(raw, new List<string>());

        string Resolve(string raw, List<string> seen) => Ref.Replace(raw, m =>
        {
            var name = m.Groups[1].Value;
            if (seen.Contains(name)) throw new DsException($"Token loop: {string.Join(" → ", seen)} → {name}");
            if (!TryGet(name, out var v)) throw new DsException($"No token {name} in {Sources}");
            seen.Add(name);
            var r = Resolve(v, seen);
            seen.RemoveAt(seen.Count - 1);
            return r;
        });

        /// <summary>The chain of one value, for error messages and tests: "{sem.accent} → {prim.blue-500} → #2f6bff".</summary>
        public string Chain(string raw)
        {
            var parts = new List<string> { raw };
            for (int i = 0; i < 16 && Ref.IsMatch(raw); i++)
            {
                var m = Ref.Match(raw);
                if (!TryGet(m.Groups[1].Value, out var v)) break;
                raw = raw.Replace(m.Value, v);
                parts.Add(raw);
            }
            return string.Join(" → ", parts);
        }

        public string Sources
        {
            get
            {
                var list = new List<string>();
                for (var set = this; set != null; set = set.fallback) list.Add(set.source);
                return string.Join(" + ", list);
            }
        }
    }
}
