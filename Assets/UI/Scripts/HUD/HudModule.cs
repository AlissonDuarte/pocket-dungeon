using UnityEngine;

namespace PocketDungeon.Hud
{
    // Cada módulo é um prefab próprio. A parte parada vai para HUD_StaticCanvas; o resto fica em HUD_DynamicCanvas.
    public abstract class HudModule : MonoBehaviour
    {
        [SerializeField] RectTransform staticPart;
        public RectTransform StaticPart { get => staticPart; set => staticPart = value; }

        public void SplitStatic(RectTransform staticCanvas)
        {
            if (!staticPart || staticPart.parent == staticCanvas) return;
            staticPart.SetParent(staticCanvas, false);
        }
    }
}
