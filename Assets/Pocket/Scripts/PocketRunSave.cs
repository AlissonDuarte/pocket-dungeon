// Run save: the dungeon in progress lives inside journal.json, so rewards and world are written atomically together.
// Restore = rebuild the dungeon with the same random seed, then lay the saved values over it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace PocketDungeon
{
    [Serializable] class RunFoe { public string id, skin; public float skinSize, hp, max; public Vector3 position; public bool boss, elite, summoned, listed; public int mission, phase; }
    [Serializable] class RunProp { public string tag, prompt; public Vector3 position; public bool live, stepped, use, hit, blast, step; }
    [Serializable] class RunMission { public bool found, done, failed, restart; public int step, goal, coins, crystals; public string text; }
    [Serializable] class RunItem { public string kind; public Vector3 position; public int area, id; public bool used; }
    [Serializable] class RunDrop { public int kind, quantity; public string outfit; public Vector3 position; }
    [Serializable] class RunValue { public int owner; public string field, value; }
    [Serializable] class RunNode { public int index; public bool active; public Vector3 position, scale; public Quaternion rotation; public string color; }

    [Serializable] class RunSave
    {
        public int pendingLeaf;
        public int format = 1, book, difficulty, seed, area, fighting, wave, combo, mode, nodeCount, propCount, ownerCount;
        public float time, health, special, cooldown, areaClock, poison, chill, barrier, sealClock;
        public float mana = -1f;
        public Vector3 position, forward;
        public List<string> blessings = new(); public List<int> cleared = new(), visited = new(), carried = new(), delivered = new(), choices = new(), warm = new();
        public List<Vector3> hearths = new();
        public List<RunMission> missions = new(); public List<RunProp> props = new(); public List<RunItem> items = new();
        public List<RunFoe> foes = new(); public List<RunDrop> drops = new(); public List<RunValue> values = new(), bonus = new(); public List<RunNode> nodes = new();
        public string tracked, following, seenDialogs;
    }

    public sealed partial class PocketGame
    {
        static readonly string[] BonusFields = {
            "attackTime90","poisonProof","freezeProof","toadTime","grimoireTime","undeadBonus","stoneBonus","forgeBonus","pharaohBonus","anvilBurn",
            "lanternGuard","acidFlask","mapRevealed","sandHits","grimoireSkill","grimoireRooms","squireGift","missionDamageTaken","doubledBlessing",
            "mudFish","riddleAnswer","chirps","coreQuest","pageQuest","coreGear","scribePage",
            "spell","spellClock","solarLeft",
            "runArm","runShield","runGrimoire","grimoireCd","grimoireCdMax",
            "radiant","steelWindow","shadowCrit","healClock","skillsCast","steelStacks","glacial",
            "runBoonOffers","combatRoomsCleared",
            "lifePotions","manaPotions","lifePotionRest","manaPotionRest" };

        class NodeState { public Transform node; public bool active; public Vector3 position, scale; public Quaternion rotation; public Renderer renderer; public Material material; }

        readonly List<NodeState> runNodes = new();
        readonly List<(object target, Mission mission)> runOwners = new();
        readonly List<Delegate[]> runWiring = new();
        readonly List<Delegate> runTicks = new();
        readonly List<Action> restoreHooks = new();
        int runSeed, runPropBase, runGuideBase;
        int[] pendingChoices;
        float autoSaveClock;
        bool runDirty, runRestoring;

        bool SavingAllowed => !captureMode || !string.IsNullOrEmpty(Journal.OverrideFilePath);

        // Called by every journal.Write(), so a reward never reaches disk without the world that paid for it.
        void RefreshRun(Journal target)
        {
            if (target != journal || runRestoring) return;
            if (journal.saveRunOff) { journal.run = ""; return; }
            if (mode == 4 || (hero && mode != 0 && (health <= 0 || dying > 0))) { journal.run = ""; return; }
            // Hub keeps what is stored; a dialog or dice roll in the middle keeps the last stable snapshot.
            if (!hero || book == null || mode == 0 || mode == 6) return;
            try { journal.run = JsonUtility.ToJson(Capture()); runDirty = true; }
            catch (Exception error) { Debug.LogWarning("Run save: " + error); }
        }

        void SaveRun()
        {
            if (journal == null || !SavingAllowed || !hero || mode == 0 || mode == 4) return;
            journal.Write(); runDirty = false; autoSaveClock = 0;
        }

        // Autosave while playing; a second pass after mid-action writes so the stored world is the settled one.
        void TickRunSave()
        {
            if (captureMode || !hero || mode == 0 || mode == 4 || mode == 6) return;
            autoSaveClock += Time.unscaledDeltaTime;
            if (autoSaveClock > 3f || (runDirty && autoSaveClock > .25f)) SaveRun();
        }

        void LeaveForBackground()
        {
            if (captureMode || !hero || mode == 0 || mode == 4) return;
            SaveRun();
            if (mode == 1) { mode = 5; touchMove = Vector2.zero; touchAttack = touchSkill = touchDodge = touchSpecial = touchUse = false; DrawPause(); }
        }
        void OnApplicationPause(bool paused) { if (paused) LeaveForBackground(); }
        void OnApplicationFocus(bool focused) { if (!focused && Application.isMobilePlatform) LeaveForBackground(); else if (!focused) SaveRun(); }
        void OnApplicationQuit() { SaveRun(); }

        void ToggleRunSave()
        {
            journal.saveRunOff = !journal.saveRunOff;
            if (journal.saveRunOff) journal.run = "";
            if (SavingAllowed) journal.Write();
        }
        string RunSaveLabel => "Salvar partida: " + (journal.saveRunOff ? "desligado" : "ligado");

        RunSave StoredRun()
        {
            if (journal == null || journal.saveRunOff || string.IsNullOrEmpty(journal.run)) return null;
            try
            {
                var save = JsonUtility.FromJson<RunSave>(journal.run);
                return save != null && save.format == 1 && save.book >= 0 && save.book < atlas.books.Length ? save : null;
            }
            catch (Exception error) { Debug.LogWarning("Run save: " + error.Message); return null; }
        }

        // ---------- what a freshly built dungeon looks like ----------
        void RecordBaseline()
        {
            runNodes.Clear(); RecordNode(world);
            runOwners.Clear();
            var seen = new HashSet<object>();
            foreach (var m in missions) { Walk(m.finish, m, seen); Walk(m.tick, m, seen); Walk(m.target, m, seen); }
            foreach (var p in missionProps) { Walk(p.use, p.owner, seen); Walk(p.hit, p.owner, seen); Walk(p.blast, p.owner, seen); Walk(p.step, p.owner, seen); }
            foreach (var g in guides.ToArray()) Walk(g, g.prop.owner, seen);
            foreach (var p in missionProps) if (secretOpeners.TryGetValue(p, out var open)) Walk(open, p.owner, seen);
            runPropBase = missionProps.Count; runGuideBase = guides.Count;
            runWiring.Clear(); foreach (var p in missionProps) runWiring.Add(new Delegate[] { p.use, p.hit, p.blast, p.step });
            runTicks.Clear(); foreach (var m in missions) { runTicks.Add(m.tick); runTicks.Add(m.finish); }
        }

        void RecordNode(Transform node)
        {
            if (node == hero) return;
            var renderer = node.GetComponent<Renderer>();
            runNodes.Add(new NodeState { node = node, active = node.gameObject.activeSelf, position = node.localPosition, scale = node.localScale,
                rotation = node.localRotation, renderer = renderer, material = renderer ? renderer.sharedMaterial : null });
            // Skeletons and animated rigs are posed by their animators; only their root is ours to restore.
            if (node.GetComponent<Animator>() || node.GetComponent<Animation>() || node.GetComponent<ParticleSystem>()) return;
            for (int i = 0; i < node.childCount; i++) RecordNode(node.GetChild(i));
        }

        // Mission scripts keep their progress in local variables; the compiler turns those into fields we can read back.
        static bool Holder(Type type) => type.Name.Contains("DisplayClass") || type == typeof(Sequence) || type == typeof(Guide);

        static FieldInfo[] FieldsOf(object target) => target.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();

        void Walk(object value, Mission mission, HashSet<object> seen)
        {
            if (value == null) return;
            if (value is Delegate call) { foreach (var one in call.GetInvocationList()) Walk(one.Target, mission, seen); return; }
            if (!Holder(value.GetType()) || !seen.Add(value)) return;
            runOwners.Add((value, mission));
            foreach (var field in FieldsOf(value))
                if (typeof(Delegate).IsAssignableFrom(field.FieldType) || Holder(field.FieldType)) Walk(field.GetValue(value), mission, seen);
        }

        // ---------- value <-> text ----------
        string Pack(object value, Type type)
        {
            var inv = CultureInfo.InvariantCulture;
            if (type == typeof(bool) || type == typeof(int) || type.IsEnum) return Convert.ToInt32(value).ToString(inv);
            if (type == typeof(float)) return ((float)value).ToString("R", inv);
            if (type == typeof(string)) return value == null ? "-" : "=" + value;
            if (type == typeof(Vector3)) { var v = (Vector3)value; return string.Format(inv, "{0:R};{1:R};{2:R}", v.x, v.y, v.z); }
            if (type == typeof(bool[]) || type == typeof(int[]) || type == typeof(float[]))
                return value == null ? null : string.Join(",", ((Array)value).Cast<object>().Select(x => Pack(x, type.GetElementType())));
            if (type == typeof(Trigger)) return missionProps.IndexOf((Trigger)value).ToString(inv);
            if (type == typeof(Trigger[]) || type == typeof(List<Trigger>))
                return value == null ? null : string.Join(",", ((IEnumerable)value).Cast<Trigger>().Select(x => missionProps.IndexOf(x).ToString(inv)));
            return null;
        }

        void Unpack(object target, FieldInfo field, string text)
        {
            var inv = CultureInfo.InvariantCulture; var type = field.FieldType;
            Trigger At(string s) { int i = int.Parse(s, inv); return i >= 0 && i < missionProps.Count ? missionProps[i] : null; }
            string[] parts = text.Length == 0 ? new string[0] : text.Split(',');
            if (type == typeof(bool)) field.SetValue(target, text != "0");
            else if (type == typeof(int)) field.SetValue(target, int.Parse(text, inv));
            else if (type.IsEnum) field.SetValue(target, Enum.ToObject(type, int.Parse(text, inv)));
            else if (type == typeof(float)) field.SetValue(target, float.Parse(text, inv));
            else if (type == typeof(string)) field.SetValue(target, text == "-" ? null : text.Substring(1));
            else if (type == typeof(Vector3)) { var p = text.Split(';'); field.SetValue(target, new Vector3(float.Parse(p[0], inv), float.Parse(p[1], inv), float.Parse(p[2], inv))); }
            else if (type == typeof(bool[])) field.SetValue(target, parts.Select(s => s != "0").ToArray());
            else if (type == typeof(int[])) field.SetValue(target, parts.Select(s => int.Parse(s, inv)).ToArray());
            else if (type == typeof(float[])) field.SetValue(target, parts.Select(s => float.Parse(s, inv)).ToArray());
            else if (type == typeof(Trigger)) field.SetValue(target, At(text));
            else if (type == typeof(Trigger[])) field.SetValue(target, parts.Select(At).ToArray());
            else if (type == typeof(List<Trigger>)) field.SetValue(target, parts.Select(At).ToList());
        }

        // A step that only exists as a running action (an escort on the road) cannot be stored: that quest starts over.
        bool MustRestart(int index)
        {
            var m = missions[index];
            if (!m.Active) return false;
            if (m.tick != (Action<float>)runTicks[index * 2] || (m.finish != null && m.finish != (Action)runTicks[index * 2 + 1])) return true;
            for (int i = 0; i < missionProps.Count; i++)
            {
                var p = missionProps[i];
                if (p.owner != m) continue;
                if (i >= runPropBase) { if (p.tag != "engrenagem" && p.tag != "página do escriba") return true; continue; }
                var was = runWiring[i];
                if ((p.use != null && p.use != (Action)was[0]) || (p.hit != null && p.hit != (Action)was[1])
                    || (p.blast != null && p.blast != (Action)was[2]) || (p.step != null && p.step != (Action)was[3])) return true;
            }
            return guides.Skip(runGuideBase).Any(g => g.prop.owner == m && !g.ended);
        }

        // ---------- capture ----------
        RunSave Capture()
        {
            var s = new RunSave
            {
                book = selectedBook, difficulty = difficulty, seed = runSeed, area = currentArea, fighting = fighting, wave = wave, combo = combo, mode = mode,
                time = time, health = health, special = special, cooldown = cooldown, areaClock = areaClock, poison = poison, chill = chill, barrier = barrier,
                pendingLeaf = Opening ? (firstLeaf.found ? 2 : 1) : 0, sealClock = sealClock, mana = mana, position = hero.position, forward = forward, tracked = trackedMissionId, following = autoMissionId, seenDialogs = seenQuestDialogs,
                nodeCount = runNodes.Count, propCount = runPropBase, ownerCount = runOwners.Count
            };
            s.blessings.AddRange(blessings); s.cleared.AddRange(cleared); s.visited.AddRange(visited);
            s.carried.AddRange(carried); s.delivered.AddRange(delivered);
            s.warm.AddRange(revealedAreas); s.hearths.AddRange(warmHearths);
            // Saiu do jogo durante o efeito de evolução: volta direto na escolha, sem perder o aprimoramento.
            if (rewardPending) s.mode = 3;
            if ((mode == 3 || rewardPending) && pendingChoices != null) s.choices.AddRange(pendingChoices);
            for (int i = 0; i < missions.Count; i++)
            {
                var m = missions[i];
                s.missions.Add(new RunMission { found = m.found, done = m.done, failed = m.failed, restart = MustRestart(i), step = m.step, goal = m.goal, coins = m.coins, crystals = m.crystals, text = m.text });
            }
            foreach (var p in missionProps) s.props.Add(new RunProp { tag = p.tag, prompt = p.prompt, position = p.position, live = p.live, stepped = p.stepped, use = p.use != null, hit = p.hit != null, blast = p.blast != null, step = p.step != null });
            foreach (var x in items) s.items.Add(new RunItem { kind = x.kind, position = x.position, area = x.area, id = x.id, used = x.used });
            foreach (var x in loot) s.drops.Add(new RunDrop { kind = (int)x.kind, quantity = x.quantity, outfit = x.outfitId, position = x.visual ? x.visual.transform.position : hero.position });
            var owners = new Dictionary<Opponent, int>();
            for (int i = 0; i < missions.Count; i++) foreach (var foe in missions[i].foes) owners[foe] = i;
            foreach (var foe in foes.Concat(owners.Keys.Where(f => !foes.Contains(f))))
            {
                bool alive = foe.hp > 0 && foe.body;
                if (!alive && !owners.ContainsKey(foe)) continue;
                s.foes.Add(new RunFoe { id = foe.data.id, skin = foe.skin, skinSize = foe.skinSize, hp = alive ? foe.hp : 0, max = foe.max, position = alive ? foe.body.position : Vector3.zero,
                    boss = foe.boss, elite = foe.elite, summoned = foe.summoned, listed = alive, mission = owners.TryGetValue(foe, out var m) ? m : -1, phase = foe.phase });
            }
            for (int i = 0; i < runOwners.Count; i++)
                foreach (var field in FieldsOf(runOwners[i].target))
                {
                    var text = Pack(field.GetValue(runOwners[i].target), field.FieldType);
                    if (text != null) s.values.Add(new RunValue { owner = i, field = field.Name, value = text });
                }
            foreach (var name in BonusFields)
            {
                var field = typeof(PocketGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null) continue;
                var text = Pack(field.GetValue(this), field.FieldType);
                if (text != null) s.bonus.Add(new RunValue { field = name, value = text });
            }
            if (toadBody) s.bonus.Add(new RunValue { field = "toadBody", value = "1" });
            for (int i = 1; i < runNodes.Count; i++)
            {
                var n = runNodes[i];
                if (!n.node) { s.nodes.Add(new RunNode { index = i, active = false, scale = n.scale, rotation = n.rotation, position = n.position }); continue; }
                bool moved = n.node.gameObject.activeSelf != n.active || (n.node.localPosition - n.position).sqrMagnitude > .0004f
                    || (n.node.localScale - n.scale).sqrMagnitude > .0004f || Quaternion.Angle(n.node.localRotation, n.rotation) > 1f;
                bool painted = n.renderer && n.renderer.sharedMaterial != n.material && n.renderer.sharedMaterial;
                if (!moved && !painted) continue;
                s.nodes.Add(new RunNode { index = i, active = n.node.gameObject.activeSelf, position = n.node.localPosition, scale = n.node.localScale, rotation = n.node.localRotation,
                    color = painted && n.renderer.sharedMaterial.HasProperty("_BaseColor") ? ColorUtility.ToHtmlStringRGBA(n.renderer.sharedMaterial.GetColor("_BaseColor")) : null });
            }
            return s;
        }

        // ---------- restore ----------
        bool ResumeRun()
        {
            var s = StoredRun();
            if (s == null) return false;
            runRestoring = true;
            try
            {
                difficulty = s.difficulty;
                OpenBook(s.book, s.seed);
                Restore(s);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Run restore failed: " + error);
                journal.run = ""; runRestoring = false; OpenHub(); return false;
            }
            runRestoring = false;
            return true;
        }

        void Restore(RunSave s)
        {
            bool sameBuild = s.propCount == runPropBase && s.ownerCount == runOwners.Count && s.missions.Count == missions.Count;
            if (!sameBuild) Debug.LogWarning("Run restore: dungeon layout changed, quest scripts restart");
            var restart = new HashSet<Mission>();
            for (int i = 0; i < missions.Count && i < s.missions.Count; i++)
            {
                var m = missions[i]; var v = s.missions[i];
                m.found = v.found;
                if (v.restart || (!sameBuild && !v.done && !v.failed)) { restart.Add(m); continue; }
                m.done = v.done; m.failed = v.failed; m.step = v.step; m.goal = v.goal; m.coins = v.coins; m.crystals = v.crystals; m.text = v.text;
            }
            // Props created while playing (loose gear and page) come back before their references are restored.
            for (int i = runPropBase; i < s.props.Count; i++)
            {
                var p = s.props[i];
                if (!p.live) continue;
                if (p.tag == "engrenagem") DropCoreGear(p.position);
                else if (p.tag == "página do escriba") DropScribePage(p.position);
            }
            if (sameBuild)
            {
                foreach (var v in s.values)
                {
                    var (target, owner) = runOwners[v.owner];
                    if (restart.Contains(owner)) continue;
                    var field = target.GetType().GetField(v.field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field != null && v.value != null) Unpack(target, field, v.value);
                }
                for (int i = 0; i < runPropBase; i++)
                {
                    var p = missionProps[i]; var v = s.props[i];
                    if (restart.Contains(p.owner) || v.tag != p.tag) continue;
                    p.live = v.live; p.stepped = v.stepped; p.position = v.position; p.prompt = v.prompt;
                    if (!v.use) p.use = null; if (!v.hit) p.hit = null; if (!v.blast) p.blast = null; if (!v.step) p.step = null;
                }
            }
            if (s.nodeCount == runNodes.Count && sameBuild)
            {
                var skip = new HashSet<Transform>(missionProps.Where(p => p.model && restart.Contains(p.owner)).Select(p => p.model.transform));
                foreach (var v in s.nodes)
                {
                    var n = runNodes[v.index];
                    if (!n.node || skip.Any(root => n.node.IsChildOf(root))) continue;
                    n.node.gameObject.SetActive(v.active);
                    n.node.localPosition = v.position; n.node.localScale = v.scale; n.node.localRotation = v.rotation;
                    if (n.renderer && !string.IsNullOrEmpty(v.color) && ColorUtility.TryParseHtmlString("#" + v.color, out var color)) n.renderer.sharedMaterial = MaterialFor(color);
                }
            }
            foreach (var redraw in restoreHooks) redraw();
            if (mandatory != null && mandatory.done) foreach (var part in bossBarrier) if (part) part.SetActive(false);

            blessings.Clear(); foreach (var x in s.blessings) blessings.Add(x);
            cleared.Clear(); foreach (var x in s.cleared) cleared.Add(x);
            visited.Clear(); foreach (var x in s.visited) visited.Add(x);
            carried.Clear(); foreach (var x in s.carried) carried.Add(x);
            delivered.Clear(); foreach (var x in s.delivered) delivered.Add(x);
            revealedAreas.Clear(); foreach (var x in s.warm) revealedAreas.Add(x);
            warmHearths.Clear(); warmHearths.AddRange(s.hearths);
            mapVisited = -1;

            for (int i = 0; i < s.items.Count; i++)
            {
                var v = s.items[i];
                if (i >= items.Count) AddItem(v.kind, v.position, v.area, v.id, null, Ink("F4CD71"));
                var item = items[i];
                item.used = v.used;
                if (v.used && v.kind is "relíquia" or "alavanca" && item.model) item.model.SetActive(false);
            }

            foreach (var x in s.bonus)
            {
                if (x.field == "toadBody") continue;
                var field = typeof(PocketGame).GetField(x.field, BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null) Unpack(this, field, x.value);
            }
            // Sincroniza o equipamento atual do Arsenal da Biblioteca ao retomar a partida salva,
            runArm = journal.arm ?? "";
            runShield = journal.shield ?? "";
            SyncRunSpellSlots();
            ResetSpellSlotCooldowns();
            RefreshHeroWeapons();

            foreach (var foe in foes) if (foe.body) Destroy(foe.body.gameObject);
            foes.Clear(); foreach (var m in missions) m.foes.Clear();
            foreach (var v in s.foes)
            {
                var owner = v.mission >= 0 && v.mission < missions.Count ? missions[v.mission] : null;
                if (owner != null && restart.Contains(owner)) continue;
                if (!v.listed) { owner?.foes.Add(new Opponent { hp = 0 }); continue; }
                int before = foes.Count;
                Spawn((v.elite ? "*" : "") + v.id, v.position, v.boss);
                if (foes.Count == before) continue;
                var foe = foes[foes.Count - 1];
                foe.max = v.max; foe.hp = v.hp; foe.summoned = v.summoned; foe.phase = v.phase; foe.body.position = v.position;
                if (!string.IsNullOrEmpty(v.skin)) Reskin(foe, v.skin, v.skinSize);
                owner?.foes.Add(foe);
            }

            foreach (var v in s.drops) SpawnLoot((LootKind)v.kind, v.position, v.quantity, v.outfit);

            currentArea = s.area; fighting = s.fighting; wave = s.wave; combo = s.combo;
            time = s.time; maxHealth = EffMaxHealth(); health = Mathf.Min(s.health, maxHealth); special = s.special; cooldown = s.cooldown;
            mana = s.mana < 0f ? MaxMana : Mathf.Min(s.mana, MaxMana);
            areaClock = s.areaClock; poison = s.poison; chill = s.chill; barrier = s.barrier; sealClock = s.sealClock;
            forward = s.forward; hero.position = s.position;
            trackedMissionId = s.tracked ?? ""; autoMissionId = s.following ?? "";
            seenQuestDialogs = s.seenDialogs ?? "";
            if (s.pendingLeaf == 0) FinishFirstLeaf();
            else firstLeaf.found = s.pendingLeaf == 2;
            routeReach = null;
            SyncSeenDialogsAfterRestore();
            foreach (var pair in gates) if (pair.Value) pair.Value.SetActive(!GateOpen(pair.Key));
            UpdateMacroWards(); cameraVelocity = Vector3.zero; CameraFollow(true); SyncMusicTarget();

            rewardPending = false;
            pendingChoices = s.choices.Count > 0 ? s.choices.ToArray() : null;
            if (s.mode == 3 && pendingChoices != null) { mode = 3; BuildPlayUI(); DrawBlessings(pendingChoices); }
            else { mode = 1; BuildPlayUI(); DrawStepNow(); mode = 5; DrawPause(); }
        }

        void DrawStepNow() { DrawPlayStatus(); }

        // ---------- hub ----------
        void DrawContinue(RectTransform body)
        {
            var run = StoredRun();
            if (run != null) UI("Continuar partida", body, 770, 30, 270, 58, () => { Sfx("ui_page"); ResumeRun(); }, size: 21);
            UI(RunSaveLabel, body, 790, 122, 250, 44, () => { ToggleRunSave(); DrawHub(); }, size: 16);
        }

        // Opening another book would throw the stored run away, so ask first.
        void ChooseBook(int index)
        {
            var run = StoredRun();
            Action enterBook = () =>
            {
                if (ShouldPlayFirstTimeCutscene(index))
                    PlayBookCutscene(index, () => { OpenBook(index); OfferSpells(); }, markSeen: true);
                else
                {
                    OpenBook(index);
                    OfferSpells();
                }
            };
            Action openLoadout = () => DrawSpellLoadout(
                $"Livro: {atlas.books[index].title} — confira sua build antes de entrar.",
                "Entrar na Dungeon",
                enterBook,
                DrawHub);
            if (run == null) { openLoadout(); return; }
            ClearUI();
            var body = Panel(560, 320);
            Label("Há uma partida salva", body, 25, 22, 510, 50, 30, parchment, true, true);
            Label(atlas.books[run.book].title, body, 25, 76, 510, 34, 20, golden, false, true);
            Primary("Continuar partida", body, 110, 128, 340, 66, () => ResumeRun(), size: 22);
            Secondary("Começar nova", body, 110, 212, 340, 66, () => { journal.run = ""; if (SavingAllowed) journal.Write(); openLoadout(); }, 20);
            BackTo(DrawHub);
        }
    }
}
