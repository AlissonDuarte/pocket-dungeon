using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    // Área de toque invisível: recebe o dedo sem desenhar nada (sem sobrepintura). Opcionalmente circular.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HitArea : Graphic, ICanvasRaycastFilter
    {
        [SerializeField] bool round = true;
        public bool Round { get => round; set => round = value; }
        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();
        public bool IsRaycastLocationValid(Vector2 screen, Camera cam)
        {
            if (!round) return true;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, cam, out var p);
            var r = rectTransform.rect;
            return (p - r.center).sqrMagnitude <= r.width * r.width * .25f;
        }
    }
}
