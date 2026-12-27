using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Tela de build: os 12 poderes da classe à esquerda; ficha, melhorias e os 4 botões à direita.
    public sealed partial class PocketGame
    {
        string treeSelected = "";
        int treeClass = -1;

        const float TreeW = 1000f, TreeH = 800f;

        PocketTree.State TreeState => PocketTree.Read(journal.build, journal.level);

        void SaveBuild(IEnumerable<string> entries)
        {
            journal.build = entries.ToArray();
            if (SavingAllowed) journal.Write();
            SyncRunSpellSlots();
        }

        string[] BuildEntries => journal.build ?? Array.Empty<string>();

        bool EquipPower(int node)
        {
            var state = TreeState;
            if (state.Has(node) || state.bar.Count >= PocketTree.Open(PocketTree.SlotLevel, journal.level)) return false;
            SaveBuild(BuildEntries.Append(PocketTree.All[node].id));
            return true;
        }

        void RemovePower(int node)
        {
            string id = PocketTree.All[node].id;
            SaveBuild(BuildEntries.Where(e => e != id && !e.StartsWith(id + ":")));
        }

        bool UpgradePower(int node, int path)
        {
            var state = TreeState;
            if (!state.Has(node) || (state.path[node] == 0 && state.upgrades >= PocketTree.Open(PocketTree.UpgradeLevel, journal.level))) return false;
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
            float sideScale = Mathf.Min(1f, areaH / 850f);
            float areaW = width - side * sideScale - safeL - safeR - 28f;
            float fit = Mathf.Min(areaW / TreeW, areaH / TreeH);
            DrawPowerGrid(state, safeL + 8f + Mathf.Max(0, (areaW - TreeW * fit) * .5f), safeT + 6f + Mathf.Max(0, (areaH - TreeH * fit) * .5f), fit);

            var panel = R("Ficha", ui, width - safeR - side * sideScale - 8f, safeT + 6f, side, 850f);
            panel.localScale = Vector3.one * sideScale;
            DrawBuildSheet(panel, state);
        }

        void DrawPowerGrid(PocketTree.State state, float x, float y, float scale)
        {
            if (treeClass < 0)
                treeClass = Enumerable.Range(0, PocketTree.ClassCount).OrderByDescending(state.ClassCountOf).First();

            var root = R("Poderes", ui, x, y, TreeW, TreeH);
            root.localScale = Vector3.one * scale;

            for (int c = 0; c < PocketTree.ClassCount; c++)
            {
                int cls = c;
                var info = PocketTree.Classes[c];
                Color color = Ink(info.color);
                bool open = c == treeClass;
                var tab = Fill(root, c * 336f, 0, 328, 66, open ? Color.Lerp(Ink("1D1926"), color, .42f) : Ink("1D1926"), 0, 1, Card);
                tab.raycastTarget = true;
                int used = state.ClassCountOf(c);
                Label(used > 0 ? $"{info.name}  ·  {used}" : info.name, tab.transform, 8, 8, 312, 50, 27, open ? Color.white : color, true, true)
                    .raycastTarget = false;
                var button = tab.gameObject.AddComponent<Button>();
                button.targetGraphic = tab;
                button.onClick.AddListener(() =>
                {
                    Sfx("ui_button", .55f, .98f, 1.03f);
                    treeClass = cls; treeSelected = ""; DrawBuild();
                });
            }

            var chosen = PocketTree.Classes[treeClass];
            Color tint = Ink(chosen.color);
            int count = state.ClassCountOf(treeClass);
            for (int spec = 0; spec < PocketTree.SpecsPerClass; spec++)
            {
                float top = 76 + spec * 218;
                var info = PocketTree.Specs[treeClass * PocketTree.SpecsPerClass + spec];
                Label(info.name, root, 4, top, 400, 28, 20, tint, true);
                for (int k = 0; k < PocketTree.PowersPerSpec; k++)
                {
                    int node = treeClass * PocketTree.PerClass + spec * PocketTree.PowersPerSpec + k;
                    var power = PocketTree.All[node];
                    bool on = state.Has(node), picked = SelectedNode == node;
                    float left = k * 252;
                    var edge = Fill(root, left, top + 32, 244, 178, picked ? Color.white : on ? Ink("FFD66B") : Ink("2B2438"), 0, 1, Card);
                    edge.raycastTarget = true;
                    var face = Fill(edge.transform, 4, 4, 236, 170, on ? Color.Lerp(Ink("1D1926"), tint, .42f) : Ink("1D1926"), 0, 1, Card);
                    face.raycastTarget = false;
                    var icon = Fill(face.transform, 74, 10, 88, 88, Color.white, 0, 1, SpellIconSprite(FindSpellEntry("t:" + node)));
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    Label(power.name, face.transform, 8, 104, 220, 60, 20, parchment, true, true).raycastTarget = false;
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

            Label($"{(count >= 2 ? "✓" : "○")} 2 de {chosen.name}: {chosen.pair}", root, 4, 736, 996, 28, 19, count >= 2 ? golden : new Color(.62f, .59f, .70f), count >= 2);
            Label($"{(count >= 4 ? "✓" : "○")} 4 de {chosen.name}: {chosen.full}", root, 4, 768, 996, 28, 19, count >= 4 ? golden : new Color(.62f, .59f, .70f), count >= 4);
        }

        void DrawBuildSheet(RectTransform panel, PocketTree.State state)
        {
            int slots = PocketTree.Open(PocketTree.SlotLevel, journal.level);
            Label("Build", panel, 4, 0, 250, 46, 34, parchment, true);
            Label($"Nível {journal.level}  ·  {state.bar.Count}/{slots} poderes", panel, 200, 8, 336, 34, 20, golden, true);

            var card = Fill(panel, 0, 54, 540, 440, Ink("1D1926"), 0, 1, Card);
            DrawBuildCard(card.rectTransform, state);

            Label("Botões de combate", panel, 4, 502, 400, 28, 17, golden, true);
            for (int i = 0; i < PocketTree.MaxButtons; i++)
            {
                bool used = i < state.bar.Count;
                var entry = used ? FindSpellEntry("t:" + state.bar[i]) : null;
                var chip = Fill(panel, i * 137f, 532, 129, 82, used ? Color.Lerp(Ink("1D1926"), Ink(entry.tint), .38f) : Ink("1D1926"), 0, 1, Card);
                string empty = i < slots ? "Livre" : $"Nível {PocketTree.SlotLevel[i]}";
                var label = Label(used ? entry.name : empty, chip.transform, 6, 6, 117, 70, 16, used ? parchment : new Color(.6f, .57f, .68f), used, true);
                label.raycastTarget = false;
                if (!used) continue;
                chip.raycastTarget = true;
                var button = chip.gameObject.AddComponent<Button>();
                button.targetGraphic = chip;
                int node = state.bar[i];
                button.onClick.AddListener(() => { treeSelected = "t:" + node; treeClass = PocketTree.All[node].Class; DrawBuild(); });
            }

            var arm = journal != null ? FindWare(journal.arm) : null;
            UI("Arma · " + (arm != null ? arm.name : "Espada comum"), panel, 0, 624, 266, 54, () => { arsenalTab = 0; DrawArsenal(); }, size: 15);
            var grimoire = HubGrimoireWare;
            UI("Grimório · " + (grimoire != null ? grimoire.name.Replace("Grimório ", "") : "nenhum"), panel, 274, 624, 266, 54,
                () => { arsenalTab = GrimoireTab; DrawArsenal(); }, size: 15);
            UI(journal.attributesFree > 0 ? $"Status ({journal.attributesFree})" : "Status", panel, 0, 688, 266, 54, DrawStatusPoints,
                journal.attributesFree > 0 ? new Color(1f, .90f, .62f, 1f) : null, 19);
            UI("Zerar build", panel, 274, 688, 266, 54, () => { SaveBuild(Array.Empty<string>()); treeSelected = ""; DrawBuild(); }, size: 18)
                .interactable = state.bar.Count > 0;
            UI("Voltar", panel, 0, 752, 540, 54, DrawHub, size: 20);
        }

        void DrawBuildCard(RectTransform card, PocketTree.State state)
        {
            int n = SelectedNode;
            if (n < 0)
            {
                Label("Toque em um poder para ver o que ele faz.\n\nLeve até 4, de qualquer classe. Cada um pode receber 1 de 2 melhorias, e você troca quando quiser.\n\nPoderes da mesma classe dão bônus com 2 e com 4.",
                    card, 22, 24, 496, 390, 21, parchment);
                return;
            }
            var power = PocketTree.All[n];
            var cls = PocketTree.Classes[power.Class];
            bool on = state.Has(n);
            Label(power.name, card, 18, 12, 504, 40, 28, parchment, true);
            Label($"{cls.name} · {power.tag} · recarga {power.cooldown * (1f - state.bonus.cooldown):0.#} s", card, 18, 54, 504, 26, 17, Ink(cls.color), true);
            Label(power.desc, card, 18, 88, 504, 78, 20, parchment);

            bool room = state.bar.Count < PocketTree.Open(PocketTree.SlotLevel, journal.level);
            var main = UI(on ? "Remover" : room ? "Equipar" : "Botões ocupados: remova um poder", card, 18, 174, 504, 50,
                () => { if (on) RemovePower(n); else EquipPower(n); DrawBuild(); }, on ? null : new Color(1f, .86f, .46f, 1f), 21);
            main.interactable = on || room;

            int allowed = PocketTree.Open(PocketTree.UpgradeLevel, journal.level);
            bool canUpgrade = on && (state.path[n] > 0 || state.upgrades < allowed);
            string hint = !on ? "Melhorias (equipe para escolher)"
                : canUpgrade ? "Escolha uma melhoria"
                : allowed < PocketTree.UpgradeLevel.Length ? $"Próxima melhoria no nível {PocketTree.UpgradeLevel[allowed]}" : "Melhorias";
            Label(hint, card, 18, 234, 504, 26, 16, golden, true);
            for (int i = 0; i < 2; i++)
            {
                int path = i + 1;
                bool taken = state.path[n] == path;
                var box = Fill(card, 18 + i * 256, 264, 248, 160, taken ? Color.Lerp(Ink("1D1926"), Ink(cls.color), .55f) : Ink("2B2438"), 0, 1, Card);
                box.raycastTarget = canUpgrade;
                Label((taken ? "✓ " : "") + power.pathName[i], box.transform, 10, 8, 228, 54, 20, canUpgrade || taken ? Color.white : new Color(.6f, .57f, .68f), true, true)
                    .raycastTarget = false;
                Label(power.pathDesc[i], box.transform, 12, 66, 224, 88, 17, canUpgrade || taken ? parchment : new Color(.6f, .57f, .68f), false, true)
                    .raycastTarget = false;
                if (!canUpgrade) continue;
                var button = box.gameObject.AddComponent<Button>();
                button.targetGraphic = box;
                button.onClick.AddListener(() => { Sfx("ui_button", .55f, .98f, 1.03f); UpgradePower(n, path); DrawBuild(); });
            }
        }

        void DrawStatusPoints()
        {
            ClearUI();
            var body = Panel(760, 560);
            Label("Pontos de status", body, 36, 18, 500, 50, 34, parchment, true);
            Label($"{journal.attributesFree} para distribuir", body, 38, 70, 500, 30, 19, golden);
            for (int i = 0; i < 5; i++)
            {
                int id = i;
                float y = 112 + i * 60;
                int bonus = EquipAttr(i, hub: true);
                string text = bonus > 0 ? $"{Attributes[i]}  {journal.attributes[i]}/10  (+{bonus})" : $"{Attributes[i]}  {journal.attributes[i]}/10";
                Label(text, body, 40, y, 520, 48, 23, bonus > 0 ? golden : parchment, true);
                UI("+", body, 620, y, 100, 50, () =>
                {
                    if (journal.attributesFree <= 0 || journal.attributes[id] >= 10) return;
                    journal.attributesFree--; journal.attributes[id]++; journal.Write(); DrawStatusPoints();
                }, size: 26).interactable = journal.attributesFree > 0 && journal.attributes[i] < 10;
            }
            Label($"Vida {EffMaxHealth(true):0}   Dano {EffDamage(true):0.0}   Crít {EffCrit(true):P0}   Magia {EffMagic(true):0.00}x", body, 40, 424, 680, 34, 18, golden);
            UI("Voltar", body, 40, 482, 220, 52, DrawBuild, size: 20);
            UI("Redistribuir", body, 500, 482, 220, 52, () =>
            {
                for (int i = 0; i < 5; i++) { journal.attributesFree += journal.attributes[i]; journal.attributes[i] = 0; }
                journal.Write(); DrawStatusPoints();
            }, size: 18);
        }
    }
}
