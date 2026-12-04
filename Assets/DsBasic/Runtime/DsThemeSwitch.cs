using System.Collections.Generic;
using UnityEngine;

namespace DsBasic
{
    /// <summary>Changes the theme of each component in the scene, and the camera background (sem.canvas).</summary>
    public sealed class DsThemeSwitch : MonoBehaviour
    {
        public List<DsTokens> themes = new List<DsTokens>();
        public int current;

        public DsTokens Current => themes[current];

        public void Next() => Set((current + 1) % themes.Count);

        public void Set(int index)
        {
            current = index;
            foreach (var c in FindObjectsByType<DsComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.SetTheme(themes[index]);
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = (Color)DsValue.Color(themes[index].Resolve("{sem.canvas}"));
        }
    }
}
