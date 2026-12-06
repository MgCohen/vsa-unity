using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UiJson
{
    /// <summary>A button built from the component JSON. It keeps its own state flags with the CSS meaning:
    /// hover = pointer inside, active = pointer held, focus-visible = selected by keyboard, disabled = not interactable.
    /// uGUI selection states are not used, because uGUI ranks Selected above Highlighted.</summary>
    public sealed class UiStyledButton : Button
    {
        public string component;
        public UiTokenSet tokens;   // the style set; its fallback is the theme set
        public TMP_FontAsset font;
        public List<UiPart> parts = new List<UiPart>();
        public List<UiPatch> patches = new List<UiPatch>();

        bool pointerInside, pointerDown, keyboardFocus, pointerSelect;
        string[] forced;
        readonly HashSet<string> lastStates = new HashSet<string>();

        /// <summary>The current states, as CSS names.</summary>
        public HashSet<string> States
        {
            get
            {
                var s = new HashSet<string>();
                if (forced != null) { foreach (var f in forced) s.Add(f); }
                else
                {
                    if (pointerInside) s.Add("hover");
                    if (pointerDown) s.Add("active");
                    if (keyboardFocus) s.Add("focus-visible");
                }
                if (!IsInteractable()) s.Add("disabled");
                return s;
            }
        }

        /// <summary>Sets the states from outside, as CDP CSS.forcePseudoState does in the browser. null = real input again.</summary>
        public void Force(params string[] states)
        {
            forced = states;
            interactable = states == null || !states.Contains("disabled");
            Restyle();
        }

        /// <summary>Uses another theme. The button gets its own copy of the style set, with the theme as its fallback.
        /// The style and the component do not change.</summary>
        public void SetTheme(UiTokenSet theme)
        {
            var set = Instantiate(tokens);
            set.name = $"{tokens.name} ({theme.name})";
            set.fallback = theme;
            set.Rebuild();
            tokens = set;
            Restyle();
        }

        public void Restyle()
        {
            if (tokens == null || parts == null || parts.Count == 0) return;
            var on = States;
            var values = new Dictionary<string, Dictionary<string, string>>();
            foreach (var p in patches
                         .Where(p => string.IsNullOrEmpty(p.state) || (on.Contains(p.state) && !p.not.Any(on.Contains)))
                         .OrderBy(p => p.rank).ThenBy(p => p.order))
            {
                if (!values.TryGetValue(p.part, out var d)) values[p.part] = d = new Dictionary<string, string>();
                foreach (var kv in p.set) d[kv.name] = kv.value;
            }
            UiProperties.Apply(tokens, parts, values, font);

            foreach (var b in GetComponents<UiBehaviour>())
            {
                bool now = b.Matches(on), was = b.Matches(lastStates);
                if (now && !was) b.Play(this, parts.Find(x => x.id == b.part)?.rect);
            }
            lastStates.Clear();
            foreach (var s in on) lastStates.Add(s);
        }

        protected override void DoStateTransition(SelectionState state, bool instant) => Restyle();

        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); pointerInside = true; Restyle(); }
        public override void OnPointerExit(PointerEventData e) { base.OnPointerExit(e); pointerInside = false; Restyle(); }

        public override void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            pointerSelect = true;          // a select from a pointer is not focus-visible
            base.OnPointerDown(e);
            pointerSelect = false;
            pointerDown = true;
            Restyle();
        }

        public override void OnPointerUp(PointerEventData e)
        {
            base.OnPointerUp(e);
            pointerDown = false;
            Restyle();
        }

        public override void OnSelect(BaseEventData e)
        {
            keyboardFocus = !pointerSelect;   // set before the base call, which restyles
            base.OnSelect(e);
            Restyle();
        }

        public override void OnDeselect(BaseEventData e)
        {
            keyboardFocus = false;
            base.OnDeselect(e);
            Restyle();
        }
    }
}
