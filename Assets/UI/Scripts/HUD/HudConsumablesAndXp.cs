using TMPro;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    public sealed class HudConsumablesAndXp : HudModule
    {
        public ConsumableSlot[] slots;
        public Image experience;
        public TMP_Text experienceText;

        void OnEnable() => HudEvents.Experience.Listen(SetExperience);
        void OnDisable() => HudEvents.Experience.Ignore(SetExperience);
        void SetExperience(HudGauge g)
        {
            experience.fillAmount = g.extra > 0 ? 1 : g.Ratio;
            if (g.extra > 0) experienceText.SetText("EXP: MÁX"); // extra: nível máximo
            else experienceText.SetText("EXP: {0}%", UnityEngine.Mathf.FloorToInt(g.Ratio * 100));
        }
    }
}
