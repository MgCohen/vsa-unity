using UnityEditor;
using UnityEngine;

namespace DsBasic.Editor
{
    /// <summary>After a change of a token set, applies again each component and swatch in the open scenes
    /// that uses the set (directly or as a fallback). This also works in Edit Mode.</summary>
    [InitializeOnLoad]
    static class DsTokensWatcher
    {
        static DsTokensWatcher() => DsTokens.Changed += set => OnChanged(set);

        public static int OnChanged(DsTokens set)
        {
            int n = 0;
            foreach (var c in Object.FindObjectsByType<DsComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.theme != null && c.theme.Uses(set)) { c.Apply(); EditorUtility.SetDirty(c); n++; }
            foreach (var s in Object.FindObjectsByType<DsSwatch>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s.theme != null && s.theme.Uses(set)) { s.Apply(s.theme); EditorUtility.SetDirty(s); n++; }
            if (n > 0) SceneView.RepaintAll();
            return n;
        }
    }
}
