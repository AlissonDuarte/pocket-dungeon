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
        const float StepToastSeconds = 3f;
        string stepToastKey;
        float stepToastLeft;
        readonly List<QuestMark> questMarks = new();
        readonly List<(Vector3 at, float height)> sideTargets = new();
        readonly Dictionary<GameObject, float> markHeights = new();

        void BuildQuestMarks()
        {
            questMarks.Clear(); stepClock = 0;
            markHeights.Clear();
            questMarkLayer = R("Marcadores de quest", ui, 0, 0, 0, 0);
            questMarkLayer.anchorMin = Vector2.zero; questMarkLayer.anchorMax = Vector2.one;
            questMarkLayer.pivot = new Vector2(.5f, .5f);
            questMarkLayer.offsetMin = questMarkLayer.offsetMax = Vector2.zero;

            var plate = Fill(ui, -290, -250, 490, 78, NightInk, .5f, 0, Card);
            plate.raycastTarget = false;
            stepBanner = plate.rectTransform;
            var badge = Fill(stepBanner, 10, 9, 60, 60, Color.white, 0, 1, UiSprite("quest_mark"));
            badge.preserveAspect = true;
            badge.raycastTarget = false;
            stepBannerTitle = Label("", stepBanner, 78, 6, 400, 22, 15, golden, true);
            stepBannerText = Label("", stepBanner, 78, 28, 400, 46, 18, parchment, true);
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
        Mission MarkedMission() => ActiveTrackedMission();

        void CollectSideTargets(Mission main, Vector3? mainAt)
        {
            sideTargets.Clear();
            if (Opening || fighting >= 0) return;
            void Add(Vector3 at, float height)
            {
                if (sideTargets.Count >= MaxSideMarks) return;
                if (mainAt is Vector3 m && Distance(m, at) < 1.2f) return;
                if (sideTargets.Any(s => Distance(s.at, at) < 1.2f)) return;
                sideTargets.Add((at, height));
            }
            // Next step of every other quest already collected.
            foreach (var other in ShownMissions())
                if (other != main && SequentialQuestTarget(other) is Vector3 at)
                    Add(at, HeightAt(at));
        }

        void DrawQuestMarks()
        {
            if (!questMarkLayer || !hero) return;
            var main = MarkedMission();
            bool inRoomFight = fighting >= 0 && !cleared.Contains(fighting) && foes.Any(f => f.hp > 0 && f.body && !f.summoned);
            bool inAmbush = main != null && main.foes.Any(f => f.hp > 0 && f.body);
            Vector3? mainAt = main != null && !inRoomFight && !inAmbush ? SequentialQuestTarget(main) : null;
            CollectSideTargets(main, mainAt);
            DrawStepBanner(main);

            int used = 0;
            UpdateAreaHalo(main != null && main.Active && mainAt.HasValue && NextHint(main).wide ? mainAt : null);
            if (mainAt is Vector3 goal) PlaceMark(MarkAt(used++), goal, HeightAt(goal), true);
            foreach (var side in sideTargets) PlaceMark(MarkAt(used++), side.at, side.height, false);
            for (int i = used; i < questMarks.Count; i++) questMarks[i].root.gameObject.SetActive(false);
        }

        // Secret quests: a wide soft circle on the floor marks the area, the "?" does not sit on the object.
        GameObject areaHalo;
        void UpdateAreaHalo(Vector3? center)
        {
            if (!center.HasValue) { if (areaHalo) areaHalo.SetActive(false); return; }
            if (!areaHalo)
            {
                areaHalo = new GameObject("CirculoDeBusca", typeof(MeshFilter), typeof(MeshRenderer));
                if (world) areaHalo.transform.SetParent(world, false);
                areaHalo.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
                var mat = new Material(PocketFx.Mat(true, PocketFx.SoftDot(), "quest_area_halo"));
                mat.SetColor("_BaseColor", new Color(1.5f, 1.15f, .35f, .5f));
                var r = areaHalo.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            var at = center.Value;
            areaHalo.transform.position = new Vector3(at.x, board.Height(at.x, at.z) + .06f, at.z);
            areaHalo.transform.localScale = new Vector3(SecretRadius * 2f, 1f, SecretRadius * 2f);
            areaHalo.SetActive(true);
        }

        float stepClock; Mission stepMission;
        void DrawStepBanner(Mission main)
        {
            if (!stepBanner) return;
            if (main == null) { stepBanner.gameObject.SetActive(false); stepToastKey = null; stepMission = null; return; }
            stepClock -= Time.unscaledDeltaTime;
            if (!captureMode && main == stepMission && stepClock > 0)
            {
                stepToastLeft -= Time.unscaledDeltaTime;
                SetActive(stepBanner, stepToastLeft > 0f);
                return;
            }
            stepClock = .25f; stepMission = main;
            var lore = LoreFor(main);
            int total = lore?.etapas != null && lore.etapas.Length > 0 ? lore.etapas.Length : 1;
            int step = Mathf.Min(CurrentStepIndex(main, lore), total - 1);
            stepBannerTitle.text = $"{main.title.ToUpperInvariant()}  ·  PASSO {step + 1}/{total}";
            stepBannerText.text = CurrentStepText(main);
            // Aviso temporário: aparece quando o passo muda e some sozinho; o passo continua no canto superior esquerdo.
            string key = $"{main.title}|{step}|{stepBannerText.text}";
            if (key != stepToastKey) { stepToastKey = key; stepToastLeft = StepToastSeconds; }
            else if (!captureMode) stepToastLeft -= Time.unscaledDeltaTime;
            stepBanner.gameObject.SetActive(stepToastLeft > 0f);
        }

        void PlaceMark(QuestMark mark, Vector3 at, float height, bool main)
        {
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector3 screen = view.WorldToScreenPoint(at + Vector3.up * height);
            bool behind = screen.z <= 0f;
            if (behind) screen = new Vector3(view.pixelWidth - screen.x, 0f, screen.z);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(questMarkLayer, screen, camera, out var local);
            Rect area = questMarkLayer.rect;
            var safe = Rect.MinMaxRect(area.xMin + 100, area.yMin + 180, area.xMax - 110, area.yMax - 205);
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
                Vector2 placed = KeepMarkClearOfHud(local, area, Vector2.zero, size * .54f, false);
                mark.root.anchoredPosition = placed - area.center + new Vector2(0, wave * (main ? 7f : 4f));
                return;
            }

            Vector2 centre = safe.center, way = local - centre;
            float fit = Mathf.Min(safe.width * .5f / Mathf.Max(1f, Mathf.Abs(way.x)), safe.height * .5f / Mathf.Max(1f, Mathf.Abs(way.y)));
            Vector2 edge = centre + way * fit;
            Vector2 dir = way.sqrMagnitude > .001f ? way.normalized : Vector2.right;
            float pointerReach = size * .68f + 5f;
            edge = KeepMarkClearOfHud(edge, area, dir * pointerReach, size * .62f, true);
            mark.root.anchoredPosition = edge - area.center;
            mark.pointer.anchoredPosition = dir * (size * .68f + wave * 5f);
            mark.pointer.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            mark.distance.rectTransform.anchorMin = mark.distance.rectTransform.anchorMax = new Vector2(.5f, .5f);
            mark.distance.rectTransform.anchoredPosition = new Vector2(-40, -size * .45f);
            mark.distance.text = $"{Mathf.RoundToInt(Distance(hero.position, at))} m";
        }

        // Mantém o marcador de quest (ícone, distância e seta) fora de todos os botões de toque, joystick, minimapa e banner de passo.
        static readonly Vector3[] hudCorners = new Vector3[4];

        bool LocalRectInLayer(RectTransform rt, out Rect r)
        {
            r = default;
            if (!rt || !rt.gameObject.activeInHierarchy || !questMarkLayer) return false;
            rt.GetWorldCorners(hudCorners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = questMarkLayer.InverseTransformPoint(hudCorners[i]);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return r.width > 1f && r.height > 1f;
        }

        void CollectHudObstacles(List<(Vector2 center, float radius)> circles, List<Rect> boxes)
        {
            circles.Clear();
            boxes.Clear();
            void AddButton(TouchButton b)
            {
                if (b == null || !LocalRectInLayer(b.root, out var br)) return;
                float visR = Mathf.Max(br.width, br.height) * .455f + 16f;
                circles.Add((br.center, visR));
            }
            AddButton(attackButton);
            AddButton(dodgeButton);
            AddButton(useButton);
            AddButton(swapButton);
            for (int i = 0; i < SpellSlotCount; i++) AddButton(spellButtons[i]);
            if (LocalRectInLayer(stickBase, out var sr))
                circles.Add((sr.center, Mathf.Max(sr.width, sr.height) * .5f + 18f));
            if (LocalRectInLayer(stepBanner, out var stepR))
                boxes.Add(Rect.MinMaxRect(stepR.xMin - 14f, stepR.yMin - 14f, stepR.xMax + 14f, stepR.yMax + 14f));
            void AddBox(RectTransform rt, float gap = 8f)
            {
                if (LocalRectInLayer(rt, out var r)) boxes.Add(Rect.MinMaxRect(r.xMin - gap, r.yMin - gap, r.xMax + gap, r.yMax + gap));
            }
            AddBox(minimap, 14f);
            AddBox(pauseRect, 4f); AddBox(bossCamBtnRect, 4f);
            AddBox((RectTransform)hud.header.objectivePanel.transform);
            AddBox(bossPanel); AddBox(bossPanel2);
            foreach (var slot in hud.consumables.slots) AddBox((RectTransform)slot.transform);
            // Só a faixa central do aviso, que é mais larga que o texto.
            if (hint && !string.IsNullOrEmpty(hint.text) && LocalRectInLayer(hint.rectTransform, out var note))
                boxes.Add(Rect.MinMaxRect(note.center.x - 190f, note.yMin, note.center.x + 190f, note.yMax));
        }

        bool PointOverlapsHud(Vector2 pos, Vector2 pointerOffset, float radius, bool hasPointer,
            List<(Vector2 center, float radius)> circles, List<Rect> boxes)
        {
            Vector2 tip = pos + pointerOffset;
            float tipR = 34f;
            foreach (var c in circles)
            {
                if (Vector2.Distance(pos, c.center) < radius + c.radius) return true;
                if (hasPointer && Vector2.Distance(tip, c.center) < tipR + c.radius) return true;
            }
            foreach (var b in boxes)
            {
                var exp = Rect.MinMaxRect(b.xMin - radius, b.yMin - radius, b.xMax + radius, b.yMax + radius);
                if (exp.Contains(pos)) return true;
                if (hasPointer)
                {
                    var expTip = Rect.MinMaxRect(b.xMin - tipR, b.yMin - tipR, b.xMax + tipR, b.yMax + tipR);
                    if (expTip.Contains(tip)) return true;
                }
            }
            return false;
        }

        // Objetivo ou barras de chefe, o que estiver na tela.
        bool TopPlate(out Rect plate)
        {
            bool any = false; Rect all = default;
            void Add(RectTransform rt)
            {
                if (!LocalRectInLayer(rt, out var r)) return;
                all = any ? Rect.MinMaxRect(Mathf.Min(all.xMin, r.xMin), Mathf.Min(all.yMin, r.yMin), Mathf.Max(all.xMax, r.xMax), Mathf.Max(all.yMax, r.yMax)) : r;
                any = true;
            }
            Add((RectTransform)hud.header.objectivePanel.transform); Add(bossPanel); Add(bossPanel2);
            plate = all; return any;
        }

        static readonly List<(Vector2 center, float radius)> markCircles = new(16);
        static readonly List<Rect> markBoxes = new(16);

        Vector2 KeepMarkClearOfHud(Vector2 desired, Rect area, Vector2 pointerOffset, float radius, bool hasPointer)
        {
            var circles = markCircles; var boxes = markBoxes;
            CollectHudObstacles(circles, boxes);
            if (circles.Count == 0 && boxes.Count == 0) return desired;

            float padX = hasPointer ? 96f : 56f;
            float padYBottom = hasPointer ? 88f : 56f;
            float padYTop = hasPointer ? 128f : 110f;
            Rect bounds = Rect.MinMaxRect(area.xMin + padX, area.yMin + padYBottom, area.xMax - padX, area.yMax - padYTop);
            Vector2 Clamp(Vector2 v) => new Vector2(Mathf.Clamp(v.x, bounds.xMin, bounds.xMax), Mathf.Clamp(v.y, bounds.yMin, bounds.yMax));

            Vector2 p = Clamp(desired);
            // Alvo para cima: a placa do topo tomaria o lugar; o marcador vai para o lado dela em vez de descer até o herói.
            if (hasPointer && TopPlate(out var plate) && p.y > plate.yMin - radius - 40f && p.x > plate.xMin - radius && p.x < plate.xMax + radius)
                p = Clamp(new Vector2(plate.xMax + radius + Mathf.Max(0f, -pointerOffset.x) + 12f, p.y));
            if (!PointOverlapsHud(p, pointerOffset, radius, hasPointer, circles, boxes)) return p;

            // Relaxamento iterativo empurrando para fora de botões, joystick, minimapa e banner de passo.
            for (int iter = 0; iter < 10; iter++)
            {
                bool moved = false;
                foreach (var c in circles)
                {
                    Vector2 d = p - c.center;
                    float minD = radius + c.radius + 4f;
                    float dist = d.magnitude;
                    if (dist < minD)
                    {
                        Vector2 push = dist > .01f ? d / dist : (area.center - c.center).normalized;
                        p = c.center + push * minD;
                        moved = true;
                    }
                    if (hasPointer)
                    {
                        Vector2 tipD = (p + pointerOffset) - c.center;
                        float tipMin = 34f + c.radius + 4f;
                        float tipDist = tipD.magnitude;
                        if (tipDist < tipMin)
                        {
                            Vector2 push = tipDist > .01f ? tipD / tipDist : (area.center - c.center).normalized;
                            p += push * (tipMin - tipDist);
                            moved = true;
                        }
                    }
                }
                foreach (var b in boxes)
                {
                    var exp = Rect.MinMaxRect(b.xMin - radius, b.yMin - radius, b.xMax + radius, b.yMax + radius);
                    if (exp.Contains(p))
                    {
                        float dl = p.x - exp.xMin, dr = exp.xMax - p.x, db = p.y - exp.yMin, dt = exp.yMax - p.y;
                        float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(db, dt));
                        if (m == dt) p.y = exp.yMax + 4f;
                        else if (m == dl) p.x = exp.xMin - 4f;
                        else if (m == dr) p.x = exp.xMax + 4f;
                        else p.y = exp.yMin - 4f;
                        moved = true;
                    }
                }
                p = Clamp(p);
                if (!moved && !PointOverlapsHud(p, pointerOffset, radius, hasPointer, circles, boxes)) return p;
            }
            if (!PointOverlapsHud(p, pointerOffset, radius, hasPointer, circles, boxes)) return p;

            // Fallback determinístico em anéis concêntricos para nunca ficar preso entre botões no canto.
            Vector2 best = p;
            float bestDist = float.MaxValue;
            for (float r = 60f; r <= 540f; r += 45f)
            {
                for (int a = 0; a < 24; a++)
                {
                    float ang = a * (Mathf.PI * 2f / 24f);
                    Vector2 cand = Clamp(desired + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r);
                    if (PointOverlapsHud(cand, pointerOffset, radius, hasPointer, circles, boxes)) continue;
                    float d = (cand - desired).sqrMagnitude;
                    if (d < bestDist) { bestDist = d; best = cand; }
                }
                if (bestDist < float.MaxValue) return best;
            }
            return Clamp(area.center);
        }

        bool QuestMarkOverlapsTouchHud(QuestMark mark)
        {
            if (mark == null || !mark.root || !mark.root.gameObject.activeInHierarchy || !questMarkLayer) return false;
            var circles = new List<(Vector2 center, float radius)>(8);
            var boxes = new List<Rect>(4);
            CollectHudObstacles(circles, boxes);
            Vector2 pos = mark.root.anchoredPosition + questMarkLayer.rect.center;
            bool hasPtr = mark.pointer && mark.pointer.gameObject.activeSelf;
            Vector2 ptrOff = hasPtr ? mark.pointer.anchoredPosition : Vector2.zero;
            float rad = mark.icon.rectTransform.sizeDelta.x * .48f;
            return PointOverlapsHud(pos, ptrOff, rad, hasPtr, circles, boxes);
        }

        // ---------- v21 capture ----------
        IEnumerator<object> V21Film(string folder)
        {
            OpenBook(0); FinishFirstLeaf();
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

            OpenBook(0); FinishFirstLeaf();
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
            OpenBook(0); FinishFirstLeaf();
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
