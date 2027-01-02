using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    public sealed class SkillButton : MonoBehaviour
    {
        public HudAction action;
        public RectTransform visual;
        public GameObject body;           // some quando o espaço está vazio
        public Image back, icon, frame, overlay, glowReady, glowActive;
        public TMP_Text timer, label;
        public bool glowWhenReady = true;
        int shownTime = int.MinValue; bool ready, active, primed; float flash;
        static readonly Color Dim = new(.62f, .60f, .66f, 1f), NoMana = new(.42f, .52f, .86f, .85f), ManaText = new(.56f, .76f, 1f);

        void OnEnable() { primed = false; flash = 0; HudEvents.Skills[(int)action].Listen(SetSkill); HudEvents.Cooldowns[(int)action].Listen(SetCooldown); }
        void OnDisable() { HudEvents.Skills[(int)action].Ignore(SetSkill); HudEvents.Cooldowns[(int)action].Ignore(SetCooldown); }

        public void SetSkill(HudSkill s)
        {
            if (body.activeSelf != s.visible) body.SetActive(s.visible);
            if (!s.visible) return;
            if (back) { back.enabled = !s.painted; back.color = s.tint; }
            if (s.icon)
            {
                icon.sprite = s.icon;
                if (back) icon.rectTransform.sizeDelta = Vector2.one * (s.painted ? 104 : 78);
            }
            if (label) label.text = s.label;
        }

        public void SetCooldown(HudCooldown c)
        {
            bool now = c.left <= 0 && !c.blocked;
            if (now && !ready && primed) flash = 1;
            ready = now; active = c.active; primed = true;
            overlay.fillAmount = c.blocked && c.left <= 0 ? 0 : c.Ratio;
            icon.color = c.left > 0 ? Dim : c.blocked ? NoMana : Color.white;
            int time = c.left > .05f ? Mathf.CeilToInt(c.left) : c.blocked && c.cost > 0 ? -c.cost : 0;
            if (time != shownTime && timer)
            {
                shownTime = time;
                timer.enabled = time != 0;
                timer.color = time < 0 ? ManaText : Color.white;
                if (time > 0) timer.SetText("{0}s", time); else if (time < 0) timer.SetText("{0} MP", -time);
            }
            bool gold = ready && glowWhenReady && !active;
            if (glowReady.enabled != gold) glowReady.enabled = gold;
            if (glowActive.enabled != active) glowActive.enabled = active;
            Pulse();
        }

        void Update() { if (flash > 0) flash = Mathf.Max(0, flash - Time.unscaledDeltaTime * 1.6f); if (glowReady.enabled || glowActive.enabled) Pulse(); }

        // Só muda o alfa do renderizador: o brilho pulsa sem refazer a malha do canvas.
        void Pulse()
        {
            float wave = Mathf.Sin(Time.unscaledTime * 4.4f + (int)action);
            glowReady.canvasRenderer.SetAlpha(Mathf.Lerp(.5f + wave * .16f, 1f, flash));
            glowActive.canvasRenderer.SetAlpha(.86f + wave * .14f);
        }
    }
}
