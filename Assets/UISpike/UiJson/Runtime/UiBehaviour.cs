using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UiJson
{
    /// <summary>Marks a Unity behavior for an L4 name in the JSON. The importer finds it with TypeCache.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class UiBehaviorAttribute : Attribute
    {
        public readonly string Name;
        public UiBehaviorAttribute(string name) => Name = name;
    }

    /// <summary>Base of a named behavior. It plays when its state condition becomes true.</summary>
    public abstract class UiBehaviour : MonoBehaviour
    {
        public string part;
        public string state;
        public string[] not = Array.Empty<string>();
        public string duration;
        public string easing;

        public bool Matches(HashSet<string> on) => on.Contains(state) && !not.Any(on.Contains);

        public abstract void Play(UiStyledButton button, RectTransform target);
    }
}
