using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    public sealed class HudDungeonHeader : HudModule
    {
        public TMP_Text place, objective;
        public Image progress;
        public GameObject objectivePanel, objectiveFrame;
        bool objectiveVisible, bossOpen;

        void OnEnable() { HudEvents.Place.Listen(SetPlace); HudEvents.Objective.Listen(SetObjective); }
        void OnDisable() { HudEvents.Place.Ignore(SetPlace); HudEvents.Objective.Ignore(SetObjective); }

        // Textos só mudam quando o lugar ou o objetivo muda, então montar a frase aqui não pesa no quadro.
        void SetPlace(HudPlace p)
        {
            string text = (p.title ?? "").ToUpper();
            if (p.rooms > 0) text += $"  ·  SALA {p.room}/{p.rooms}";
            if (p.wave > 0) text += $"  ·  ONDA {p.wave}";
            place.text = text;
        }

        void SetObjective(HudObjective o)
        {
            objectiveVisible = o.visible; Refresh();
            if (!o.visible) return;
            // O passo é o que importa na luta; o nome da missão fica na faixa de passo e no diário.
            string text = string.IsNullOrEmpty(o.text) ? o.title : o.text;
            if (o.goal > 0) text += $" <color=#F2C14E>({o.step}/{o.goal})</color>";
            if (o.meters >= 0) text += $"  <color=#8FD8F5>{o.meters} m</color>";
            objective.text = text;
            progress.fillAmount = o.goal > 0 ? Mathf.Clamp01((float)o.step / o.goal) : 0;
        }

        // Em luta de chefe a barra dele ocupa o lugar do objetivo.
        public void BossOpen(bool open) { if (bossOpen == open) return; bossOpen = open; Refresh(); }

        void Refresh()
        {
            bool on = objectiveVisible && !bossOpen;
            if (objectivePanel.activeSelf != on) objectivePanel.SetActive(on);
            if (objectiveFrame.activeSelf != on) objectiveFrame.SetActive(on);
        }
    }
}
