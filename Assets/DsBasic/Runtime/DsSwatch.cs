using UnityEngine;

namespace DsBasic
{
    /// <summary>A box of a page that shows one token value as its fill, for example "{sem.accent}". A theme change sets the fill again.</summary>
    [RequireComponent(typeof(DsBox))]
    public sealed class DsSwatch : MonoBehaviour
    {
        public string fill;
        public DsTokens theme;

        public void Apply(DsTokens theme)
        {
            this.theme = theme;
            var box = GetComponent<DsBox>();
            box.fill = DsValue.Color(theme.Resolve(fill));
            box.SetDirty();
        }
    }
}
