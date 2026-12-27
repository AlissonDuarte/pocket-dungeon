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
        Mission ActiveTrackedMission()
        {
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

        string CurrentStepText(Mission m)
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

        // Sequential concrete 3D target for the tracked quest (NPC -> item -> pedestal/gate -> enemies -> boss)
        Vector3? SequentialQuestTarget(Mission m)
        {
            if (m == null || !m.Active) return null;
            if (m.target != null)
            {
                Vector3 custom = m.target();
                if (custom.sqrMagnitude > 0.001f) return custom;
            }
            // Active escort/guide takes precedence while moving
            var guide = guides.FirstOrDefault(g => g.active && !g.ended && g.prop?.owner == m);
            if (guide != null)
            {
                if (guide.prop != null && Distance(guide.prop.position, hero.position) > guide.lead * 0.85f)
                    return guide.prop.position;
                if (guide.path != null && guide.path.Count > 0)
                    return guide.path[guide.path.Count - 1];
            }
            // Living quest foes (ambushes / duels)
            var foe = m.foes.Where(f => f.hp > 0 && f.body).OrderBy(f => Distance(f.body.position, hero.position)).FirstOrDefault();
            if (foe != null) return foe.body.position;

            // Next live interactive prop in sequential order (preferring interactables/hit targets over passive markers)
            var liveProps = m.props.Where(p => p.live).ToList();
            if (liveProps.Count > 0)
            {
                // If step > 0 and there are later props (e.g., return to NPC or deliver to gate/pedestal), pick the next appropriate one
                var actionable = liveProps.Where(p => p.use != null || p.hit != null || p.step != null).ToList();
                var pool = actionable.Count > 0 ? actionable : liveProps;
                return pool[0].position;
            }
            return m.origin.sqrMagnitude > 0.001f ? m.origin : (Vector3?)null;
        }

        void OpenQuestPanel()
        {
            if (mode != 1 && mode != 7) return;
            StopTouches();
            mode = 7;
            questPanelOpen = true;
            var tracked = ActiveTrackedMission();
            if (string.IsNullOrEmpty(selectedQuestPanelId) || !missions.Any(m => m.id == selectedQuestPanelId && m.found))
                selectedQuestPanelId = tracked?.id ?? missions.FirstOrDefault(m => m.found)?.id ?? "";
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
            Label("Diário de Quests", body, 36, 18, 620, 48, 34, parchment, true);
            Label($"{book.title}  ·  Quest Help sequencial", body, 38, 66, 680, 28, 18, golden);
            UI("Fechar (Q)", body, 956, 22, 168, 46, CloseQuestPanel, size: 18);

            var discovered = missions.Where(m => m.found)
                .OrderBy(m => m.done ? 2 : m.failed ? 3 : m.rank == MissionRank.Mandatory ? 0 : 1)
                .ToList();

            var tracked = ActiveTrackedMission();

            // Left column: discovered quests list
            var leftBg = SlicedPanel(body, 32, 108, 410, 546, new Color(0.14f, 0.11f, 0.18f, 0.92f)).rectTransform;
            Label($"Quests coletadas ({discovered.Count})", leftBg, 18, 12, 374, 30, 20, golden, true);

            if (discovered.Count == 0)
            {
                Label("Nenhuma quest coletada ainda.\nExplore as salas e fale com os personagens.", leftBg, 20, 62, 370, 90, 18, parchment);
            }
            else
            {
                int shownCount = Mathf.Min(discovered.Count, 7);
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

                    var card = Fill(leftBg, 14, 52 + i * 68, 382, 60, cardTint, 0, 1, Card);
                    card.raycastTarget = true;
                    var btn = card.gameObject.AddComponent<Button>();
                    btn.targetGraphic = card;
                    string capturedId = m.id;
                    btn.onClick.AddListener(() => { selectedQuestPanelId = capturedId; DrawQuestPanel(); });

                    Label(prefix + m.title, card.transform, 14, 6, 354, 26, 18, isTrk ? golden : parchment, true);
                    Label(sub + (isTrk ? (IsManuallyTracked(m) ? " · Rastreada" : " · Auto") : ""), card.transform, 14, 32, 354, 22, 14, new Color(0.82f, 0.78f, 0.72f));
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
                string[] etapas = lore?.etapas != null && lore.etapas.Length > 0 ? lore.etapas : new[] { sel.text };
                int curIdx = CurrentStepIndex(sel, lore);

                Label(title, rightBg, 24, 16, 620, 38, 28, golden, true);
                string statusTag = sel.done ? "CONCLUÍDA" : sel.failed ? "FALHOU" : $"{RankLabel(sel.rank).ToUpperInvariant()}  ·  {sel.step}/{sel.goal}";
                Label(statusTag, rightBg, 24, 54, 620, 24, 15, new Color(0.76f, 0.88f, 0.82f), true);

                var resLbl = Label(resumo, rightBg, 24, 86, 620, 48, 18, parchment, true);
                resLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                resLbl.alignment = TextAnchor.UpperLeft;

                Label("História e motivo", rightBg, 24, 142, 620, 26, 17, golden, true);
                var histLbl = Label(historia, rightBg, 24, 170, 620, 120, 16, new Color(0.92f, 0.87f, 0.78f));
                histLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                histLbl.alignment = TextAnchor.UpperLeft;

                Label("Passo a passo (Quest Help)", rightBg, 24, 298, 620, 26, 17, golden, true);
                var stepsLines = new List<string>();
                for (int i = 0; i < etapas.Length; i++)
                {
                    if (sel.done || i < curIdx)
                        stepsLines.Add($"<color=#8ED89B>✓ {i + 1}. {etapas[i]}</color>");
                    else if (i == curIdx && sel.Active)
                        stepsLines.Add($"<color=#FFD468><b>▶ {i + 1}. {etapas[i]}</b></color>");
                    else
                        stepsLines.Add($"<color=#A8A0B2>○ {i + 1}. {etapas[i]}</color>");
                }
                var stLbl = Label(string.Join("\n", stepsLines), rightBg, 24, 328, 620, 146, 16, parchment);
                stLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                stLbl.verticalOverflow = VerticalWrapMode.Overflow;
                stLbl.alignment = TextAnchor.UpperLeft;
                stLbl.supportRichText = true;
                stLbl.lineSpacing = 1.15f;

                if (sel.Active)
                {
                    bool manual = IsManuallyTracked(sel);
                    string btnLabel = manual ? "Desmarcar (voltar ao automático)" : "Rastrear esta quest no Quest Help";
                    Color btnTint = manual ? new Color(0.45f, 0.34f, 0.22f, 0.98f) : new Color(0.24f, 0.42f, 0.32f, 0.98f);
                    UI(btnLabel, rightBg, 24, 480, 620, 48, () => { ToggleTrackMission(sel); DrawQuestPanel(); }, btnTint, 18);
                }
            }
        }
    }
}
