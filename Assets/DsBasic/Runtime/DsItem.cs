using UnityEngine;

namespace DsBasic
{
    /// <summary>A child of a stack: it gives its own size, and it can grow (CSS flex: N 1 0).</summary>
    public interface IDsItem
    {
        Vector2 Measure();
        float Grow { get; }
    }
}
