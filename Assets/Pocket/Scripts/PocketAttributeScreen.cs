using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Atributos em duas abas (Base e Elemental). Os pontos ficam pendentes até confirmar.
    public sealed partial class PocketGame
    {
        readonly int[] pendingPoints = new int[PocketTree.AttrCount];
        int attributeTab;
        readonly string[] shownStats = new string[4];

        int FreePoints => journal.attributesFree - pendingPoints.Sum();

        void AddPending(int attr, int amount)
        {
            amount = Mathf.Min(amount, FreePoints);
            if (amount > 0) pendingPoints[attr] += amount;
        }

        void ConfirmPoints()
        {
            for (int i = 0; i < pendingPoints.Length; i++)
            {
                journal.attributes[i] += pendingPoints[i];
                journal.attributesFree -= pendingPoints[i];
                pendingPoints[i] = 0;
            }
            if (SavingAllowed) journal.Write();
        }

        void RefundPoints()
        {
            Array.Clear(pendingPoints, 0, pendingPoints.Length);
            for (int i = 0; i < journal.attributes.Length; i++) { journal.attributesFree += journal.attributes[i]; journal.attributes[i] = 0; }
            if (SavingAllowed) journal.Write();
        }

        // Vida, dano físico, crítico e magia; com os pendentes, soma só durante a conta.
        float[] SheetStats(bool withPending)
        {
            if (withPending) for (int i = 0; i < pendingPoints.Length; i++) journal.attributes[i] += pendingPoints[i];
            var stats = new[] { EffMaxHealth(true), EffDamage(true) * Scale(PocketTree.For, true), EffCrit(true), EffMagic(true) };
            if (withPending) for (int i = 0; i < pendingPoints.Length; i++) journal.attributes[i] -= pendingPoints[i];
            return stats;
        }

        void DrawStatusPoints() => DrawStatusPoints(-1, 0);

        void DrawStatusPoints(int touched, int amount)
        {
            ClearUI();
            Frost();
            var root = Stage("atributos", out float w, out float h);
            void Leave() { Array.Clear(pendingPoints, 0, pendingPoints.Length); DrawBuild(); }
            int free = FreePoints, waiting = pendingPoints.Sum();

            BackButton(root, Leave);
            Label("ATRIBUTOS", root, 176, 0, 290, 46, 34, parchment, true);
            Label($"+{PocketTree.PointsPerLevel} por nível", root, 178, 48, 240, 28, 19, SoftInk, true);
            const float undo = 236;
            float pillW = Mathf.Min(460, w - 470 - undo - 20);
            var pill = Fill(root, 470, 10, pillW, 62, free > 0 ? GoldFill : OffFill, 0, 1, Pill);
            var pillText = Fit(Label($"{free} {(free == 1 ? "PONTO" : "PONTOS")} PARA DISTRIBUIR", pill.transform, 16, 0, pillW - 32, 60, 23, free > 0 ? Dark : SoftInk, true, true), 14);
            if (free > 0) Plain(pillText);
            bool spent = journal.attributes.Sum() + waiting > 0;
            Secondary("Redistribuir", root, w - undo, 4, undo, 76, () => { RefundPoints(); DrawStatusPoints(); }, 21, TurnIcon, spent);

            // Segunda linha: abas e os quatro números que mudam.
            const float tabsY = 92, tabsH = 70;
            float tabsW = Mathf.Min(460, w * .32f);
            Tabs("abas-atributos", root, 0, tabsY, tabsW, tabsH, new[] { "Base", "Elemental" }, attributeTab, i => { attributeTab = i; DrawStatusPoints(); }, 130, 22);
            DrawStatBadges(root, tabsW + 16, tabsY + 3, w - tabsW - 16, 64);

            const float foot = 84, listY = tabsY + tabsH + 14, gap = 12;
            float cardH = Mathf.Min(150, (h - listY - foot - 14 - gap * 3) / 4);
            // Deslizar para o lado também troca de aba.
            var swipe = Fill(root, 0, listY, w, cardH * 4 + gap * 3, new Color(0, 0, 0, 0));
            swipe.raycastTarget = true;
            BindPointer(swipe.gameObject, _ => { }, e =>
            {
                var move = e.position - e.pressPosition;
                if (Mathf.Abs(move.x) < Screen.width * .08f || Mathf.Abs(move.x) < Mathf.Abs(move.y)) return;
                int wanted = move.x < 0 ? 1 : 0;
                if (wanted == attributeTab) return;
                attributeTab = wanted; Sfx("ui_page", .7f); DrawStatusPoints();
            }, _ => { });
            for (int k = 0; k < 4; k++)
                DrawAttributeCard(root, attributeTab * 4 + k, 0, listY + k * (cardH + gap), w, cardH, touched, amount);

            float footY = h - foot;
            float goW = Mathf.Min(460, w * .42f);
            for (int i = 0; i < 2; i++) Fill(root, 6 + i * 30, footY + 32, 18, 18, i == attributeTab ? Ink("F2C25C") : new Color(.45f, .42f, .54f), 0, 1, Disc);
            Fit(Label(attributeTab == 0 ? "Deslize para ver atributos elementais" : "Deslize para ver atributos base", root, 74, footY + 20, w - goW - 100, 44, 20, SoftInk), 14);
            Primary(waiting > 0 ? $"Confirmar (+{waiting})" : "Confirmar", root, w - goW, footY, goW, foot, () =>
            {
                ConfirmPoints(); Sfx("ui_upgrade_choice", .8f); DrawStatusPoints();
            }, size: 27, icon: CheckIcon, on: waiting > 0);
        }

        void DrawStatBadges(RectTransform root, float x, float y, float w, float h)
        {
            var now = SheetStats(false); var next = SheetStats(true);
            string Show(int i, float v) => i == 0 ? $"{v:0}" : i == 1 ? $"{v:0.0}" : i == 2 ? $"{v * 100:0.#}%" : $"{v:0.00}x";
            var icons = new[] { HeartIcon, SwordIcon, AimIcon, SparkIcon };
            var tones = new[] { Ink("F0666C"), Ink("E3B57E"), Ink("FFCB4D"), Ink("86B6FF") };
            string[] names = { "Vida", "Dano", "Crít.", "Magia" };
            float each = Mathf.Min(310, (w - 30) / 4), left = x + w - each * 4 - 30;
            for (int i = 0; i < 4; i++)
            {
                string from = Show(i, now[i]), to = Show(i, next[i]);
                bool grows = from != to;
                var chip = Chip(root, left + i * (each + 10), y, each, h, icons[i], tones[i],
                    grows ? $"{from} › {to}" : $"{names[i]} {from}", 22, grows ? Gain : parchment);
                if (grows && shownStats[i] != to) PocketTween.Flash(chip.GetComponentInChildren<Text>(), Color.white);
                shownStats[i] = to;
            }
        }

        void DrawAttributeCard(RectTransform root, int id, float x, float y, float w, float h, int touched, int amount)
        {
            int plus = pendingPoints[id], bonus = EquipAttr(id, true), total = EffAttr(id, true), then = total + plus;
            var tone = Ink(PocketTree.AttrColors[id]);
            var card = CardBox(root, x, y, w, h);
            var body = card.transform;
            float mid = h * .5f;
            Medal(body, 14, mid - 38, 76, tone, StoreIcon("attr_" + id));
            Fit(Label(PocketTree.AttrNames[id].ToUpperInvariant(), body, 104, mid - 40, 226, 42, 25, Color.Lerp(tone, Color.white, .25f), true), 16);
            Fit(Label(PocketTree.AttrPerPoint[id], body, 104, mid + 2, 236, 30, 18, SoftInk), 13);

            var value = Fit(Label(plus > 0 ? $"{total} <color=#78ED80>(+{plus})</color>" : total.ToString(), body, 346, mid - 30, 130, 44, 34, parchment, true), 18);
            value.alignment = TextAnchor.MiddleCenter;
            if (bonus > 0) Label($"{bonus} do equipamento", body, 336, mid + 14, 150, 24, 14, golden, false, true);

            // Barra até o marco 20: cor do atributo, pendente em verde e equipamento em dourado.
            const float button = Touch + 4, space = 18;
            float buttonsX = w - button * 2 - space - 16, barX = 500, barW = buttonsX - barX - 34;
            float barY = mid + 22;
            float Span(int points) => barW * Mathf.Clamp01(points / (float)PocketTree.SecondPassive);
            var rail = Fill(body, barX, barY, barW, 14, new Color(.04f, .03f, .07f, 1), 0, 1, Pill);
            if (then > 0) Fill(rail.transform, 0, 0, Mathf.Max(14, Span(then)), 14, plus > 0 ? Gain : Ink("FFD66B"), 0, 1, Pill);
            if (total > 0) Fill(rail.transform, 0, 0, Mathf.Max(14, Span(total)), 14, bonus > 0 ? Ink("FFD66B") : tone, 0, 1, Pill);
            if (bonus > 0 && total > bonus) Fill(rail.transform, 0, 0, Mathf.Max(14, Span(total - bonus)), 14, tone, 0, 1, Pill);
            for (int k = 0; k < 2; k++)
            {
                int goal = k == 0 ? PocketTree.FirstPassive : PocketTree.SecondPassive;
                bool active = then >= goal;
                float spot = barX + Span(goal);
                if (active) Piece("Brilho", body, Vector2.zero, 44, new Color(1f, .80f, .35f, .30f), Disc).rectTransform.Place(spot - 22, barY - 15);
                Fill(body, spot - 14, barY - 7, 28, 28, active ? Ink("FFD66B") : Ink("8A80A0"), 0, 1, Disc);
                if (active) Fill(body, spot - 9, barY - 2, 18, 18, Dark, 0, 1, CheckIcon);
                var text = Fit(Label($"[{goal}] {PocketTree.AttrPassives[id, k]}", body, spot - barW * .5f + 10, mid - 44, barW * .5f + 4, 52, 20, active ? Ink("FFD66B") : SoftInk, active), 14);
                text.alignment = TextAnchor.MiddleRight;
                if (active && id == touched && then - amount < goal) PocketTween.Flash(text, Color.white);
            }

            bool can = FreePoints > 0;
            var one = Primary("+1", body, buttonsX, mid - button * .5f, button, button, () => { AddPending(id, 1); DrawStatusPoints(id, 1); }, size: 32, on: can);
            var five = Secondary("+5", body, buttonsX + button + space, mid - button * .5f, button, button, () => { AddPending(id, 5); DrawStatusPoints(id, 5); }, 28, on: can);
            if (id == touched) PocketTween.Punch((RectTransform)(amount == 1 ? one : five).transform);
        }
    }

    static class PocketRects
    {
        public static void Place(this RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
        }
    }
}
