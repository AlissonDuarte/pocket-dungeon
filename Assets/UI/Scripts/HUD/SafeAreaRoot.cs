using UnityEngine;

namespace PocketDungeon.Hud
{
    // Converte Screen.safeArea em âncoras. Recalcula só quando a tela muda.
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaRoot : MonoBehaviour
    {
        [Tooltip("Folga lateral em telas 2:1 ou mais largas que não informam área segura.")]
        [SerializeField] float wideInset = .018f;
        RectTransform rect;
        Rect lastSafe; Vector2Int lastScreen; float lastAspect;
        Canvas root;

        void OnEnable() { rect = (RectTransform)transform; root = GetComponentInParent<Canvas>(); lastAspect = 0; Apply(); }
        void Update() => Apply();

        public void Apply()
        {
            if (!rect) return;
            var size = root ? ((RectTransform)root.transform).rect.size : Vector2.zero;
            float aspect = size.y > 1 ? size.x / size.y : 0;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.safeArea == lastSafe && screen == lastScreen && Mathf.Approximately(aspect, lastAspect)) return;
            lastSafe = Screen.safeArea; lastScreen = screen; lastAspect = aspect;
            Vector2 min = Vector2.zero, max = Vector2.one;
            if (screen.x > 0 && screen.y > 0)
            {
                min = new Vector2(lastSafe.xMin / screen.x, lastSafe.yMin / screen.y);
                max = new Vector2(lastSafe.xMax / screen.x, lastSafe.yMax / screen.y);
            }
            if (aspect >= 2f && min.x < .005f && max.x > .995f) { min.x = wideInset; max.x = 1 - wideInset; }
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
