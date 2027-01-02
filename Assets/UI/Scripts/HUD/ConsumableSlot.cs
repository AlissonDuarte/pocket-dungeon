using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    public sealed class ConsumableSlot : MonoBehaviour
    {
        public HudAction action;
        public Image icon, cooldown;
        public TMP_Text count;
        public bool showCount = true;
        static readonly Color Empty = new(.42f, .42f, .46f, .8f);

        void OnEnable() { HudEvents.Stock[(int)action].Listen(SetCount); HudEvents.Cooldowns[(int)action].Listen(SetCooldown); }
        void OnDisable() { HudEvents.Stock[(int)action].Ignore(SetCount); HudEvents.Cooldowns[(int)action].Ignore(SetCooldown); }
        void SetCount(int value)
        {
            count.enabled = showCount;
            if (showCount) count.SetText("x{0}", value);
            icon.color = value > 0 ? Color.white : Empty;
        }
        void SetCooldown(HudCooldown c) => cooldown.fillAmount = c.Ratio;
    }
}
