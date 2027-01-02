using UnityEngine;
using UnityEngine.EventSystems;

namespace PocketDungeon.Hud
{
    // Botão simples do HUD: só avisa qual ação foi tocada.
    public sealed class HudActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] HudAction action;
        public HudAction Action { get => action; set => action = value; }
        bool held;
        public void OnPointerDown(PointerEventData e) { held = true; HudEvents.RaisePressed(action, true); }
        public void OnPointerUp(PointerEventData e) { if (!held) return; held = false; HudEvents.RaisePressed(action, false); }
        void OnDisable() { if (!held) return; held = false; HudEvents.RaisePressed(action, false); }
    }
}
