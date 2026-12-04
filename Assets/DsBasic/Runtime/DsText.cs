using TMPro;
using UnityEngine;

namespace DsBasic
{
    /// <summary>Atom text: one line of text in one type style. The color comes from the nearest box (the ink).
    /// The rect height is the CSS line box: size × leading. The text is centered in it, as the browser does.</summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class DsText : MonoBehaviour, IDsItem
    {
        public float size = 16, leading = 1.25f, grow;
        public string align = "start";

        public TextMeshProUGUI Tmp => GetComponent<TextMeshProUGUI>();
        public float Grow => grow;

        public void Apply(float size, float leading, Color32 ink, string align, float grow)
        {
            this.size = size; this.leading = leading; this.align = align; this.grow = grow;
            var t = Tmp;
            t.fontSize = size;
            t.color = ink;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.margin = Vector4.zero;
            t.alignment = align == "center" ? TextAlignmentOptions.Center : align == "end" ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        }

        public Vector2 Measure()
        {
            var t = Tmp;
            float w = t.GetPreferredValues(t.text, float.PositiveInfinity, float.PositiveInfinity).x;
            return new Vector2(grow > 0 ? 0 : w, size * leading);
        }
    }
}
