using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PocketDungeon
{
    // v18: Quest Panel (HUD button + Q key) with narrative lore/reason from QuestLore.json,
    // manual quest tracking toggle (auto-fallback when untracked), and sequential step-by-step Quest Help.
    public sealed partial class PocketGame
    {
        [Serializable]
        sealed class QuestLoreEntry
        {
            public string id;
            public string livro;
            public string titulo;
            public string resumo;
            public string historia;
            public string[] etapas;
        }

        [Serializable]
        sealed class QuestLoreBook
        {
            public QuestLoreEntry[] quests;
        }

        static Dictionary<string, QuestLoreEntry> questLoreMap;
        string trackedMissionId = "";
        string selectedQuestPanelId = "";
        bool questPanelOpen;

        static Dictionary<string, QuestLoreEntry> QuestLore()
        {
            if (questLoreMap != null) return questLoreMap;
            questLoreMap = new Dictionary<string, QuestLoreEntry>();
            var asset = Resources.Load<TextAsset>("Pocket/QuestLore");
            if (asset && !string.IsNullOrWhiteSpace(asset.text))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<QuestLoreBook>(asset.text);
                    if (loaded?.quests != null)
                        foreach (var q in loaded.quests)
                            if (!string.IsNullOrEmpty(q.id)) questLoreMap[q.id] = q;
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning("[PocketV18Quests] Falha ao ler QuestLore.json: " + ex.Message);
                }
            }
            return questLoreMap;
        }

        QuestLoreEntry LoreFor(Mission m) => m != null && QuestLore().TryGetValue(m.id, out var entry) ? entry : null;

        void ResetQuestTracking()
        {
            trackedMissionId = "";
            selectedQuestPanelId = ""; autoMissionId = "";
            questPanelOpen = false;
        }

        // Quest Help follows exactly one quest: the manual pick while it lasts, else one at a time in order
        // (main first, then discovered ones, then the next one still to be found; secrets stay hidden).
        string autoMissionId = "";
        Mission RequestedMission()
        {
            if (Opening) return firstLeaf.found ? firstLeaf : null;
            if (!string.IsNullOrEmpty(trackedMissionId))
            {
                var manual = missions.FirstOrDefault(m => m.id == trackedMissionId && m.found && m.Active);
                if (manual != null) return manual;
                // Auto-clear stale manual track if completed/failed
                trackedMissionId = "";
            }
            var current = missions.FirstOrDefault(m => m.id == autoMissionId && m.Active);
            // An undiscovered quest never holds the helper while a discovered one is waiting.
            if (current != null && (current.found || !missions.Any(m => m.found && m.Active))) return current;
            var next = missions.FirstOrDefault(m => m.Active && m.rank == MissionRank.Mandatory)
                ?? missions.FirstOrDefault(m => m.Active && m.found)
                ?? missions.FirstOrDefault(m => m.Active && m.rank != MissionRank.Secret);
            autoMissionId = next?.id ?? "";
            return next;
        }

        Mission RequiredMission(Mission requested)
        {
            if (requested?.id == "2.6" && requested.step > 0 && !mudFish)
                return missions.Find(m => m.id == "2.5" && m.Active) ?? requested;
            return requested;
        }

        Mission ActiveTrackedMission() => RequiredMission(RequestedMission());

        bool IsManuallyTracked(Mission m) => m != null && !string.IsNullOrEmpty(trackedMissionId) && trackedMissionId == m.id;

        void ToggleTrackMission(Mission m)
        {
            if (m == null || !m.found || !m.Active) return;
            if (trackedMissionId == m.id)
            {
                trackedMissionId = "";
                var auto = ActiveTrackedMission();
                Say(auto != null ? $"Quest Help automático: {auto.title}" : "Quest Help em modo automático", 2.8f);
            }
            else
            {
                trackedMissionId = m.id;
                Say($"Rastreando: {m.title}", 2.8f);
            }
            Sfx("ui_page");
        }

        int CurrentStepIndex(Mission m, QuestLoreEntry lore)
        {
            if (m == null || lore?.etapas == null || lore.etapas.Length == 0) return 0;
            int total = lore.etapas.Length;
            if (m.done) return total;
            if (MainStage(m) is int main) return Mathf.Clamp(main, 0, total - 1);
            if (m.goal > 1) return Mathf.Clamp(m.step, 0, total - 1);
            // Single-goal multi-step quest: infer progression from retired props or active guide
            int liveProps = m.props.Count(p => p.live);
            int retiredProps = m.props.Count - liveProps;
            if (retiredProps > 0 && total > 1)
                return Mathf.Clamp(retiredProps, 0, total - 1);
            var activeGuide = guides.FirstOrDefault(g => g.active && !g.ended && g.prop?.owner == m);
            if (activeGuide != null && total > 1)
                return Mathf.Clamp(total - 2, 0, total - 1);
            return 0;
        }

        // The eight main quests: the step shown is read from the same state the marker reads.
        int? MainStage(Mission m)
        {
            if (m.stage != null) return m.stage();
            bool Near(string tag, float range) => m.props.Any(p => p.live && p.tag.StartsWith(tag) && hero && Distance(p.position, hero.position) < range);
            switch (m.id)
            {
                case "1.1": case "3.1": return Mathf.Min(m.step, 2);
                case "4.1": return m.step >= 2 ? 2 : m.step > 0 || Near("espelho", 5) ? 1 : 0;
                case "5.1": return Near("bloco de gelo", 4) ? 1 : 0;
                case "6.1": return !guides.Any(g => g.prop.owner == m && (g.active || g.leg > 0)) ? 0 : m.step == 0 ? 1 : 2;
                case "8.1": return m.step < 2 ? 0 : Near("pedestal", 4) ? 2 : 1;
                default: return null;
            }
        }

        string StoryStep(Mission m)
        {
            if (m == null) return "";
            var lore = LoreFor(m);
            if (lore?.etapas != null && lore.etapas.Length > 0)
            {
                int idx = Mathf.Clamp(CurrentStepIndex(m, lore), 0, lore.etapas.Length - 1);
                return lore.etapas[idx];
            }
            return m.text;
        }

        string CurrentStepText(Mission m) => m == null ? "" : m.Active ? NextHint(m).line : StoryStep(m);
        Vector3? SequentialQuestTarget(Mission m) => m != null && m.Active ? NextHint(m).at : null;

        void OpenQuestPanel()
        {
            if (mode != 1 && mode != 7) return;
            StopTouches();
            mode = 7;
            questPanelOpen = true;
            var tracked = ActiveTrackedMission();
            selectedQuestPanelId = RequestedMission()?.id ?? tracked?.id ?? JournalQuests().FirstOrDefault()?.id ?? "";
            DrawQuestPanel();
            Sfx("ui_page");
        }

        void CloseQuestPanel()
        {
            if (mode != 7) return;
            questPanelOpen = false;
            mode = 1;
            BuildPlayUI();
        }

        void UpdateQuestPanelInput()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame))
                CloseQuestPanel();
        }

        static string RankLabel(MissionRank r) => r switch
        {
            MissionRank.Mandatory => "Obrigatória",
            MissionRank.Optional => "Opcional",
            MissionRank.Event => "Evento",
            _ => "Secreta"
        };

        void DrawQuestPanel()
        {
            ClearUI();
            var body = Panel(1160, 690);
            Label("Diário de viagem", body, 36, 18, 620, 48, 34, parchment, true);
            Label($"{book.title}  ·  Biblioteca de Bolso", body, 38, 66, 680, 28, 18, golden);
            UI("Fechar (Q)", body, 956, 22, 168, 46, CloseQuestPanel, size: 18);

            var tracked = ActiveTrackedMission();
            var discovered = JournalQuests().Concat(new[]{tracked, RequestedMission()})
                .Where(m => m != null).Distinct()
                .OrderBy(m => m.done ? 2 : m.failed ? 3 : m.rank == MissionRank.Mandatory ? 0 : 1)
                .ToList();

            // Left column: discovered quests list
            var leftBg = SlicedPanel(body, 32, 108, 410, 546, new Color(0.14f, 0.11f, 0.18f, 0.92f)).rectTransform;
            Label($"Passagens ({discovered.Count})", leftBg, 18, 12, 374, 30, 20, golden, true);

            if (discovered.Count == 0)
            {
                Label("A página ainda está em branco.\nExplore as salas e fale com os personagens.", leftBg, 20, 62, 370, 90, 18, parchment);
            }
            else
            {
                int shownCount = Mathf.Min(discovered.Count, 9);
                for (int i = 0; i < shownCount; i++)
                {
                    var m = discovered[i];
                    bool isSel = m.id == selectedQuestPanelId;
                    bool isTrk = tracked == m;
                    string prefix = m.done ? "✓ " : m.failed ? "✕ " : isTrk ? "★ " : "• ";
                    string sub = m.done ? "Concluída" : m.failed ? "Falhou" : $"{RankLabel(m.rank)}" + (m.goal > 1 ? $" · {m.step}/{m.goal}" : "");
                    Color cardTint = isSel
                        ? new Color(0.38f, 0.28f, 0.48f, 0.98f)
                        : isTrk ? new Color(0.26f, 0.21f, 0.32f, 0.95f) : new Color(0.18f, 0.15f, 0.22f, 0.92f);

                    var card = Fill(leftBg, 14, 50 + i * 54, 382, 50, cardTint, 0, 1, Card);
                    card.raycastTarget = true;
                    var btn = card.gameObject.AddComponent<Button>();
                    btn.targetGraphic = card;
                    string capturedId = m.id;
                    btn.onClick.AddListener(() => { selectedQuestPanelId = capturedId; DrawQuestPanel(); });

                    Label(prefix + m.title, card.transform, 14, 1, 354, 26, 17, isTrk ? golden : parchment, true);
                    Label(sub + (isTrk ? (IsManuallyTracked(m) ? " · Rastreada" : " · Auto") : ""), card.transform, 14, 25, 354, 22, 14, new Color(0.82f, 0.78f, 0.72f));
                }
            }

            // Right column: selected quest story, reason, sequential steps & track button
            var rightBg = SlicedPanel(body, 460, 108, 668, 546, new Color(0.14f, 0.11f, 0.18f, 0.92f)).rectTransform;
            var sel = discovered.FirstOrDefault(m => m.id == selectedQuestPanelId) ?? discovered.FirstOrDefault();
            if (sel != null)
            {
                var lore = LoreFor(sel);
                string title = lore != null && !string.IsNullOrEmpty(lore.titulo) ? lore.titulo : sel.title;
                string resumo = lore != null && !string.IsNullOrEmpty(lore.resumo) ? lore.resumo : sel.text;
                string historia = lore != null && !string.IsNullOrEmpty(lore.historia) ? lore.historia : sel.text;
                void Paragraph(string text, float y, float height, int size, Color ink)
                {
                    var field = Label(text, rightBg, 25, y, 618, height, size, ink);
                    field.alignment = TextAnchor.UpperLeft;
                    field.horizontalOverflow = HorizontalWrapMode.Wrap;
                    field.resizeTextForBestFit = true;
                    field.resizeTextMinSize = 16;
                    field.resizeTextMaxSize = size;
                    field.lineSpacing = 1.08f;
                }
                bool leaf = sel == firstLeaf;
                string status = leaf ? "FOLHA ENCONTRADA" : RankLabel(sel.rank).ToUpperInvariant();
                if (sel.done) status += "   ·   CONCLUÍDA";
                else if (sel.failed) status += "   ·   ENCERRADA";
                else if (sel.goal > 1) status += $"   ·   {sel.step}/{sel.goal}";
                Label(status, rightBg, 24, 14, 620, 22, 15, golden, true);
                var heading = Label(title, rightBg, 23, 38, 622, 46, 30, parchment, true);
                heading.resizeTextForBestFit = true; heading.resizeTextMinSize = 21; heading.resizeTextMaxSize = 30;
                Fill(rightBg, 24, 90, 620, 2, new Color(.79f,.61f,.34f,.48f));
                Label(leaf ? "O que diz a folha?" : "O que aconteceu?", rightBg, 24, 100, 620, 30, 21, golden, true);
                Paragraph(leaf ? LostLeaves[selectedBook].line : historia, 135, 138, 20, parchment);
                if (sel.Active)
                {
                    var hint = NextHint(sel);
                    bool locked = !string.IsNullOrEmpty(hint.prerequisite);
                    Label(locked ? "O que falta antes?" : "Qual é o próximo passo?", rightBg, 24, 281, 620, 30, 21, golden, true);
                    Paragraph((locked ? hint.prerequisite + "  ·  " : "") + hint.line, 317, 74, 20, new Color(.68f,.94f,.88f));
                    Paragraph(locked ? "Depois, retome a missão. " + resumo : leaf ? "A tinta desperta quando você se aproxima." : resumo, 395, 73, 18, parchment);
                    if (!leaf && sel.found)
                    {
                        bool manual = IsManuallyTracked(sel);
                        UI(manual ? "Voltar à orientação automática" : "Seguir esta missão", rightBg, 24, 478, 620, 49,
                            () => { ToggleTrackMission(sel); DrawQuestPanel(); }, manual ? Ink("745139") : Ink("376352"), 19);
                    }
                }
                else
                {
                    Label(leaf ? "Aonde a pista levou?" : "Como terminou?", rightBg, 24, 281, 620, 30, 21, golden, true);
                    QuestDialogs().TryGetValue(sel.id, out var dialogData);
                    Paragraph(leaf ? mandatory.title + "  ·  " + (LoreFor(mandatory)?.resumo ?? mandatory.text)
                        : sel.failed ? "Esta passagem ficou incompleta. Você pode tentar de novo na próxima viagem."
                        : dialogData?.ending != null ? string.Join(" ", dialogData.ending) : resumo, 318, 185, 20, parchment);
                }
            }
        }
    }
}
