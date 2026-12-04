using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DsBasic
{
    [Serializable]
    public struct DsField
    {
        public string name, value;
        public DsField(string name, string value) { this.name = name; this.value = value; }
    }

    /// <summary>Layer 3: the type styles and the surface styles. The values are token references;
    /// the theme resolves them. A surface has one patch for each state key, for example "hover !disabled".</summary>
    [CreateAssetMenu(menuName = "DsBasic/Styles")]
    public sealed class DsStyles : ScriptableObject
    {
        [Serializable]
        public class TypeStyle
        {
            public string name;
            public List<DsField> fields = new List<DsField>();
        }

        [Serializable]
        public class Patch
        {
            public string key;
            public int rank, order;
            public List<DsField> fields = new List<DsField>();
        }

        [Serializable]
        public class Surface
        {
            public string name;
            public List<Patch> patches = new List<Patch>();
        }

        public string source;
        public List<TypeStyle> types = new List<TypeStyle>();
        public List<Surface> surfaces = new List<Surface>();

        public Dictionary<string, string> Type(string name)
        {
            var t = types.FirstOrDefault(x => x.name == name) ?? throw new DsException($"No type style \"{name}\" in {source}");
            return t.fields.ToDictionary(f => f.name, f => f.value);
        }

        /// <summary>The fields of a surface in a state: the patches that match, by rank, then by file order.</summary>
        public Dictionary<string, string> SurfaceFields(string name, ICollection<string> states)
        {
            var s = surfaces.FirstOrDefault(x => x.name == name) ?? throw new DsException($"No surface style \"{name}\" in {source}");
            var result = new Dictionary<string, string>();
            foreach (var p in s.patches.Where(p => Matches(p.key, states)).OrderBy(p => p.rank).ThenBy(p => p.order))
                foreach (var f in p.fields) result[f.name] = f.value;
            return result;
        }

        /// <summary>"hover !disabled" matches if hover is in the list and disabled is not.</summary>
        public static bool Matches(string key, ICollection<string> states) =>
            key.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
               .All(w => w.StartsWith("!") ? !states.Contains(w.Substring(1)) : states.Contains(w));

        public static int RankOf(string key) => key.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
    }
}
