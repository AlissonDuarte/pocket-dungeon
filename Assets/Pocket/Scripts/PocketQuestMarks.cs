using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // v21: red 3D question marks floating over quest objects/NPCs, an edge pointer when the current
    // target is off screen, and a clear banner with the current step. Art: Tools/make_quest_marks.py.
    public sealed partial class PocketGame
    {
        sealed class QuestMark
        {
            public RectTransform root, pointer;
            public Image icon, arrow;
            public Text distance;
        }

        const float MainMarkSize = 118f, SideMarkSize = 68f;
        const int MaxSideMarks = 6;

        RectTransform questMarkLayer, stepBanner;
        Text stepBannerTitle, stepBannerText;
        readonly List<QuestMark> questMarks = new();
        readonly List<(Vector3 at, float height)> sideTargets = new();
        readonly Dictionary<GameObject, float> markHeights = new();

        void BuildQuestMarks()
        {
            questMarks.Clear();
            markHeights.Clear();
            questMarkLayer = R("Marcadores de quest", ui, 0, 0, 0, 0);
            questMarkLayer.anchorMin = Vector2.zero; questMarkLayer.anchorMax = Vector2.one;
            questMarkLayer.pivot = new Vector2(.5f, .5f);
            questMarkLayer.offsetMin = questMarkLayer.offsetMax = Vector2.zero;

            var plate = Fill(ui, -300, -150, 600, 78, NightInk, .5f, 0, Card);
            plate.raycastTarget = false;
            stepBanner = plate.rectTransform;
            var badge = Fill(stepBanner, 10, 9, 60, 60, Color.white, 0, 1, UiSprite("quest_mark"));
            badge.preserveAspect = true;
            badge.raycastTarget = false;
            stepBannerTitle = Label("", stepBanner, 80, 6, 508, 22, 15, golden, true);
            stepBannerText = Label("", stepBanner, 80, 28, 508, 46, 19, parchment, true);
            stepBannerText.horizontalOverflow = HorizontalWrapMode.Wrap;
            stepBannerText.resizeTextForBestFit = true;
            stepBannerText.resizeTextMinSize = 13; stepBannerText.resizeTextMaxSize = 19;
            plate.gameObject.SetActive(false);
        }

        QuestMark MarkAt(int index)
        {
            while (questMarks.Count <= index)
            {
                var mark = new QuestMark { root = R("Interrogacao", questMarkLayer, 0, 0, 10, 10, 0, 0) };
                mark.root.anchorMin = mark.root.anchorMax = mark.root.pivot = new Vector2(.5f, .5f);
                mark.icon = Centered(mark.root, "quest_mark", MainMarkSize);
                mark.arrow = Centered(mark.root, "quest_pointer", 76);
                mark.pointer = mark.arrow.rectTransform;
                mark.distance = Label("", mark.root, -40, 0, 80, 22, 16, parchment, true, true);
                questMarks.Add(mark);
            }
            return questMarks[index];
        }

        Image Centered(Transform parent, string art, float size)
        {
            var image = Fill(parent, 0, 0, size, size, Color.white, .5f, .5f, UiSprite(art));
            image.rectTransform.pivot = new Vector2(.5f, .5f);
            image.rectTransform.anchoredPosition = Vector2.zero;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        // Head height of whatever stands at the target, so the mark floats just above it.
        float MarkHeight(GameObject model)
        {
            if (!model) return 1.9f;
            if (markHeights.TryGetValue(model, out var height)) return height;
            float top = float.MinValue;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
                if (r is MeshRenderer || r is SkinnedMeshRenderer) top = Mathf.Max(top, r.bounds.max.y);
            height = top == float.MinValue ? 1.9f : Mathf.Clamp(top - model.transform.position.y + .25f, 1.1f, 2.7f);
            return markHeights[model] = height;
        }

        float HeightAt(Vector3 at)
        {
            var prop = missionProps.FirstOrDefault(p => p.live && p.model && Distance(p.position, at) < .6f);
            if (prop != null) return MarkHeight(prop.model);
            var foe = foes.Find(f => f.hp > 0 && f.body && Distance(f.body.position, at) < .6f);
            return foe != null ? MarkHeight(foe.body.gameObject) : 1.9f;
        }

        // The quest shown to the player: the tracked one, or the mandatory one before it is discovered.
        Mission MarkedMission() => ActiveTrackedMission() ?? (mandatory != null && mandatory.Active ? mandatory : null);

        void CollectSideTargets(Mission main, Vector3? mainAt)
        {
            sideTargets.Clear();
            void Add(Vector3 at, float height)
            {
                if (sideTargets.Count >= MaxSideMarks) return;
                if (mainAt is Vector3 m && Distance(m, at) < 1.2f) return;
                if (sideTargets.Any(s => Distance(s.at, at) < 1.2f)) return;
                sideTargets.Add((at, height));
            }
            // Other interactables of the current quest (passive floor triggers stay hidden: puzzles).
            if (main != null)
                foreach (var p in main.props)
                    if (p.live && p.model && p.model.activeInHierarchy && (p.use != null || p.hit != null))
                        Add(p.position, MarkHeight(p.model));
            // Next step of every other quest already collected.
            foreach (var other in ShownMissions())
                if (other != main && SequentialQuestTarget(other) is Vector3 at)
                    Add(at, HeightAt(at));
        }

        void DrawQuestMarks()
        {
            if (!questMarkLayer || !hero) return;
            var main = MarkedMission();
            Vector3? mainAt = main != null ? SequentialQuestTarget(main) : null;
            CollectSideTargets(main, mainAt);
            DrawStepBanner(main);

            int used = 0;
            if (mainAt is Vector3 goal) PlaceMark(MarkAt(used++), goal, HeightAt(goal), true);
            foreach (var side in sideTargets) PlaceMark(MarkAt(used++), side.at, side.height, false);
            for (int i = used; i < questMarks.Count; i++) questMarks[i].root.gameObject.SetActive(false);
        }

        void DrawStepBanner(Mission main)
        {
            if (!stepBanner) return;
            bool show = main != null && main.found;
            stepBanner.gameObject.SetActive(show);
            if (!show) return;
            var lore = LoreFor(main);
            int total = lore?.etapas != null && lore.etapas.Length > 0 ? lore.etapas.Length : 1;
            int step = Mathf.Min(CurrentStepIndex(main, lore), total - 1);
            stepBannerTitle.text = $"{main.title.ToUpperInvariant()}  ·  PASSO {step + 1}/{total}";
            stepBannerText.text = CurrentStepText(main);
        }

        void PlaceMark(QuestMark mark, Vector3 at, float height, bool main)
        {
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector3 screen = view.WorldToScreenPoint(at + Vector3.up * height);
            bool behind = screen.z <= 0f;
            if (behind) screen = new Vector3(view.pixelWidth - screen.x, 0f, screen.z);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(questMarkLayer, screen, camera, out var local);
            Rect area = questMarkLayer.rect;
            // Margins keep the edge pointer clear of the quest panel, minimap, buttons and step banner.
            var safe = Rect.MinMaxRect(area.xMin + 110, area.yMin + 220, area.xMax - 290, area.yMax - 290);
            bool off = behind || local.x < area.xMin + 30 || local.x > area.xMax - 30 || local.y < area.yMin + 30 || local.y > area.yMax - 30;

            // Only the current target gets an edge pointer; secondary marks just leave the screen.
            mark.root.gameObject.SetActive(main || !off);
            if (!main && off) return;

            float size = main ? MainMarkSize : SideMarkSize;
            float wave = Mathf.Sin(Time.unscaledTime * (main ? 4.2f : 3f) + at.x);
            mark.icon.rectTransform.sizeDelta = Vector2.one * size * (main ? 1f + wave * .05f : 1f);
            mark.pointer.gameObject.SetActive(off);
            mark.distance.gameObject.SetActive(off);
            if (!off)
            {
                local.y = Mathf.Min(local.y + size * .3f, area.yMax - 130); // below the place name
                mark.root.anchoredPosition = local - area.center + new Vector2(0, wave * (main ? 7f : 4f));
                return;
            }

            Vector2 centre = safe.center, way = local - centre;
            float fit = Mathf.Min(safe.width * .5f / Mathf.Max(1f, Mathf.Abs(way.x)), safe.height * .5f / Mathf.Max(1f, Mathf.Abs(way.y)));
            Vector2 edge = centre + way * fit;
            Vector2 dir = way.normalized;
            mark.root.anchoredPosition = edge - area.center;
            mark.pointer.anchoredPosition = dir * (size * .68f + wave * 5f);
            mark.pointer.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            mark.distance.rectTransform.anchorMin = mark.distance.rectTransform.anchorMax = new Vector2(.5f, .5f);
            mark.distance.rectTransform.anchoredPosition = new Vector2(-40, -size * .45f);
            mark.distance.text = $"{Mathf.RoundToInt(Distance(hero.position, at))} m";
        }

        // ---------- v21 capture ----------
        IEnumerator<object> V21Film(string folder)
        {
            OpenBook(0);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            var quest = missions.FirstOrDefault(m => m.props.Any(p => p.prompt == Talkative)) ?? mandatory;
            quest.found = true;
            trackedMissionId = quest.id;
            Vector3 goal = SequentialQuestTarget(quest) ?? quest.origin;
            var shots = new (string name, Vector3 offset)[] { ("v21_icone_alvo", new Vector3(0, 0, -3.5f)), ("v21_icone_fora_da_tela", new Vector3(17f, 0, -13f)) };
            foreach (var shot in shots)
            {
                Vector3 spot = goal + shot.offset;
                if (!board.Tiles.ContainsKey(Board.Key(spot)))
                    spot = board.Tiles.Values.Select(t => board.Center(t)).OrderBy(c => Distance(c, goal + shot.offset)).First();
                spot.y = board.Height(spot.x, spot.z);
                hero.position = spot;
                var tile = board.Tiles[Board.Key(spot)];
                if (tile.area >= 0) currentArea = tile.area;
                CameraFollow(true);
                statusClock = 0; missionPrompt = "";
                for (int i = 0; i < 8; i++) yield return null;
                mode = 1;
                DrawPlayStatus();
                Still(folder, shot.name);
            }
            view.targetTexture = null;
            Debug.Log("POCKET V21 OK");
            Application.Quit();
        }

        // ---------- v21 QA ----------
        void TestV21(Action<bool, string> Check)
        {
            var mark = Resources.Load<Texture2D>("Pocket/UI/quest_mark");
            Check(mark && mark.width >= 256 && Resources.Load<Texture2D>("Pocket/UI/quest_pointer"), "Arte da interrogação e da seta carregadas");

            OpenBook(0);
            var quest = missions.FirstOrDefault(m => m.props.Any(p => p.prompt == Talkative)) ?? mandatory;
            quest.found = true;
            trackedMissionId = quest.id;
            CameraFollow(true);
            DrawPlayStatus();
            Check(questMarks.Count > 0 && questMarks[0].root.gameObject.activeSelf, $"Interrogação sobre o alvo do passo atual de '{quest.title}'");
            Check(stepBanner.gameObject.activeSelf && stepBannerText.text == CurrentStepText(quest), $"Passo atual na tela: '{stepBannerText.text}'");

            Vector3 goal = SequentialQuestTarget(quest).Value;
            var home = hero.position;
            hero.position = goal + new Vector3(60, 0, 40);
            CameraFollow(true);
            DrawPlayStatus();
            Check(questMarks[0].pointer.gameObject.activeSelf && questMarks[0].distance.text.EndsWith(" m"), "Alvo fora da tela mostra a direção e a distância");
            hero.position = home;
            CameraFollow(true);

            foreach (var m in missions) m.done = true;
            DrawPlayStatus();
            Check(questMarks.All(q => !q.root.gameObject.activeSelf) && !stepBanner.gameObject.activeSelf, "Quests concluídas removem os ícones e o passo");

            // Footsteps: silent while idle, one per foot touchdown while running, silent again on stop.
            OpenBook(0);
            action = 0; health = maxHealth;
            PlayHero(RunClip, 1f, true);
            var rig = RigOf(costume);
            var st = rig?.anim[RunClip];
            Check(st != null && rig.now == RunClip, "Animação de corrida do herói disponível");
            if (st == null) return;
            runContacts = null; lastRunPhase = -1f;
            recordSfxHistory = true;
            var contacts = RunContacts(rig, st);
            Check(contacts.Length == 2 && Mathf.Abs(Mathf.Abs(contacts[1] - contacts[0]) - .5f) < .2f,
                $"Contatos dos pés lidos do clipe ({string.Join(", ", contacts.Select(c => c.ToString("0.00")))})");

            int Steps(int frames, float advance, float moved)
            {
                int count = 0;
                for (int i = 0; i < frames; i++)
                {
                    st.normalizedTime += advance;
                    sfxClock += 0.2f;
                    sfxHistoryLog.Clear();
                    UpdateFootstepSfx(moved, false);
                    count += sfxHistoryLog.Count(k => k.StartsWith("hero_step_"));
                }
                return count;
            }

            st.normalizedTime = .05f;
            int running = Steps(200, .02f, .1f);
            Check(running >= 7 && running <= 9, $"4 ciclos de corrida = {running} passos (2 por ciclo)");
            Check(Steps(100, .02f, 0f) == 0, "Herói parado não faz som de passo");
            recordSfxHistory = false;

            Check(BaseCaveMusicGain >= .4f && BaseCaveMusicGain < SfxBaseGain && TenseCaveMusicGain < SfxBaseGain,
                $"Música {BaseCaveMusicGain:0.00}/{TenseCaveMusicGain:0.00} abaixo dos efeitos {SfxBaseGain:0.00}");
        }
    }
}
