using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Loja de grimórios à esquerda; detalhe, melhorias e os 4 botões à direita.
    public sealed partial class PocketGame
    {
        string treeSelected = "";
        int treeSchool = -1;

        const float TreeW = 1000f, TreeH = 800f;

        PocketTree.State TreeState => PocketTree.Read(journal.build, EffAttrs(hub: true));

        void SaveBuild(IEnumerable<string> entries)
        {
            journal.build = entries.ToArray();
            if (SavingAllowed) journal.Write();
            SyncRunSpellSlots();
        }

        string[] BuildEntries => journal.build ?? Array.Empty<string>();

        bool OwnsBook(int node) => journal.books != null && journal.books.Contains(PocketTree.All[node].id);
        bool OwnsUpgrade(int node) => journal.books != null && journal.books.Contains(PocketTree.All[node].id + "+");
        int BookPrice(int node) => FreeArsenalTest ? 0 : PocketTree.All[node].price;
        int UpgradePrice(int node) => FreeArsenalTest ? 0 : PocketTree.All[node].UpgradePrice;

        bool Pay(int price, string entry)
        {
            if (journal.gold < price) return false;
            journal.gold -= price;
            journal.books = (journal.books ?? Array.Empty<string>()).Append(entry).ToArray();
            if (SavingAllowed) journal.Write();
            return true;
        }

        // Compra permanente; só quem atende o requisito leva.
        bool BuyBook(int node) => !OwnsBook(node) && PocketTree.All[node].Meets(EffAttrs(hub: true))
            && Pay(BookPrice(node), PocketTree.All[node].id);

        bool BuyUpgrade(int node) => OwnsBook(node) && !OwnsUpgrade(node) && Pay(UpgradePrice(node), PocketTree.All[node].id + "+");

        bool EquipPower(int node)
        {
            var state = TreeState;
            if (!OwnsBook(node) || state.Has(node) || state.Equipped >= PocketTree.MaxButtons
                || !PocketTree.All[node].Meets(EffAttrs(hub: true))) return false;
            SaveBuild(BuildEntries.Append(PocketTree.All[node].id));
            return true;
        }

        void RemovePower(int node)
        {
            string id = PocketTree.All[node].id;
            SaveBuild(BuildEntries.Where(e => e != id));
        }

        int PathOf(int node)
        {
            string prefix = PocketTree.All[node].id + ":";
            var entry = BuildEntries.LastOrDefault(e => e.StartsWith(prefix));
            return entry == null ? 0 : entry.EndsWith(":2") ? 2 : 1;
        }

        bool UpgradePower(int node, int path)
        {
            if (!OwnsUpgrade(node)) return false;
            string id = PocketTree.All[node].id;
            SaveBuild(BuildEntries.Where(e => !e.StartsWith(id + ":")).Append(id + ":" + path));
            return true;
        }

        int SelectedNode => treeSelected.StartsWith("t:") && int.TryParse(treeSelected.Substring(2), out int n)
            && n >= 0 && n < PocketTree.All.Length ? n : -1;

        public void DrawBuild()
        {
            ClearUI();
            Canvas.ForceUpdateCanvases();
            var state = TreeState;
            float width = ui.rect.width > 100 ? ui.rect.width : 1600f, height = ui.rect.height > 100 ? ui.rect.height : 900f;
            GetHudSafeInsets(out float safeL, out float safeR, out float safeB, out float safeT);

            var back = Fill(ui, 0, 0, 0, 0, Ink("14111A"));
            back.raycastTarget = true;
            back.rectTransform.anchorMin = Vector2.zero; back.rectTransform.anchorMax = Vector2.one;
            back.rectTransform.offsetMin = back.rectTransform.offsetMax = Vector2.zero;

            const float side = 540f;
            float areaH = height - safeT - safeB - 12f;
            float sideScale = Mathf.Min(1f, areaH / 880f);
            float areaW = width - side * sideScale - safeL - safeR - 28f;
            float fit = Mathf.Min(areaW / TreeW, areaH / TreeH);
            DrawGrimoireShop(state, safeL + 8f + Mathf.Max(0, (areaW - TreeW * fit) * .5f), safeT + 6f + Mathf.Max(0, (areaH - TreeH * fit) * .5f), fit);

            var panel = R("Ficha", ui, width - safeR - side * sideScale - 8f, safeT + 6f, side, 880f);
            panel.localScale = Vector3.one * sideScale;
            DrawBuildSheet(panel, state);
        }

        void DrawGrimoireShop(PocketTree.State state, float x, float y, float scale)
        {
            if (treeSchool < 0) treeSchool = state.bar.Count > 0 ? (int)PocketTree.All[state.bar[0]].school : 0;
            var attr = EffAttrs(hub: true);

            var root = R("Grimorios", ui, x, y, TreeW, TreeH);
            root.localScale = Vector3.one * scale;

            for (int s = 0; s < PocketTree.SchoolNames.Length; s++)
            {
                int school = s;
                Color color = Ink(PocketTree.SchoolColors[s]);
                bool open = s == treeSchool;
                var tab = Fill(root, s * 143f, 0, 138, 66, open ? Color.Lerp(Ink("1D1926"), color, .42f) : Ink("1D1926"), 0, 1, Card);
                tab.raycastTarget = true;
                Decorate(tab);
                Titled(Label(PocketTree.SchoolNames[s], tab.transform, 4, 8, 130, 50, 21, open ? Color.white : color, true, true)).raycastTarget = false;
                var button = tab.gameObject.AddComponent<Button>();
                button.targetGraphic = tab;
                button.onClick.AddListener(() =>
                {
                    Sfx("ui_button", .55f, .98f, 1.03f);
                    treeSchool = school; treeSelected = ""; DrawBuild();
                });
            }

            var list = PocketTree.All.Where(p => (int)p.school == treeSchool).OrderBy(p => p.price).ToList();
            var tint = Ink(PocketTree.SchoolColors[treeSchool]);
            for (int i = 0; i < list.Count; i++)
            {
                var power = list[i];
                int node = power.index;
                bool on = state.Has(node), picked = SelectedNode == node, owned = OwnsBook(node), met = power.Meets(attr);
                float left = i % 4 * 252f, top = 80 + i / 4 * 236f;
                // Selecionado = moldura branca e fundo tingido. Equipado = medalha com o número do botão.
                int slot = state.bar.IndexOf(node) >= 0 ? state.bar.IndexOf(node) : state.locked.IndexOf(node) >= 0 ? state.bar.Count + state.locked.IndexOf(node) : -1;
                var edge = Fill(root, left, top, 244, 224, picked ? Color.white : on ? Ink("B98A45") : Ink("2B2438"), 0, 1, Card);
                edge.raycastTarget = true;
                float line = picked ? 6 : 3;
                var face = Fill(edge.transform, line, line, 244 - line * 2, 224 - line * 2, picked ? Color.Lerp(Ink("221D2E"), tint, .38f) : Ink("221D2E"), 0, 1, Card);
                face.raycastTarget = false;
                Decorate(face, 18f);
                var icon = Fill(face.transform, 74 - line + 4, 10, 88, 88, met ? Color.white : new Color(.42f, .4f, .48f), 0, 1, SpellIconSprite(FindSpellEntry("t:" + node)));
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var title = Titled(Label(power.name, face.transform, 10 - line, 102, 232, 48, 19, parchment, true, true));
                title.resizeTextForBestFit = true; title.resizeTextMinSize = 14; title.resizeTextMaxSize = 19;
                Label(power.Requirement(), face.transform, 10 - line, 150, 232, 30, 14, met ? new Color(.66f, .9f, .62f) : new Color(1f, .5f, .45f), false, true);
                // Só mostra algo quando está bloqueado ou custa ouro.
                if (!met) Fill(face.transform, 14, 14, 30, 30, new Color(1f, .55f, .48f), 0, 1, LockIcon);
                if (!owned && BookPrice(node) > 0)
                {
                    Fill(face.transform, 72, 185, 22, 22, Ink("FFCB4D"), 0, 1, CoinIcon);
                    Label($"{power.price} ouro", face.transform, 100, 182, 130, 28, 17, golden, true);
                }
                if (slot >= 0)
                {
                    var badge = Medal(edge.transform, 198, 8, 38, Ink("FFD66B"), null);
                    Label((slot + 1).ToString(), badge.transform, 0, 0, 38, 38, 20, Ink("FFE9A8"), true, true);
                }
                var button = edge.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                button.onClick.AddListener(() =>
                {
                    Sfx("ui_button", .55f, .98f, 1.03f);
                    treeSelected = "t:" + node;
                    DrawBuild();
                });
            }
        }

        void DrawBuildSheet(RectTransform panel, PocketTree.State state)
        {
            Label("Grimórios", panel, 4, 0, 250, 46, 34, parchment, true);
            Label($"Nível {journal.level}  ·  {journal.gold} ouro", panel, 250, 8, 286, 34, 20, golden, true);

            var card = Fill(panel, 0, 54, 540, 550, Ink("221D2E"), 0, 1, Card);
            Decorate(card, 28f);
            DrawBuildCard(card.rectTransform, state);

            Label($"Botões de combate ({state.Equipped}/{PocketTree.MaxButtons})", panel, 4, 610, 500, 26, 17, golden, true);
            var equipped = state.bar.Concat(state.locked).ToList();
            for (int i = 0; i < PocketTree.MaxButtons; i++)
            {
                bool used = i < equipped.Count, locked = i >= state.bar.Count && used;
                var entry = used ? FindSpellEntry("t:" + equipped[i]) : null;
                Color ring = used && !locked ? Color.Lerp(Ink("D8A446"), Ink(entry.tint), .45f) : Ink("4A4258");
                var chip = Medal(panel, 24 + i * 134f, 636, 84, ring, used ? SpellIconSprite(entry) : null);
                Label((i + 1).ToString(), chip.transform, 58, 58, 30, 30, 19, golden, true, true);
                if (!used) continue;
                if (locked) Fill(chip.transform, 24, 24, 36, 36, new Color(1f, .55f, .48f), 0, 1, LockIcon);
                chip.raycastTarget = true;
                var button = chip.gameObject.AddComponent<Button>();
                button.targetGraphic = chip;
                int node = equipped[i];
                button.onClick.AddListener(() => { treeSelected = "t:" + node; treeSchool = (int)PocketTree.All[node].school; DrawBuild(); });
            }

            var arm = journal != null ? FindWare(journal.arm) : null;
            UI(journal.attributesFree > 0 ? $"Atributos ({journal.attributesFree})" : "Atributos", panel, 0, 724, 266, 54, DrawStatusPoints,
                journal.attributesFree > 0 ? new Color(1f, .90f, .62f, 1f) : null, 19);
            UI("Arma · " + (arm != null ? arm.name : "Espada comum"), panel, 274, 724, 266, 54, () => { arsenalTab = 0; DrawArsenal(); }, size: 15);
            UI("Desequipar tudo", panel, 0, 788, 266, 54, () => { SaveBuild(BuildEntries.Where(e => e.Contains(":"))); DrawBuild(); }, size: 18)
                .interactable = state.Equipped > 0;
            UI("Voltar", panel, 274, 788, 266, 54, DrawHub, size: 20);
        }

        void DrawBuildCard(RectTransform card, PocketTree.State state)
        {
            int n = SelectedNode;
            if (n < 0)
            {
                Label("Toque em um grimório para ver o que ele faz.\n\nCada um exige atributos (pontos e equipamento contam). Comprou, é seu para sempre.\n\nEquipe até 4. Cada um tem uma melhoria por metade do preço, com 2 caminhos.",
                    card, 22, 24, 496, 420, 21, parchment);
                var passives = ActivePassives(hub: true);
                if (passives.Count > 0) Label("Passivas ativas: " + string.Join(" · ", passives), card, 22, 440, 496, 96, 17, golden, true);
                return;
            }
            var power = PocketTree.All[n];
            var attr = EffAttrs(hub: true);
            bool on = state.Has(n), owned = OwnsBook(n), met = power.Meets(attr);
            Titled(Label(power.name, card, 18, 10, 504, 40, 28, parchment, true));
            Label($"{power.tag} · recarga {power.cooldown * (1f - state.bonus.cooldown):0.#} s", card, 18, 50, 504, 26, 17, Ink(power.Color), true);
            Label(power.desc, card, 18, 80, 504, 76, 20, parchment);

            var need = Enumerable.Range(0, PocketTree.AttrCount).Where(i => power.need[i] > 0).ToList();
            for (int k = 0; k < need.Count; k++)
            {
                int i = need[k];
                bool ok = attr[i] >= power.need[i];
                Label($"{(ok ? "✓" : "✗")} {PocketTree.AttrNames[i]} {attr[i]}/{power.need[i]}", card, 18 + k * 168, 160, 166, 28, 17,
                    ok ? new Color(.66f, .9f, .62f) : new Color(1f, .5f, .45f), true);
            }

            bool room = state.Equipped < PocketTree.MaxButtons;
            string text = on ? "Remover" : !met ? "Faltam atributos"
                : !owned ? (BookPrice(n) == 0 ? "Pegar" : $"Comprar · {power.price} ouro")
                : room ? "Equipar" : "Botões ocupados: remova um";
            var main = UI(text, card, 18, 196, 504, 52, () =>
            {
                if (on) RemovePower(n);
                else if (!OwnsBook(n)) { if (BuyBook(n)) EquipPower(n); }
                else EquipPower(n);
                DrawBuild();
            }, on ? null : new Color(1f, .86f, .46f, 1f), 21);
            main.interactable = on || (met && (owned ? room : journal.gold >= BookPrice(n)));

            bool upgraded = OwnsUpgrade(n);
            if (upgraded) Label("Melhoria: escolha um caminho", card, 18, 260, 504, 26, 16, golden, true);
            else
            {
                string offer = !owned ? "Melhoria (compre o grimório antes)"
                    : UpgradePrice(n) == 0 ? "Liberar melhoria" : $"Liberar melhoria · {power.UpgradePrice} ouro";
                UI(offer, card, 18, 256, 504, 44, () => { BuyUpgrade(n); DrawBuild(); }, size: 17)
                    .interactable = owned && journal.gold >= UpgradePrice(n);
            }
            int chosen = PathOf(n);
            for (int i = 0; i < 2; i++)
            {
                int path = i + 1;
                bool taken = upgraded && chosen == path;
                var box = Fill(card, 18 + i * 256, 310, 248, 220, taken ? Color.Lerp(Ink("1D1926"), Ink(power.Color), .55f) : Ink("2B2438"), 0, 1, Card);
                Decorate(box);
                box.raycastTarget = upgraded;
                Label((taken ? "✓ " : "") + power.pathName[i], box.transform, 10, 10, 228, 56, 20, upgraded ? Color.white : new Color(.6f, .57f, .68f), true, true)
                    .raycastTarget = false;
                Label(power.pathDesc[i], box.transform, 12, 76, 224, 130, 17, upgraded ? parchment : new Color(.6f, .57f, .68f), false, true)
                    .raycastTarget = false;
                if (!upgraded) continue;
                var button = box.gameObject.AddComponent<Button>();
                button.targetGraphic = box;
                button.onClick.AddListener(() => { Sfx("ui_button", .55f, .98f, 1.03f); UpgradePower(n, path); DrawBuild(); });
            }
        }

        void SpendPoints(int attr, int amount)
        {
            amount = Mathf.Min(amount, journal.attributesFree);
            if (amount <= 0) return;
            journal.attributesFree -= amount; journal.attributes[attr] += amount; journal.Write();
        }

        void DrawStatusPoints()
        {
            ClearUI();
            var body = Panel(1240, 760);
            Label("Atributos", body, 36, 14, 400, 46, 34, parchment, true);
            Label($"{journal.attributesFree} para distribuir · +{PocketTree.PointsPerLevel} por nível", body, 320, 24, 600, 30, 19, golden);
            for (int i = 0; i < PocketTree.AttrCount; i++)
            {
                int id = i;
                float y = 72 + i * 72;
                int bonus = EquipAttr(i, hub: true), total = EffAttr(i, hub: true);
                var row = Fill(body, 30, y, 1180, 68, Ink("221D2E"), 0, 1, Card);
                row.raycastTarget = false;
                Decorate(row);
                var tone = Ink(PocketTree.AttrColors[i]);
                Medal(row.transform, 10, 8, 52, tone, StoreIcon("attr_" + i));
                Titled(Label(PocketTree.AttrNames[i], row.transform, 72, 6, 210, 32, 21, tone, true));
                Label(PocketTree.AttrPerPoint[i], row.transform, 72, 39, 240, 24, 14, new Color(.72f, .69f, .80f));
                Label(bonus > 0 ? $"{total}  (+{bonus})" : $"{total}", row.transform, 296, 16, 110, 36, 24, bonus > 0 ? golden : parchment, true);
                // Barra até o segundo marco; o trecho dourado é o bônus do equipamento.
                const float barX = 420, barW = 530;
                float Span(int points) => barW * Mathf.Clamp01(points / (float)PocketTree.SecondPassive);
                Fill(row.transform, barX, 47, barW, 12, new Color(.06f, .04f, .09f, 1f));
                if (total > 0) Fill(row.transform, barX, 47, Span(total), 12, bonus > 0 ? Ink("FFD66B") : tone);
                if (total - bonus > 0 && bonus > 0) Fill(row.transform, barX, 47, Span(total - bonus), 12, tone);
                for (int k = 0; k < 2; k++)
                {
                    int goal = k == 0 ? PocketTree.FirstPassive : PocketTree.SecondPassive;
                    bool active = total >= goal;
                    float at = barX + Span(goal);
                    Fill(row.transform, at - 8, 45, 16, 16, active ? Ink("FFE9A8") : Ink("6A5F7E"), 0, 1, Disc);
                    var passive = Label($"{(active ? "✓ " : goal + " · ")}{PocketTree.AttrPassives[i, k]}", row.transform, at - 248, 4, 248, 40, 15,
                        active ? golden : new Color(.68f, .65f, .76f), active);
                    passive.alignment = TextAnchor.MiddleRight;
                    passive.resizeTextForBestFit = true; passive.resizeTextMinSize = 12; passive.resizeTextMaxSize = 15;
                }
                bool can = journal.attributesFree > 0;
                UI("+1", row.transform, 970, 7, 108, 54, () => { SpendPoints(id, 1); DrawStatusPoints(); }, new Color(1f, .86f, .46f, 1f), 26).interactable = can;
                UI("+5", row.transform, 1108, 14, 60, 40, () => { SpendPoints(id, 5); DrawStatusPoints(); }, size: 17).interactable = can;
            }
            Label($"Vida {EffMaxHealth(true):0}   Dano {EffDamage(true):0.0}   Crít {EffCrit(true):P0}   Magia {EffMagic(true):0.00}x", body, 40, 656, 760, 30, 18, golden);
            UI("Voltar", body, 30, 694, 240, 52, DrawBuild, size: 20);
            UI("Redistribuir", body, 970, 694, 240, 52, () =>
            {
                for (int i = 0; i < journal.attributes.Length; i++) { journal.attributesFree += journal.attributes[i]; journal.attributes[i] = 0; }
                journal.Write(); DrawStatusPoints();
            }, size: 18);
        }
    }
}
