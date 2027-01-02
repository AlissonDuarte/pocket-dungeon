using TMPro;
using UnityEngine;

namespace PocketDungeon.Hud
{
    public sealed class HudMovementControls : HudModule
    {
        public VirtualJoystick joystick;
        public TMP_Text shortcut;
        public CanvasGroup shortcutGroup;
        public UnityEngine.UI.Image shortcutCooldown;

        void OnEnable() { HudEvents.Stock[(int)HudAction.PotionLife].Listen(SetPotions); HudEvents.Cooldowns[(int)HudAction.PotionLife].Listen(SetCooldown); }
        void OnDisable() { HudEvents.Stock[(int)HudAction.PotionLife].Ignore(SetPotions); HudEvents.Cooldowns[(int)HudAction.PotionLife].Ignore(SetCooldown); }
        void SetPotions(int count) { shortcut.SetText("Poção de Vida ({0})", count); shortcutGroup.alpha = count > 0 ? 1 : .55f; }
        void SetCooldown(HudCooldown c) => shortcutCooldown.fillAmount = c.Ratio;
    }
}
