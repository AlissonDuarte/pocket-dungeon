using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Shared mission runtime. PocketMissionTools.cs holds the puzzle, guide and
    // minigame modules; PocketMissionBooks*.cs only describe the 54 missions.
    public sealed partial class PocketGame
    {
        enum MissionRank { Mandatory, Optional, Event, Secret }

        sealed class Mission
        {
            public string id, title, text;
            public MissionRank rank;
            public bool found, done, failed;
            public int step, goal, coins, crystals;
            public Vector3 origin;
            public Action<float> tick;
            public Action finish;
            public Func<string> nextLine; public Func<Vector3> target; public Func<int> stage;
            public readonly List<Trigger> props = new();
            public readonly List<Opponent> foes = new();
            public bool Active => !done && !failed;
        }

        // Module 1: InteractableTrigger. One prop answers to touch, a hero blow,
        // a step, or an enemy blast, depending on which callbacks are assigned.
        sealed class Trigger
        {
            public Mission owner;
            public string tag, prompt;
            public GameObject model;
            public Vector3 position;
            public float radius = 2.2f, stepRadius = 1.45f;
            public bool live = true, stepped;
            public Action use, hit, blast, step;
        }

        readonly List<Mission> missions = new();
        readonly List<Trigger> missionProps = new();
        readonly List<Vector3> missionSpots = new(), bossSeal = new();
        readonly List<GameObject> bossBarrier = new();
        HashSet<Vector2Int> missionReach = new();
        Mission mandatory;
        float moveInput, stillTime, sealClock;
        string missionPrompt = "";

        bool Loud => moveInput >= .6f || action is 1 or 3 or 4;
        bool MandatoryDone => mandatory == null || mandatory.done;

        void ResetMissions()
        {
            firstLeaf = null; routeReach = null;
            missions.Clear(); missionProps.Clear(); missionSpots.Clear(); bossSeal.Clear(); bossBarrier.Clear();
            missionReach.Clear(); guides.Clear(); effects.Clear();
            mandatory = null; moveInput = stillTime = sealClock = 0; missionPrompt = "";
            dialog = null; dice = null; bar = null;
            ResetMissionBonuses();
            ResetQuestTracking();
        }

        void SetupMissions()
        {
            int boss = Array.FindIndex(book.areas, a => a.type == "chefe");
            missionReach = MacroWalkable(Board.Key(hero.position), null);
            BuildBossBarrier(boss);
            switch (selectedBook)
            {
                case 0: CryptMissions(); break;
                case 1: SwampMissions(); break;
                case 2: MineMissions(); break;
                case 3: SandMissions(); break;
                case 4: IceMissions(); break;
                case 5: ForestMissions(); break;
                case 6: VolcanoMissions(); break;
                case 7: TowerMissions(); break;
            }
            mandatory = missions.Find(m => m.rank == MissionRank.Mandatory);
            PrepareFirstLeaf();
        }

        Mission Quest(string id, string title, string text, MissionRank rank, int goal = 1, int coins = 0, int crystals = 0)
        {
            var mission = new Mission { id = id, title = title, text = text, rank = rank, goal = goal, coins = coins, crystals = crystals };
            missions.Add(mission);
            return mission;
        }

        Trigger Put(Mission owner, string tag, string model, Vector3 p, float size, string prompt = null, Action use = null,
            Action hit = null, float yaw = 0, float footprint = 1.9f)
        {
            var root = new GameObject("Missão " + tag);
            root.transform.SetParent(world); root.transform.position = p;
            if (model != null && !Model(model, p, root.transform, size, yaw, maxFootprint: footprint))
                Primitive(PrimitiveType.Cube, tag, p + Vector3.up * size * .5f, Vector3.one * size * .7f, Ink("B99058"), root.transform);
            var prop = new Trigger { owner = owner, tag = tag, prompt = prompt, model = root, position = p, use = use, hit = hit };
            owner.props.Add(prop); missionProps.Add(prop);
            if (owner.props.Count == 1) owner.origin = p;
            return prop;
        }

        void Retire(Trigger prop, bool hide = true)
        {
            prop.live = false;
            if (hide && prop.model) prop.model.SetActive(false);
        }

        void Discover(Mission mission, string line = null)
        {
            if (!mission.found) { mission.found = true; Sfx("ui_page"); QueueQuestOpeningDialog(mission); }
            Say(line ?? mission.text, 4.5f);
        }

        void Advance(Mission mission, string line = null)
        {
            mission.found = true;
            mission.step++;
            if (mission.step >= mission.goal) { CompleteMission(mission); return; }
            Say(line ?? $"{mission.title}: {mission.step}/{mission.goal}", 3f);
            Chime(mission.step);
            QueueQuestStepDialog(mission);
        }

        void CompleteMission(Mission mission)
        {
            if (!mission.Active) return;
            mission.found = mission.done = true;
            mission.step = mission.goal;
            journal.gold += mission.coins;
            journal.earnedCrystals += mission.crystals;
            PopGain(mission.coins, mission.crystals);
            string reward = mission.coins > 0 ? $"  +{mission.coins} moedas" : "";
            if (mission.crystals > 0) reward += $"  +{mission.crystals} cristais";
            Say($"{mission.title} concluída{reward}", 5f);
            if (Array.IndexOf(journal.missionsDone, mission.id) < 0)
                journal.missionsDone = journal.missionsDone.Append(mission.id).ToArray();
            if (mission.rank == MissionRank.Mandatory) OpenBossSeal();
            mission.finish?.Invoke();
            Burst(hero.position + Vector3.up, Ink("FFD27A"));
            Sfx(mission.rank == MissionRank.Mandatory ? "scene_door" : "ui_quest_complete");
            QueueQuestCompletionDialog(mission, reward);
            SaveMissionReward();
        }

        void SaveMissionReward()
        {
            if (!captureMode || !string.IsNullOrEmpty(Journal.OverrideFilePath)) journal.Write();
        }

        void Fail(Mission mission, string line)
        {
            if (!mission.Active) return;
            mission.failed = true;
            foreach (var prop in mission.props) Retire(prop, false);
            Say(line, 4f);
        }

        string AwardItem(bool rare, int slot = -1)
        {
            if (slot < 0) slot = UnityEngine.Random.Range(0, 3);
            int tier = Mathf.Min(2, difficulty + (rare ? 1 : 0));
            journal.AwardGear(slot, selectedBook, tier);
            RefreshHeroWeapons();
            string name = slot == 0 ? "arma" : slot == 1 ? "armadura" : "amuleto";
            Say($"Peça {(rare ? "rara " : "")}recebida: {name}", 4f);
            lastItem = slot * 100 + selectedBook * 3 + tier;
            SaveMissionReward();
            return name;
        }
        int lastItem = -1;

        // Spots are always reachable, clear of the book's own objects and never
        // inside the boss or treasure regions, so no mission can lock itself.
        IEnumerable<Tile> OpenSpots(int area, float clearance)
        {
            return book.cells.Where(t => (area < 0 ? t.area < 0 : t.area == area) && !t.bridge && string.IsNullOrEmpty(t.up) &&
                t.c is not ("o" or "q" or "a" or "b" or "x" or "s" or "t" or "T" or "r" or "P") && missionReach.Contains(t.Key) &&
                !constructionColliders.ContainsKey(t.Key) && !terrainObstacles.ContainsKey(t.Key) && FreeSpot(board.Center(t), clearance));
        }

        bool FreeSpot(Vector3 p, float clearance)
        {
            foreach (var item in items) if (Distance(item.position, p) < clearance) return false;
            foreach (var spot in missionSpots) if (Distance(spot, p) < clearance) return false;
            foreach (var barrier in bossSeal) if (Distance(barrier, p) < 2.5f) return false;
            for (int i = 0; i < book.areas.Length; i++) if (Distance(ZoneCenter(i), p) < Mathf.Min(clearance, 3.2f)) return false;
            return true;
        }

        Vector3 Spot(int area, bool hidden = false) => SpotBy(area, t =>
        {
            float distance = Distance(board.Center(t), ZoneCenter(area));
            return hidden ? -distance : Mathf.Abs(distance - 7);
        });

        Vector3 SpotNear(Vector3 origin, int area = -2, float around = 4) =>
            SpotBy(area == -2 ? board.Tiles[Board.Key(origin)].area : area,
                t => Mathf.Abs(Distance(board.Center(t), origin) - around) + Mathf.Abs(board.Center(t).y - origin.y) * 6);

        Vector3 SpotBy(int area, Func<Tile, float> score)
        {
            Tile chosen = null;
            foreach (float clearance in new[] { 3.95f, 2.95f, 2.5f })
            {
                chosen = OpenSpots(area, clearance).OrderBy(score).FirstOrDefault();
                if (chosen != null) break;
            }
            chosen ??= book.cells.Where(t => t.area == area && missionReach.Contains(t.Key) && t.c != "o" &&
                !missionSpots.Any(s => Distance(s, board.Center(t)) < 2.5f)).OrderBy(score).FirstOrDefault() ?? board.Tiles[Board.Key(ZoneCenter(area))];
            var p = board.Center(chosen);
            missionSpots.Add(p);
            return p;
        }

        // Missions never route a guide through the boss or treasure regions.
        List<Vector3> PathBetween(Vector3 from, Vector3 to)
        {
            Vector2Int start = Board.Key(from), goal = Board.Key(to);
            var previous = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
            while (queue.Count > 0 && !previous.ContainsKey(goal))
            {
                var key = queue.Dequeue();
                foreach (var d in Board.Directions)
                {
                    var next = key + d;
                    if (previous.ContainsKey(next) || !missionReach.Contains(next) || !board.Connected(key, next, null)) continue;
                    var tile = board.Tiles[next];
                    if (next != goal && (tile.c is "o" or "x" || tile.area >= 0 && book.areas[tile.area].type is "chefe" or "tesouro")) continue;
                    if (ConstructionBlocks(board.Center(board.Tiles[key]), board.Center(tile))) continue;
                    previous[next] = key; queue.Enqueue(next);
                }
            }
            var path = new List<Vector3>();
            if (!previous.ContainsKey(goal)) { path.Add(from); path.Add(to); return path; }
            for (var key = goal; key != start; key = previous[key]) path.Add(board.Center(board.Tiles[key]));
            path.Add(from); path.Reverse();
            return path;
        }

        void BuildBossBarrier(int boss)
        {
            foreach (var link in book.joins)
            {
                int a = board.Tiles[link.a.Key].area, b = board.Tiles[link.b.Key].area;
                if (a == b || a != boss && b != boss) continue;
                int other = a == boss ? b : a;
                if (other >= 0 && book.areas[other].type == "tesouro") continue;
                Vector3 pa = board.Center(link.a), pb = board.Center(link.b), middle = (pa + pb) * .5f;
                if (bossSeal.Any(s => Distance(s, middle) < 1)) continue;
                bossSeal.Add(middle);
                string[] models = { "dungeon/wall_gated", "swamp/swamp_gate", "worlds/stones", "worlds/ruin_arch", "worlds/ice_spire", "worlds/night_gate", "worlds/lava_gate", "dungeon/shelf_large" };
                float yaw = Mathf.Abs(pa.x - pb.x) > Mathf.Abs(pa.z - pb.z) ? 90 : 0;
                var barrier = Model(models[selectedBook], middle, world, selectedBook is 2 or 4 ? 2.2f : 3.1f, yaw, maxFootprint: 3.9f);
                if (barrier) bossBarrier.Add(barrier);
            }
        }

        Vector3 MainSeal()
        {
            // The entry side of the boss region: closest seal to the preparation room,
            // strictly on the side reachable while the boss gate is still locked.
            int safe = Array.FindIndex(book.areas, a => a.type == "preparo");
            Vector3 origin = safe >= 0 ? ZoneCenter(safe) : hero.position;
            Vector3 seal = bossSeal.OrderBy(s => Distance(s, origin)).First();
            int boss = Array.FindIndex(book.areas, a => a.type == "chefe");
            var beforeBoss = MacroWalkable(Board.Key(hero.position), index => index != boss);
            var candidates = beforeBoss.Where(k => board.Tiles[k].area != boss);
            if (!candidates.Any()) candidates = missionReach.Where(k => board.Tiles[k].area != boss);
            return candidates.Select(k => board.Center(board.Tiles[k]))
                .OrderBy(p => Distance(p, seal) + Mathf.Abs(p.y - seal.y) * 3).First();
        }

        void OpenBossSeal()
        {
            foreach (var barrier in bossBarrier) if (barrier) barrier.SetActive(false);
            if (bossSeal.Count > 0) Burst(bossSeal[0] + Vector3.up * 1.2f, Ink("FFC36B"));
        }

        void UpdateMissions(float dt)
        {
            if (mode != 1 || missions.Count == 0) return;
            if (Opening) return;
            stillTime = moveInput < .05f && action == 0 ? stillTime + dt : 0;
            UpdateMissionBonuses(dt);
            UpdateGuides(dt);
            if (mode != 1) return;
            UpdateEffects(dt);
            for (int i = 0; i < missions.Count; i++)
                if (missions[i].Active) { missions[i].tick?.Invoke(dt); if (mode != 1) return; }
            for (int i = 0; i < missionProps.Count && mode == 1; i++)
            {
                var prop = missionProps[i];
                if (prop.step == null) continue;
                bool inside = prop.live && prop.owner.Active && Distance(prop.position, hero.position) < prop.stepRadius &&
                    Mathf.Abs(prop.position.y - hero.position.y) < 1.4f;
                if (inside && !prop.stepped) { prop.stepped = true; prop.step(); }
                else if (!inside) prop.stepped = false;
            }
            sealClock -= dt;
            if (!MandatoryDone && sealClock <= 0 && fighting < 0 && bossSeal.Any(s => Distance(s, hero.position) < 3.2f))
            {
                sealClock = 6;
                Say("Chefe selado. " + mandatory.text, 4f);
            }
            var near = NearestProp();
            missionPrompt = near == null || string.IsNullOrEmpty(near.prompt) ? ItemPrompt() : near.prompt;
        }

        // The Interagir button only listens to missionPrompt, so relics, pedestals, chests and levers need a label too.
        string ItemPrompt()
        {
            if (!hero || mode != 1 || items == null) return "";
            var item = NextInteractable();
            if (item == null) return "";
            string need = item.id >= 0 && item.id < book.quests.Length ? book.quests[item.id].item : "";
            switch (item.kind)
            {
                case "relíquia": return "Pegar " + need;
                case "pedestal": return "Encaixar " + need;
                case "baú": return "Abrir baú";
                case "alavanca": return "Puxar alavanca";
                case "fogueira": case "fonte": return "Recuperar vida";
                case "guia": return "Falar";
                case "salto": return "Atravessar";
                case "carrinho": return "Usar carrinho";
                case "portal": return book.areas.Any(z => z.type == "chefe" && cleared.Contains(Array.IndexOf(book.areas, z))) ? "Entrar no portal" : "";
                default: return "";
            }
        }

        Trigger NearestProp()
        {
            if (Opening) return null;
            Trigger best = null; float range = float.MaxValue;
            foreach (var prop in missionProps)
            {
                if (!prop.live || prop.use == null || prop.owner.failed) continue;
                float d = Distance(prop.position, hero.position);
                if (d < prop.radius && d < range && Mathf.Abs(prop.position.y - hero.position.y) < 1.6f) { best = prop; range = d; }
            }
            return best;
        }

        bool UseMission(Interactive item)
        {
            var prop = NearestProp();
            if (prop == null || item != null && Distance(item.position, hero.position) <= Distance(prop.position, hero.position)) return false;
            prop.use();
            return true;
        }

        Trigger NearestTarget(float reach, float facing)
        {
            if (Opening) return null;
            Trigger best = null; float range = reach;
            foreach (var prop in missionProps)
            {
                if (!prop.live || prop.hit == null || !prop.owner.Active) continue;
                Vector3 delta = Flat(prop.position - hero.position);
                if (delta.magnitude > range || Mathf.Abs(prop.position.y - hero.position.y) > 1.6f) continue;
                if (delta.magnitude > .7f && Vector3.Dot(delta.normalized, forward) < facing) continue;
                best = prop; range = delta.magnitude;
            }
            return best;
        }

        void HitMissionProp()
        {
            NearestTarget(Arm.ranged ? 6f : Arm.reach + .2f, .1f)?.hit();
        }

        void BlastMissionProps(Strike strike)
        {
            if (Opening) return;
            foreach (var prop in missionProps.ToArray())
                if (prop.live && prop.blast != null && prop.owner.Active &&
                    (Hits(strike, prop.position) || Distance(strike.center, prop.position) < strike.width + 1.6f)) prop.blast();
        }

        List<Opponent> Ambush(Mission mission, Vector3 origin, params string[] kinds)
        {
            var spawned = new List<Opponent>();
            var tiles = missionReach.Where(k => { float d = Distance(board.Center(board.Tiles[k]), origin); return d > 2.5f && d < 12 &&
                    !constructionColliders.ContainsKey(k) && board.Tiles[k].area == board.Tiles[Board.Key(origin)].area; })
                .OrderBy(k => Distance(board.Center(board.Tiles[k]), origin)).ToArray();
            for (int i = 0; i < kinds.Length; i++)
            {
                int before = foes.Count;
                Spawn(kinds[i], tiles.Length > 0 ? board.Center(board.Tiles[tiles[i % tiles.Length]]) : origin);
                if (foes.Count > before) { spawned.Add(foes[^1]); mission.foes.Add(foes[^1]); }
            }
            return spawned;
        }
        static bool Beaten(Mission mission) => mission.foes.Count > 0 && mission.foes.All(f => f.hp <= 0);

        Vector3? MissionObjective()
        {
            var tracked = ActiveTrackedMission();
            if (tracked != null) return SequentialQuestTarget(tracked);
            if (Opening || MandatoryDone || mandatory == null) return null;
            return SequentialQuestTarget(mandatory);
        }
    }
}
