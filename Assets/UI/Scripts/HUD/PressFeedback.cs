using UnityEngine;
using UnityEngine.EventSystems;

namespace PocketDungeon.Hud
{
    // Encolhe para 0,92 no toque e volta com mola ao soltar. Dorme quando parado.
    public sealed class PressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] RectTransform target;
        [SerializeField, Range(.8f, 1f)] float pressedScale = .92f;
        [SerializeField] float springTime = .42f;
        float clock, from = 1; bool held, moving;

        public RectTransform Target { get => target; set => target = value; }
        void Awake() { if (!target) target = (RectTransform)transform; }
        void OnDisable() { held = moving = false; if (target) target.localScale = Vector3.one; }
        public void OnPointerDown(PointerEventData e) => Press(true);
        public void OnPointerUp(PointerEventData e) => Press(false);

        public void Press(bool down)
        {
            if (held == down || !target) return;
            held = down; from = target.localScale.x; clock = 0; moving = true;
        }

        void Update()
        {
            if (!moving) return;
            clock += Time.unscaledDeltaTime;
            float s;
            if (held)
            {
                float t = Mathf.Clamp01(clock / .06f);
                s = Mathf.Lerp(from, pressedScale, t); moving = t < 1;
            }
            else
            {
                float t = Mathf.Clamp01(clock / springTime);
                s = 1 + (from - 1) * Mathf.Exp(-6f * t) * Mathf.Cos(t * 11f);
                if (t >= 1) { s = 1; moving = false; }
            }
            target.localScale = new Vector3(s, s, 1);
        }
    }
}
