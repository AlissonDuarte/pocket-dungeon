using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Grimórios: grade de 3 colunas à esquerda; detalhe e os 4 botões de combate à direita.
    public sealed partial class PocketGame
    {
        public void DrawBuild()
        {
            ClearUI();
            Frost();
            var state = TreeState;
            if (treeSchool < 0) treeSchool = state.bar.Count > 0 ? (int)PocketTree.All[state.bar[0]].school : 0;
            var list = PocketTree.All.Where(p => (int)p.school == treeSchool).OrderBy(p => p.price).ToList();
            if (SelectedNode < 0) treeSelected = "t:" + (list.FirstOrDefault(p => state.Has(p.index)) ?? list.FirstOrDefault(p => p.Meets(EffAttrs(hub: true))) ?? list[0]).index;

            var root = Stage("grimorios", out float w, out float h);
            BackButton(root, DrawHub);
            Label("GRIMÓRIOS", root, 176, 0, 360, 46, 34, parchment, true);
            Label($"Nv. {journal.level} · {journal.gold} ouro", root, 178, 48, 360, 28, 20, golden, true);
            int free = journal.attributesFree;
            const float goW = 300;
            if (free > 0)
            {
                var go = Primary($"Atributos ({free})", root, w - goW, 4, goW, 76, DrawStatusPoints, size: 24);
                Badge(go.transform, goW - 30, -4, free);
            }
            else Secondary("Atributos", root, w - goW, 4, goW, 76, DrawStatusPoints, 24);

            const float top = 94, gap = 18;
            float left = (w - gap) * .6f, right = w - gap - left, room = h - top;
            DrawGrimoireGrid(root, state, list, 0, top, left, room);
            bool tall = right < 600;
            float slots = tall ? 232 : 164;
            DrawGrimoireDetail(root, state, w - right, top, right, room - slots - 14);
            DrawCombatSlots(root, state, w - right, h - slots, right, slots, tall);
        }

        void DrawGrimoireGrid(RectTransform root, PocketTree.State state, System.Collections.Generic.List<PocketTree.Power> list, float x, float y, float w, float h)
        {
            const float tabsH = 70;
            Tabs("escolas", root, x, y, w, tabsH, PocketTree.SchoolNames, treeSchool, i => { treeSchool = i; treeSelected = ""; scrollSpots.Remove("grimorios"); DrawBuild(); },
                140, 20, i => Ink(PocketTree.SchoolColors[i]));

            const float gap = 14, high = 238;
            float gridY = y + tabsH + 12, gridH = h - tabsH - 12, cardW = (w - gap * 2 - 14) / 3;
            int rows = (list.Count + 2) / 3;
            var grid = ScrollArea("grimorios", root, x, gridY, w, gridH, w, rows * (high + gap) - gap);
            var attr = EffAttrs(hub: true);
            var tint = Ink(PocketTree.SchoolColors[treeSchool]);
            for (int i = 0; i < list.Count; i++)
            {
                var power = list[i];
                int node = power.index;
                bool picked = SelectedNode == node, owned = OwnsBook(node), met = power.Meets(attr);
                int slot = state.bar.IndexOf(node) >= 0 ? state.bar.IndexOf(node) : state.locked.IndexOf(node) >= 0 ? state.bar.Count + state.locked.IndexOf(node) : -1;
                var card = CardBox(grid, i % 3 * (cardW + gap), i / 3 * (high + gap), cardW, high, picked, picked ? Color.Lerp(CardInk, tint, .26f) : null);
                var body = card.transform;
                Fit(Titled(Label(power.name, body, 12, 8, cardW - 24, 44, 21, met ? parchment : SoftInk, true, true)), 14);
                // Bloqueado: a arte perde a cor; o cadeado fica pequeno no canto.
                var art = Fill(body, (cardW - 116) * .5f, 56, 116, 116, met ? Color.white : new Color(.45f, .43f, .52f), 0, 1, SpellIconSprite(FindSpellEntry("t:" + node)));
                art.preserveAspect = true;
                if (!met) Fill(body, cardW - 42, 58, 24, 24, new Color(.66f, .58f, .44f, .85f), 0, 1, LockIcon).preserveAspect = true;
                string need = power.Requirement();
                bool price = met && !owned && BookPrice(node) > 0;
                string foot = price ? $"{power.price} ouro" : met ? slot >= 0 ? "Equipado" : owned ? "Seu" : "Grátis" : need;
                Chip(body, 12, high - 54, cardW - 24, 42, price ? CoinIcon : null, Ink("FFCB4D"), foot, 18,
                    price ? golden : !met ? new Color(.93f, .68f, .62f) : slot >= 0 ? Gain : SoftInk);
                if (slot >= 0)
                {
                    var mark = Medal(body, 10, 56, 42, Ink("FFD66B"), null);
                    Label((slot + 1).ToString(), mark.transform, 0, 0, 42, 41, 21, Ink("FFE9A8"), true, true);
                }
                Tap(card, () => { treeSelected = "t:" + node; DrawBuild(); });
            }
        }

        void DrawGrimoireDetail(RectTransform root, PocketTree.State state, float x, float y, float w, float h)
        {
            int n = SelectedNode;
            var power = PocketTree.All[n];
            var attr = EffAttrs(hub: true);
            bool on = state.Has(n), owned = OwnsBook(n), met = power.Meets(attr), upgraded = OwnsUpgrade(n);
            var panel = CardBox(root, x, y, w, h, true, BoardInk);
            panel.raycastTarget = true;
            var body = panel.transform;
            const float pad = 20;
            float inner = w - pad * 2;

            Fill(body, pad, 16, 76, 76, Color.white, 0, 1, SpellIconSprite(FindSpellEntry("t:" + n))).preserveAspect = true;
            Fit(Titled(Label(power.name, body, pad + 90, 12, inner - 90, 46, 29, parchment, true)), 18);
            Fit(Label($"{power.tag} · recarga {power.cooldown * (1f - state.bonus.cooldown):0.#} s", body, pad + 90, 58, inner - 90, 30, 19, Color.Lerp(Ink(power.Color), Color.white, .2f), true), 13);

            // Botões no rodapé do painel.
            const float cta = Touch;
            float ctaY = h - 16 - cta;
            bool room = state.Equipped < PocketTree.MaxButtons;
            bool short1 = !owned && journal.gold < BookPrice(n);
            bool sell = owned && !upgraded;
            float ctaW = sell ? (inner - 12) * .5f : inner;
            void Use()
            {
                if (on) RemovePower(n);
                else if (!OwnsBook(n)) { if (BuyBook(n)) EquipPower(n); }
                else EquipPower(n);
                DrawBuild();
            }
            if (on) Secondary("Desequipar", body, pad, ctaY, ctaW, cta, Use, 23);
            else
            {
                string text = !met ? "FALTAM ATRIBUTOS" : !owned ? BookPrice(n) == 0 ? "PEGAR" : $"COMPRAR · {power.price}" : room ? "EQUIPAR" : "BOTÕES CHEIOS";
                var buy = Primary(text, body, pad, ctaY, ctaW, cta, Use, size: 25, icon: met && !owned && BookPrice(n) > 0 ? CoinIcon : null, on: met && (owned ? room : !short1));
                if (met && short1) buy.GetComponentInChildren<Text>().color = Warn;
            }
            if (sell)
            {
                bool rich = journal.gold >= UpgradePrice(n);
                var up = Secondary(UpgradePrice(n) == 0 ? "Liberar melhoria" : $"Melhoria · {power.UpgradePrice}", body, pad + ctaW + 12, ctaY, ctaW, cta,
                    () => { BuyUpgrade(n); DrawBuild(); }, 21, UpgradePrice(n) == 0 ? null : CoinIcon, rich, Ink(power.Color));
                if (!rich) up.GetComponentInChildren<Text>().color = Warn;
            }

            // Dois caminhos da melhoria.
            float pathH = Mathf.Clamp(h * .34f, 138, 210), pathY = ctaY - 12 - pathH;
            int chosen = PathOf(n);
            for (int i = 0; i < 2; i++)
            {
                int path = i + 1;
                bool taken = upgraded && chosen == path;
                float boxW = (inner - 12) * .5f;
                var box = CardBox(body, pad + i * (boxW + 12), pathY, boxW, pathH, taken, taken ? Color.Lerp(CardInk, Ink(power.Color), .32f) : new Color(.14f, .12f, .20f, .95f));
                Fit(Label(power.pathName[i], box.transform, 12, 8, boxW - 24, 34, 20, upgraded ? Color.white : SoftInk, true, true), 14);
                Fit(Label(power.pathDesc[i], box.transform, 12, 44, boxW - 24, pathH - 52, 18, upgraded ? parchment : SoftInk, false, true), 12);
                if (upgraded) Tap(box, () => { UpgradePower(n, path); DrawBuild(); });
            }
            string head = upgraded ? chosen == 0 ? "MELHORIA · escolha um caminho" : "MELHORIA · toque para trocar" : UpgradePrice(n) == 0 ? "MELHORIA · 2 caminhos" : $"MELHORIA · 2 caminhos · {power.UpgradePrice} ouro";
            Fit(Label(head, body, pad, pathY - 32, inner, 28, 17, golden, true), 12);

            // Requisitos logo acima da melhoria e o texto no que sobrar.
            var needs = Enumerable.Range(0, PocketTree.AttrCount).Where(i => power.need[i] > 0).ToList();
            float needY = pathY - 68;
            for (int k = 0; k < needs.Count; k++)
            {
                int i = needs[k];
                bool ok = attr[i] >= power.need[i];
                float each = inner / needs.Count;
                Fit(Label($"{PocketTree.AttrNames[i]} {attr[i]}/{power.need[i]}", body, pad + k * each + 26, needY, each - 30, 28, 18, ok ? Gain : Warn, true), 12);
                Fill(body, pad + k * each, needY + 5, 18, 18, ok ? Gain : Warn, 0, 1, ok ? CheckIcon : LockIcon).preserveAspect = true;
            }
            var desc = Fit(Label(power.desc, body, pad, 98, inner, needY - 102, 21, parchment), 14);
            desc.alignment = TextAnchor.UpperLeft;
        }

        void DrawCombatSlots(RectTransform root, PocketTree.State state, float x, float y, float w, float h, bool tall)
        {
            var panel = CardBox(root, x, y, w, h, false, BoardInk);
            panel.raycastTarget = true;
            var body = panel.transform;
            Label($"BOTÕES DE COMBATE ({state.Equipped}/{PocketTree.MaxButtons})", body, 20, 8, w - 40, 32, 19, golden, true);
            var equipped = state.bar.Concat(state.locked).ToList();
            const float size = 96;
            float gap = Mathf.Min(24, ((tall ? w : w - 220) - 40 - size * 4) / 3);
            for (int i = 0; i < PocketTree.MaxButtons; i++)
            {
                bool used = i < equipped.Count, locked = used && i >= state.bar.Count;
                var entry = used ? FindSpellEntry("t:" + equipped[i]) : null;
                var ring = used && !locked ? Color.Lerp(Ink("D8A446"), Ink(entry.tint), .45f) : Ink("4A4258");
                var chip = Medal(body, 20 + i * (size + gap), 48, size, ring, used ? SpellIconSprite(entry) : null);
                if (!used) Label((i + 1).ToString(), chip.transform, 0, 0, size, size, 30, new Color(.52f, .48f, .62f), true, true);
                if (locked) Fill(chip.transform, size * .5f - 15, size * .5f - 15, 30, 30, new Color(.85f, .74f, .52f), 0, 1, LockIcon).preserveAspect = true;
                if (!used) continue;
                int node = equipped[i];
                Tap(chip, () => { treeSelected = "t:" + node; treeSchool = (int)PocketTree.All[node].school; DrawBuild(); });
            }
            void Strip() { SaveBuild(BuildEntries.Where(e => e.Contains(":"))); DrawBuild(); }
            if (tall) Secondary("Desequipar tudo", body, 20, h - 78, w - 40, 64, Strip, 20, on: state.Equipped > 0);
            else Secondary("Desequipar\ntudo", body, w - 200, 56, 180, 80, Strip, 20, on: state.Equipped > 0);
        }
    }
}
