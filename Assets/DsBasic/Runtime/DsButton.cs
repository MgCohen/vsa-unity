using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DsBasic
{
    /// <summary>The input of a component whose host is a button. It gives the CSS states to the component:
    /// hover, active (pressed), focus-visible (selected with the keyboard, not with the pointer) and disabled.</summary>
    [RequireComponent(typeof(DsComponent))]
    public sealed class DsButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public UnityEvent onClick = new UnityEvent();
        bool keyboardFocus;

        protected override void Awake()
        {
            base.Awake();
            transition = Transition.None;
        }

        public override void OnSelect(BaseEventData e)
        {
            keyboardFocus = !(e is PointerEventData);
            base.OnSelect(e);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            var c = GetComponent<DsComponent>();
            if (c == null) return;
            switch (state)
            {
                case SelectionState.Highlighted: c.SetStates(new[] { "hover" }); break;
                case SelectionState.Pressed: c.SetStates(new[] { "hover", "active" }); break;
                case SelectionState.Selected: c.SetStates(keyboardFocus ? new[] { "focus-visible" } : new string[0]); break;
                case SelectionState.Disabled: c.SetStates(new[] { "disabled" }); break;
                default: c.SetStates(new string[0]); break;
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable()) onClick.Invoke();
        }

        public void OnSubmit(BaseEventData e)
        {
            if (IsActive() && IsInteractable()) onClick.Invoke();
        }
    }
}
