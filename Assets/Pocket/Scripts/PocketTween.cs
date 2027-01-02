using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Movimentos curtos da interface: entrada da tela, toque nos botões e números que mudam.
    public sealed class PocketTween : MonoBehaviour
    {
        public static bool Instant; // capturas mostram sempre o estado final

        enum Kind { Enter, Punch, Flash, Glow }
        Kind kind;
        float clock, length;
        Vector2 home;
        float slide;
        CanvasGroup group;
        RectTransform rect;
        Graphic graphic;
        Color from, to;

        static PocketTween Begin(Component target, Kind kind, float length)
        {
            var tween = target.gameObject.AddComponent<PocketTween>();
            tween.kind = kind; tween.length = length;
            tween.rect = target.transform as RectTransform;
            return tween;
        }

        public static void Enter(RectTransform target, float slide = 36f)
        {
            if (Instant) return;
            var tween = Begin(target, Kind.Enter, .2f);
            tween.group = target.gameObject.AddComponent<CanvasGroup>();
            tween.home = target.anchoredPosition;
            tween.slide = slide;
            tween.Apply(0);
        }

        // O pivô vai para o centro antes, para o botão crescer no lugar.
        public static void Punch(RectTransform target)
        {
            if (Instant) return;
            var shift = (new Vector2(.5f, .5f) - target.pivot) * target.sizeDelta;
            target.pivot = new Vector2(.5f, .5f);
            target.anchoredPosition += shift;
            Begin(target, Kind.Punch, .2f);
        }

        public static void Flash(Graphic target, Color bright)
        {
            if (Instant) return;
            var tween = Begin(target, Kind.Flash, .55f);
            tween.graphic = target; tween.from = bright; tween.to = target.color;
            tween.Apply(0);
        }

        // Clarão que nasce forte e some.
        public static void Glow(Graphic target, float length = .7f)
        {
            if (Instant) { target.gameObject.SetActive(false); return; }
            var tween = Begin(target, Kind.Glow, length);
            tween.graphic = target; tween.from = target.color;
            tween.to = new Color(target.color.r, target.color.g, target.color.b, 0);
        }

        void Update()
        {
            clock += Mathf.Min(Time.unscaledDeltaTime, .05f);
            float t = Mathf.Clamp01(clock / length);
            Apply(t);
            if (t < 1) return;
            if (kind == Kind.Glow) gameObject.SetActive(false);
            if (group) Destroy(group);
            Destroy(this);
        }

        void Apply(float t)
        {
            float ease = 1 - (1 - t) * (1 - t) * (1 - t);
            switch (kind)
            {
                case Kind.Enter: group.alpha = ease; rect.anchoredPosition = home + new Vector2(slide * (1 - ease), 0); break;
                case Kind.Punch: rect.localScale = Vector3.one * (1 + .05f * Mathf.Sin(t * Mathf.PI)); break;
                case Kind.Flash: graphic.color = Color.Lerp(from, to, t * t); break;
                case Kind.Glow: graphic.color = Color.Lerp(from, to, t); break;
            }
        }
    }
}
