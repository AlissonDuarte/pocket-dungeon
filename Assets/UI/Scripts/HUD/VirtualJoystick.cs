using UnityEngine;
using UnityEngine.EventSystems;

namespace PocketDungeon.Hud
{
    // A área de toque é maior que o desenho; a base aparece sob o dedo e volta suavemente ao lugar.
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform stick, thumb;
        [SerializeField, Range(0, .5f)] float deadZone = .12f;
        [SerializeField] float radius = 104, returnSpeed = 16;
        [SerializeField] bool followFinger = true;
        public float DeadZone { get => deadZone; set => deadZone = value; }
        public bool Held => finger != int.MinValue;

        RectTransform area; Vector2 home, center, mirror;
        int finger = int.MinValue;

        void Awake() { area = (RectTransform)transform; home = stick.anchoredPosition; }
        void OnDisable() => Release();

        bool Local(PointerEventData e, out Vector2 p)
        {
            bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out p);
            p -= area.rect.min; // stick ancorado no canto inferior esquerdo
            return ok;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Held || !Local(e, out var p)) return;
            finger = e.pointerId;
            float room = stick.rect.width * .5f;
            center = followFinger && (p - home).sqrMagnitude > radius * radius
                ? new Vector2(Mathf.Max(p.x, room), Mathf.Max(p.y, room)) : home;
            stick.anchoredPosition = center;
            OnDrag(e);
        }
        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != finger || !Local(e, out var p)) return;
            var tilt = Vector2.ClampMagnitude((p - center) / radius, 1);
            thumb.anchoredPosition = tilt * (radius * .62f);
            HudEvents.RaiseSteered(Shape(tilt, deadZone));
        }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Release(); }

        void Release()
        {
            if (!Held) return;
            finger = int.MinValue; HudEvents.RaiseSteered(Vector2.zero);
        }

        public static Vector2 Shape(Vector2 tilt, float dead)
        {
            float push = tilt.magnitude;
            return push < dead ? Vector2.zero : tilt / push * Mathf.InverseLerp(dead, .92f, push);
        }

        // Espelha teclado e controle quando não há dedo no direcional.
        public void Mirror(Vector2 tilt) => mirror = Vector2.ClampMagnitude(tilt, 1);
        public void Snap() { if (Held) return; stick.anchoredPosition = home; thumb.anchoredPosition = mirror * (radius * .62f); }

        void Update()
        {
            if (Held) return;
            float k = 1 - Mathf.Exp(-returnSpeed * Time.unscaledDeltaTime);
            Ease(stick, home, k); Ease(thumb, mirror * (radius * .62f), k);
        }
        static void Ease(RectTransform r, Vector2 to, float k)
        {
            var at = r.anchoredPosition;
            if ((at - to).sqrMagnitude < .05f) { if (at != to) r.anchoredPosition = to; return; }
            r.anchoredPosition = Vector2.Lerp(at, to, k);
        }
    }
}
