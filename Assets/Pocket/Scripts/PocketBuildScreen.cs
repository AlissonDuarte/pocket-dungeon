using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Tela de build: o círculo de talentos (mesma geometria do desenho aprovado), a ficha do poder,
    // os 4 botões de combate, arma, grimório e pontos de status.
    public sealed partial class PocketGame
    {
        string treeSelected = "";
        bool treeZoomed;
        Vector2 treePan = new Vector2(.5f, .5f);

        const float TreeW = 1080f, TreeH = 980f, TreeCenterY = 0f;

        static Vector2 Polar(float angle, float radius) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        static float PowerAngle(int power) => -Mathf.PI / 2f + (power - 1) * Mathf.PI * 2f / PocketTree.Powers;

        static Vector2[] fusionSpots;
        static Vector2[] FusionSpots
        {
            get
            {
                if (fusionSpots != null) return fusionSpots;
                float Mean(PocketTree.Fusion f)
                {
                    float x = Mathf.Cos(PowerAngle(f.a)) + Mathf.Cos(PowerAngle(f.b));
                    float y = Mathf.Sin(PowerAngle(f.a)) + Mathf.Sin(PowerAngle(f.b));
                    return Mathf.Repeat(Mathf.Atan2(y, x) + Mathf.PI * 2.5f, Mathf.PI * 2f);
                }
                var order = Enumerable.Range(0, PocketTree.Fusions.Length).OrderBy(i => Mean(PocketTree.Fusions[i])).ToArray();
                fusionSpots = new Vector2[order.Length];
                for (int n = 0; n < order.Length; n++)
                    fusionSpots[order[n]] = Polar(-Mathf.PI / 2f + n * Mathf.PI * 2f / order.Length, n % 2 == 1 ? 165f : 260f);
                return fusionSpots;
            }
        }

        int BuildPoints => PocketTree.Points(journal.level);
        PocketTree.State TreeState => PocketTree.Read(journal.build, journal.level);

        bool LearnPower(int power)
        {
            if (!TreeState.CanChoose(power, journal.level)) return false;
            journal.build = (journal.build ?? Array.Empty<string>()).Append(PocketTree.All[power].id).ToArray();
            if (SavingAllowed) journal.Write();
            SyncRunSpellSlots();
            return true;
        }

        void UndoPower(bool all)
        {
            if (journal.build == null || journal.build.Length == 0) return;
            journal.build = all ? Array.Empty<string>() : journal.build.Take(journal.build.Length - 1).ToArray();
            if (SavingAllowed) journal.Write();
            SyncRunSpellSlots();
        }

        // Elemento preso ao centro do pai, com y para baixo.
        static RectTransform Centre(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        Image Dot(Transform parent, Vector2 p, float size, Color color, Sprite sprite = null)
        {
            var image = Fill(parent, 0, 0, size, size, color, 0, 1, sprite ? sprite : Disc);
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
            Centre(image.rectTransform, p.x, p.y);
            return image;
        }

        Text TreeText(Transform parent, string value, Vector2 p, float width, int size, Color color, bool bold = true)
        {
            var text = Label(value, parent, 0, 0, width, size * 2.4f, size, color, bold, true);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Centre(text.rectTransform, p.x, p.y);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Ink("14111A");
            outline.effectDistance = new Vector2(1.6f, -1.6f);
            return text;
        }

        void TreeHit(Transform parent, Vector2 p, float size, string id)
        {
            var hit = Fill(parent, 0, 0, size, size, new Color(0, 0, 0, 0), 0, 1, Disc);
            hit.raycastTarget = true;
            Centre(hit.rectTransform, p.x, p.y);
            var button = hit.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                Sfx("ui_button", .55f, .98f, 1.03f);
                treeSelected = treeSelected == id ? "" : id;
                DrawBuild();
            });
        }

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
            float areaW = width - side - safeL - safeR - 24f, areaH = height - safeT - safeB - 12f;
            float fit = Mathf.Min(areaW / TreeW, areaH / TreeH);
            DrawTreeCircle(state, safeL + 8f, safeT + 6f, areaW, areaH, fit * (treeZoomed ? 1.7f : 1f));
            UI(treeZoomed ? "Ver tudo" : "Ampliar", ui, safeL + 12f, height - safeB - 58f, 150f, 46f,
                () => { treeZoomed = !treeZoomed; treePan = new Vector2(.5f, .5f); DrawBuild(); }, size: 17);

            float sideScale = Mathf.Min(1f, areaH / 800f);
            var panel = R("Ficha", ui, width - safeR - side * sideScale - 8f, safeT + 6f, side, 800f);
            panel.localScale = Vector3.one * sideScale;
            DrawBuildSheet(panel, state);
        }

        void DrawTreeCircle(PocketTree.State state, float x, float y, float areaW, float areaH, float scale)
        {
            var viewport = R("Círculo", ui, x, y, areaW, areaH);
            viewport.gameObject.AddComponent<RectMask2D>();
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            var content = R("Conteúdo", viewport, 0, 0, 0, 0);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, .5f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(Mathf.Max(areaW, TreeW * scale), Mathf.Max(areaH, TreeH * scale));
            if (treeZoomed)
            {
                var scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.content = content; scroll.viewport = viewport;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.normalizedPosition = treePan;
                scroll.onValueChanged.AddListener(v => treePan = v);
            }

            var graph = R("Grafo", content, 0, 0, TreeW, TreeH);
            Centre(graph, 0, TreeCenterY);
            graph.localScale = Vector3.one * scale;

            var lines = R("Linhas", graph, 0, 0, TreeW, TreeH).gameObject.AddComponent<PocketTreeLines>();
            Centre(lines.rectTransform, 0, 0);
            lines.raycastTarget = false;

            // Quem está ligado ao item tocado: o resto escurece.
            int selPower = treeSelected.StartsWith("t:") ? int.Parse(treeSelected.Substring(2)) : -1;
            int selFusion = treeSelected.StartsWith("f:") ? int.Parse(treeSelected.Substring(2)) : -1;
            bool any = selPower >= 0 || selFusion >= 0;
            bool LitPower(int p) => !any || p == selPower
                || PocketTree.Fusions.Where((f, i) => i == selFusion || f.a == selPower || f.b == selPower).Any(f => f.a == p || f.b == p);
            bool LitFusion(int i) => !any || i == selFusion || PocketTree.Fusions[i].a == selPower || PocketTree.Fusions[i].b == selPower;

            // Curvas de cada poder até as fusões.
            for (int i = 0; i < PocketTree.Fusions.Length; i++)
            {
                var fusion = PocketTree.Fusions[i];
                Vector2 spot = FusionSpots[i];
                foreach (int p in new[] { fusion.a, fusion.b })
                {
                    Vector2 from = Polar(PowerAngle(p), 360f);
                    Vector2 control = (from + spot) * .42f;
                    var points = new Vector2[25];
                    for (int k = 0; k < points.Length; k++)
                    {
                        float t = k / 24f;
                        points[k] = (1 - t) * (1 - t) * from + 2 * (1 - t) * t * control + t * t * spot;
                    }
                    bool on = state.Fused(i), hot = any && LitFusion(i);
                    Color color = Ink(PocketTree.Fathers[PocketTree.All[p].father].color);
                    color.a = on || hot ? 1f : any ? .06f : .45f;
                    lines.Add(points, color, on || hot ? 4f : 2.2f);
                }
            }

            // Arco e nome de cada galho pai.
            for (int f = 0; f < PocketTree.Fathers.Length; f++)
            {
                float a0 = PowerAngle(f * 3) - .11f, a1 = PowerAngle(f * 3 + 2) + .11f, mid = PowerAngle(f * 3 + 1);
                var points = new Vector2[17];
                for (int k = 0; k < points.Length; k++) points[k] = Polar(Mathf.Lerp(a0, a1, k / 16f), 412f);
                Color color = Ink(PocketTree.Fathers[f].color);
                Color arc = color; arc.a = .8f;
                lines.Add(points, arc, 6f);
                TreeText(graph, PocketTree.Fathers[f].name, Polar(mid, 448f), 180, 21, color);
            }

            for (int p = 0; p < PocketTree.Powers; p++)
            {
                var power = PocketTree.All[p];
                Color color = Ink(PocketTree.Fathers[power.father].color);
                Vector2 at = Polar(PowerAngle(p), 360f);
                var node = R(power.id, graph, 0, 0, TreeW, TreeH);
                Centre(node, 0, 0);
                if (!LitPower(p)) node.gameObject.AddComponent<CanvasGroup>().alpha = .22f;
                int level = state.level[p];
                if (p == selPower) Dot(node, at, 56f, Color.white);
                Dot(node, at, 48f, color);
                Dot(node, at, 41f, level > 0 ? Color.Lerp(Ink("1D1926"), color, .55f) : Ink("1D1926"));
                if (level > 0) TreeText(node, level.ToString(), at, 44, 21, Color.white);
                TreeText(node, power.name, at + new Vector2(0, 38f), 130, 15, Ink("ECE6DA"), false);
                TreeHit(node, at, 80f, "t:" + p);
            }

            for (int i = 0; i < PocketTree.Fusions.Length; i++)
            {
                Vector2 at = FusionSpots[i];
                var node = R("Fusão" + i, graph, 0, 0, TreeW, TreeH);
                Centre(node, 0, 0);
                if (!LitFusion(i)) node.gameObject.AddComponent<CanvasGroup>().alpha = .22f;
                bool on = state.Fused(i);
                Color gold = Ink("E6BD62");
                if (on) Dot(node, at, 58f, new Color(gold.r, gold.g, gold.b, .28f));
                var edge = Dot(node, at, 21f, i == selFusion ? Color.white : gold, Card);
                edge.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                var core = Dot(node, at, 16f, on ? gold : Ink("14111A"), Card);
                core.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                TreeText(node, PocketTree.Fusions[i].name, at + new Vector2(0, 27f), 150, 13, gold);
                TreeHit(node, at, 62f, "f:" + i);
            }
        }

        void DrawBuildSheet(RectTransform panel, PocketTree.State state)
        {
            int points = BuildPoints, free = points - state.chosen;
            Label("Build", panel, 4, 0, 250, 46, 34, parchment, true);
            Label($"Nível {journal.level} de {PocketTree.MaxLevel}  ·  {free} {(free == 1 ? "ponto" : "pontos")}", panel, 200, 6, 336, 36, 19, golden, true);
            Fill(panel, 4, 50, 532, 10, Ink("2B2438"), 0, 1, Pill);
            Fill(panel, 4, 50, Mathf.Max(12f, 532f * journal.level / PocketTree.MaxLevel), 10, Ink("E6BD62"), 0, 1, Pill);

            var card = Fill(panel, 0, 72, 540, 372, Ink("1D1926"), 0, 1, Card);
            DrawBuildCard(card.rectTransform, state);

            Label("Botões de combate", panel, 4, 452, 400, 28, 17, golden, true);
            for (int i = 0; i < PocketTree.MaxButtons; i++)
            {
                bool used = i < state.bar.Count;
                var slot = used ? state.bar[i] : default;
                var entry = used ? FindSpellEntry(slot.Id) : null;
                var chip = Fill(panel, i * 137f, 482, 129, 82, used ? Color.Lerp(Ink("1D1926"), Ink(entry.tint), .38f) : Ink("1D1926"), 0, 1, Card);
                string title = used ? entry.name : "Livre";
                var label = Label(title, chip.transform, 6, 6, 117, 52, 15, used ? parchment : new Color(.6f, .57f, .68f), used, true);
                label.raycastTarget = false;
                if (!used) continue;
                Label(slot.fusion ? "Fusão" : $"Nível {state.level[slot.index]}", chip.transform, 6, 56, 117, 22, 13, golden, false, true);
                chip.raycastTarget = true;
                var button = chip.gameObject.AddComponent<Button>();
                button.targetGraphic = chip;
                string id = slot.Id;
                button.onClick.AddListener(() => { treeSelected = id; DrawBuild(); });
            }

            var arm = journal != null ? FindWare(journal.arm) : null;
            UI("Arma · " + (arm != null ? arm.name : "Espada comum"), panel, 0, 574, 266, 54, () => { arsenalTab = 0; DrawArsenal(); }, size: 15);
            var grimoire = HubGrimoireWare;
            UI("Grimório · " + (grimoire != null ? grimoire.name.Replace("Grimório ", "") : "nenhum"), panel, 274, 574, 266, 54,
                () => { arsenalTab = GrimoireTab; DrawArsenal(); }, size: 15);
            UI(journal.attributesFree > 0 ? $"Status ({journal.attributesFree})" : "Status", panel, 0, 638, 266, 54, DrawStatusPoints,
                journal.attributesFree > 0 ? new Color(1f, .90f, .62f, 1f) : null, 19);
            UI("Desfazer", panel, 274, 638, 129, 54, () => { UndoPower(false); DrawBuild(); }, size: 17).interactable = state.chosen > 0;
            UI("Zerar", panel, 411, 638, 129, 54, () => { UndoPower(true); treeSelected = ""; DrawBuild(); }, size: 17).interactable = state.chosen > 0;
            UI("Voltar", panel, 0, 702, 540, 54, DrawHub, size: 20);
        }

        void DrawBuildCard(RectTransform card, PocketTree.State state)
        {
            if (treeSelected.StartsWith("t:"))
            {
                int p = int.Parse(treeSelected.Substring(2));
                var power = PocketTree.All[p];
                var father = PocketTree.Fathers[power.father];
                int level = state.level[p];
                Label(power.name, card, 18, 12, 504, 40, 27, parchment, true);
                Label($"{father.name} · {power.branch} · recarga {power.cooldown:0} s", card, 18, 50, 504, 26, 16, Ink(father.color), true);
                for (int n = 1; n <= 3; n++)
                {
                    var row = Fill(card, 14, 84 + (n - 1) * 68, 512, 62, level >= n ? Color.Lerp(Ink("1D1926"), Ink(father.color), .32f) : Ink("14111A"), 0, 1, Card);
                    Label(n.ToString(), row.transform, 6, 8, 34, 46, 22, level >= n ? Color.white : golden, true, true);
                    Label(power.Line(n), row.transform, 46, 4, 458, 54, 16, parchment);
                }
                string partners = string.Join(", ", PocketTree.Fusions.Where(f => f.a == p || f.b == p)
                    .Select(f => $"{f.name} (+{PocketTree.All[f.a == p ? f.b : f.a].name})"));
                Label("Fusão com os dois no nível 3: " + partners, card, 18, 288, 504, 30, 13, Ink("E6BD62"));
                bool can = state.CanChoose(p, journal.level);
                string action = level >= 3 ? "No máximo"
                    : state.chosen >= BuildPoints ? "Sem pontos: suba de nível"
                    : level == 0 && state.bar.Count >= PocketTree.MaxButtons ? "4 botões ocupados"
                    : level == 0 ? "Aprender" : "Evoluir";
                UI(action, card, 18, 320, 504, 46, () => { LearnPower(p); DrawBuild(); }, new Color(1f, .86f, .46f, 1f), 21).interactable = can;
                return;
            }
            if (treeSelected.StartsWith("f:"))
            {
                int f = int.Parse(treeSelected.Substring(2));
                var fusion = PocketTree.Fusions[f];
                Label(fusion.name, card, 18, 12, 504, 40, 27, Ink("E6BD62"), true);
                Label($"Fusão · recarga {fusion.cooldown:0} s", card, 18, 50, 504, 26, 16, golden, true);
                Label(fusion.desc, card, 18, 92, 504, 90, 20, parchment);
                Label($"Precisa: {PocketTree.All[fusion.a].name} {state.level[fusion.a]}/3 e {PocketTree.All[fusion.b].name} {state.level[fusion.b]}/3.\nOs dois viram um botão só e liberam outro.",
                    card, 18, 196, 504, 90, 17, golden);
                if (state.Fused(f)) Label("Ativa na sua build", card, 18, 310, 504, 40, 20, Ink("E6BD62"), true);
                return;
            }
            Label("Toque em um círculo para ver o poder.\nCada nível do herói dá um ponto.\nAté 4 botões; dois poderes ligados no nível 3 viram uma fusão.\n\nO ataque básico vem da arma e o grimório é a passiva de uma dungeon.",
                card, 22, 20, 496, 320, 20, parchment);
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
