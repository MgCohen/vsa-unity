using UnityEngine;

namespace UiJson
{
    /// <summary>"press": the CSS keyframes "from { top: 0 }". The part moves from its rest place to the place of the state.</summary>
    [UiBehavior("press")]
    public sealed class PressBehavior : UiBehaviour
    {
        RectTransform rt;
        float from, to, start, seconds;
        bool running;

        public override void Play(UiStyledButton button, RectTransform target)
        {
            rt = target;
            if (rt == null) return;
            seconds = UiValue.Seconds(button.tokens.Resolve(duration));
            to = rt.anchoredPosition.y;   // the state value, already applied
            from = 0f;                    // top: 0
            start = Time.unscaledTime;
            running = seconds > 0f && Application.isPlaying;
            if (running) Set(from);
        }

        void Update()
        {
            if (!running || rt == null) return;
            float k = Mathf.Clamp01((Time.unscaledTime - start) / seconds);
            float e = easing == "ease-out" ? 1f - (1f - k) * (1f - k) : k;
            Set(Mathf.Lerp(from, to, e));
            if (k >= 1f) running = false;
        }

        void Set(float y) { var p = rt.anchoredPosition; p.y = y; rt.anchoredPosition = p; }
    }
}
