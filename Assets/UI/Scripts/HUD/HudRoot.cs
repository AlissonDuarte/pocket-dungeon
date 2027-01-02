using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    public sealed class HudRoot : MonoBehaviour
    {
        public Canvas canvas;
        public CanvasScaler scaler;
        public SafeAreaRoot safeArea;
        public RectTransform staticCanvas, dynamicCanvas, extras;
        public HudPlayerStatus status;
        public HudDungeonHeader header;
        public HudMinimapAndResources map;
        public HudMovementControls movement;
        public HudConsumablesAndXp consumables;
        public HudCombatCluster combat;
        public FloatingCombatText floating;
        [Header("Arte que o jogo escolhe em tempo de execução")]
        public Sprite[] skillArt; // investida, golpe amplo, pancada, trovoada
        public Sprite[] buffArt;  // fogo, escudo, espada, vento
        public Sprite swordArt, dodgeArt, swapArt, stoneFrame, bronzeFrame, disc;

        void Awake() => Split();

        public void Split()
        {
            foreach (var module in GetComponentsInChildren<HudModule>(true)) module.SplitStatic(staticCanvas);
            FitAspect();
        }

        void Update() => FitAspect();

        // 1920x1080 com match .5; abaixo de 16:9 (tablet) a largura manda, para os módulos do topo não se tocarem.
        void FitAspect()
        {
            if (!canvas || !scaler) return;
            var size = canvas.renderMode == RenderMode.ScreenSpaceOverlay || !canvas.worldCamera
                ? new Vector2(Screen.width, Screen.height) : new Vector2(canvas.worldCamera.pixelWidth, canvas.worldCamera.pixelHeight);
            float match = size.y > 0 && size.x / size.y < 1.7f ? 0f : .5f;
            if (!Mathf.Approximately(scaler.matchWidthOrHeight, match)) scaler.matchWidthOrHeight = match;
        }

        // Acompanha o canvas do jogo (nas capturas ele passa pela câmera).
        public void Follow(Canvas other)
        {
            if (!other || !canvas) return;
            if (canvas.worldCamera != other.worldCamera) canvas.worldCamera = other.worldCamera;
            if (canvas.renderMode != other.renderMode) canvas.renderMode = other.renderMode;
            if (!Mathf.Approximately(canvas.planeDistance, other.planeDistance)) canvas.planeDistance = other.planeDistance;
            if (canvas.sortingOrder != other.sortingOrder - 1) canvas.sortingOrder = other.sortingOrder - 1;
            FitAspect();
        }

        public void Show(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }
    }
}
