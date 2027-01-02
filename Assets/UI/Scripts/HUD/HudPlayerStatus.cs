using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    public sealed class HudPlayerStatus : HudModule
    {
        public Image health, healthGhost, mana, shield, charge, chargeReady, manaCover;
        public TMP_Text healthText, manaText, level;
        public RectTransform lifeRoom;
        public BuffIcon[] buffs;
        Action<HudBuff>[] buffHandlers;
        float target = 1, ghost = 1;
        bool full;

        void Awake()
        {
            buffHandlers = new Action<HudBuff>[buffs.Length];
            for (int i = 0; i < buffs.Length; i++) { buffs[i].Show(default); buffHandlers[i] = buffs[i].Show; }
        }

        void OnEnable()
        {
            HudEvents.Health.Listen(SetHealth); HudEvents.Mana.Listen(SetMana); HudEvents.Level.Listen(SetLevel); HudEvents.Charge.Listen(SetCharge);
            for (int i = 0; i < buffs.Length; i++) HudEvents.Buffs[i].Listen(buffHandlers[i]);
            ghost = target; healthGhost.fillAmount = ghost;
        }
        void OnDisable()
        {
            HudEvents.Health.Ignore(SetHealth); HudEvents.Mana.Ignore(SetMana); HudEvents.Level.Ignore(SetLevel); HudEvents.Charge.Ignore(SetCharge);
            for (int i = 0; i < buffs.Length; i++) HudEvents.Buffs[i].Ignore(buffHandlers[i]);
        }

        void SetHealth(HudGauge g)
        {
            target = g.Ratio; health.fillAmount = target;
            if (ghost < target) { ghost = target; healthGhost.fillAmount = ghost; }
            shield.fillAmount = g.max > 0 ? Mathf.Clamp01((float)g.extra / g.max) : 0;
            shield.enabled = g.extra > 0;
            if (g.extra > 0) healthText.SetText("{0} / {1} HP  +{2}", g.value, g.max, g.extra);
            else healthText.SetText("{0} / {1} HP", g.value, g.max);
        }

        void SetMana(HudGauge g)
        {
            if (mana.gameObject.activeSelf != g.visible) { mana.gameObject.SetActive(g.visible); manaText.gameObject.SetActive(g.visible); }
            if (!g.visible) return;
            mana.fillAmount = g.Ratio;
            mana.color = g.extra > 0 ? new Color(1f, .55f, .55f) : Color.white; // extra: aviso de mana insuficiente
            manaText.SetText("{0} / {1} MP", g.value, g.max);
        }

        void SetLevel(int value) => level.SetText("{0}", value);

        void SetCharge(HudGauge g)
        {
            charge.fillAmount = g.Ratio;
            full = g.value >= g.max && g.max > 0;
            chargeReady.enabled = full;
        }

        void Update()
        {
            if (ghost > target)
            {
                ghost = Mathf.MoveTowards(ghost, target, Time.unscaledDeltaTime * .55f);
                healthGhost.fillAmount = ghost;
            }
            if (full) chargeReady.canvasRenderer.SetAlpha(.62f + .38f * Mathf.Sin(Time.unscaledTime * 5f));
        }
    }
}
