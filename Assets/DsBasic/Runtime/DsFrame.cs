using UnityEngine;

namespace DsBasic
{
    /// <summary>A container of a fixed width for one child that fills it, as a block element in CSS.
    /// In a stack, its size is the size of its first child.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class DsFrame : MonoBehaviour, IDsItem
    {
        public float Grow => 0;

        public Vector2 Measure()
        {
            var child = transform.childCount > 0 ? transform.GetChild(0) as RectTransform : null;
            if (child == null) return ((RectTransform)transform).rect.size;
            var stack = child.GetComponent<DsStack>();
            return stack != null ? stack.Measure() : child.rect.size;
        }
    }
}
