using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Run bonuses, free cosmetics and the quest helper used by the missions.
    public sealed partial class PocketGame
    {
        float attackTime90, poisonProof, freezeProof, toadTime, grimoireTime;
        bool undeadBonus, stoneBonus, forgeBonus, pharaohBonus, anvilBurn, lanternGuard, acidFlask, mapRevealed;
        int sandHits, grimoireSkill, grimoireRooms, squireGift, missionDamageTaken;
        string doubledBlessing = "";
        GameObject toadBody;

        int SkillSlot => grimoireTime > 0 ? grimoireSkill : journal.skill;
        float FuryPool => doubledBlessing == "furia" ? 1.4f : 1.2f;

        void ResetMissionBonuses()
        {
            attackTime90 = poisonProof = freezeProof = toadTime = grimoireTime = 0;
            undeadBonus = stoneBonus = forgeBonus = pharaohBonus = anvilBurn = lanternGuard = acidFlask = mapRevealed = false;
            sandHits = grimoireSkill = grimoireRooms = squireGift = missionDamageTaken = 0;
            doubledBlessing = ""; toadBody = null; missionHelper = null;
            secretOpeners.Clear(); revealedAreas.Clear(); warmHearths.Clear();
            coreQuest = pageQuest = null; coreGear = scribePage = false; flame = 0; slideBlock = null;
        }

        void UpdateMissionBonuses(float dt)
        {
            attackTime90 = Mathf.Max(0, attackTime90 - dt);
            poisonProof = Mathf.Max(0, poisonProof - dt);
            freezeProof = Mathf.Max(0, freezeProof - dt);
            lanternGuard = false;
            foreach (var hearth in warmHearths)
                if (health > 0 && health < MaxNow && Distance(hearth, hero.position) < 4.5f) health = Mathf.Min(MaxNow, health + dt * 6);
            if (grimoireTime > 0)
            {
                grimoireTime -= dt;
                if (grimoireTime <= 0 || grimoireRooms <= 0) { grimoireTime = 0; Say("O grimório se fechou. Sua habilidade voltou.", 3); }
            }
            if (toadTime > 0)
            {
                toadTime -= dt;
                if (toadBody) toadBody.transform.position = hero.position + Vector3.up * Mathf.Abs(Mathf.Sin(time * 9) * .25f * moveInput);
                if (toadTime <= 0) EndToad();
            }
            if (squireGift == 1 && fighting >= 0 && book.areas[fighting].type == "chefe" && health > 0 && health < MaxNow * .35f)
            {
                squireGift = 0; health = MaxNow;
                Burst(hero.position + Vector3.up, Ink("E8595C")); Say("A poção do escudeiro curou você!", 4);
            }
        }

        // Every percentage joins one additive pool with Fury, so bonuses never multiply each other.
        float MissionDamage(Opponent foe)
        {
            float bonus = 0;
            if (undeadBonus && foe.data.id is ("minion" or "mago" or "guerreiro" or "rei")) bonus += .15f;
            if (attackTime90 > 0) bonus += .30f;
            if (stoneBonus && foe.data.id is ("golem" or "golem_capataz" or "automato" or "carcereiro")) bonus += .20f;
            if (forgeBonus) bonus += .15f;
            float pool = blessings.Contains("furia") ? FuryPool : 1;
            return (pool + bonus) / pool;
        }

        float MissionCrit(Opponent foe) => pharaohBonus && foe.data.id == "farao" ? .20f : 0;

        bool AbsorbMissionHit()
        {
            if (sandHits <= 0 || action == 2 || fighting < 0 || book.areas[fighting].type != "chefe") return false;
            sandHits--; invincible = .28f;
            Burst(hero.position + Vector3.up, Ink("E9C56F")); Sfx("hero_shield");
            Say($"Escudo de areia: {sandHits} golpes restantes", 2);
            return true;
        }

        void NoteMissionDamage() => missionDamageTaken++;

        void BeginBossBonuses()
        {
            if (squireGift == 2) { squireGift = 0; barrier = Mathf.Max(barrier, 20); Burst(hero.position + Vector3.up, Ink("8FC6E8")); Sfx("hero_shield"); }
            if (acidFlask) { acidFlask = false; poisonProof = 90; }
        }

        void MissionKill(Opponent foe, Vector3 point)
        {
            if (selectedBook == 6 && foe.data.id is ("automato" or "salamandra")) DropCoreGear(point);
            if (selectedBook == 7 && foe.data.id == "livro" && foe.elite) DropScribePage(point);
        }

        void StartGrimoire()
        {
            do grimoireSkill = UnityEngine.Random.Range(1, 8); while (grimoireSkill == journal.skill);
            grimoireTime = 45; grimoireRooms = 2; cooldown = 0;
        }
        void CountGrimoireRoom() { if (grimoireTime > 0) grimoireRooms--; }

        void BecomeToad()
        {
            toadTime = 5; action = 0;
            if (costume) costume.gameObject.SetActive(false);
            toadBody = new GameObject("Herói sapo"); toadBody.transform.SetParent(world); toadBody.transform.position = hero.position;
            Model("swamp/frog", hero.position, toadBody.transform, .8f, 180, maxFootprint: 1.2f);
            Sfx("monster_toad_croak");
        }
        void EndToad()
        {
            toadTime = 0;
            if (toadBody) Destroy(toadBody);
            if (costume) costume.gameObject.SetActive(true);
            Burst(hero.position + Vector3.up, Ink("9BE07A"));
        }

        void CurseAnvil()
        {
            maxHealth = Mathf.Min(maxHealth, Mathf.Max(50, maxHealth * .8f));
            health = Mathf.Min(health, maxHealth);
            anvilBurn = true;
        }

        void DoubleBlessing()
        {
            doubledBlessing = blessings.ElementAt(UnityEngine.Random.Range(0, blessings.Count));
            if (doubledBlessing == "pedra") { maxHealth += 25; health = Mathf.Min(MaxNow, health + 40); }
        }

        void SwapBlessing()
        {
            string old = blessings.ElementAt(UnityEngine.Random.Range(0, blessings.Count));
            var options = Blessings.Where(b => !blessings.Contains(b)).ToArray();
            if (options.Length == 0) return;
            string next = options[UnityEngine.Random.Range(0, options.Length)];
            blessings.Remove(old); blessings.Add(next);
            if (doubledBlessing == old) doubledBlessing = "";
            if (old == "pedra") { maxHealth = Mathf.Max(1, maxHealth - 25); health = Mathf.Min(health, maxHealth); }
            if (next == "pedra") { maxHealth += 25; health = Mathf.Min(MaxNow, health + 40); }
        }
        static string BoonName(string key) => Boons[Array.IndexOf(Blessings, key)];

        // ---------- Free cosmetics ----------
        static readonly (string id, string name, bool hub)[] MissionCosmetics =
        {
            ("capa_quadriculada", "Capa Quadriculada", false), ("picareta_cristal", "Picareta de Cristal", false),
            ("orelhas_bastet", "Orelhas de Bastet", false), ("esporos_azuis", "Esporos Azuis", false),
            ("aura_brasa", "Aura de Brasa Dourada", false), ("corujinha_ombro", "Corujinha no Ombro", false),
            ("sapo_cavalheiro", "Sapo-Cavalheiro", true), ("boneco_neve", "Boneco de Neve", true)
        };
        bool Wearing(string id) => Array.IndexOf(journal.wornCosmetics, id) >= 0;
        bool Unlocked(string id) => Array.IndexOf(journal.unlockedCosmetics, id) >= 0;

        void UnlockCosmetic(string id)
        {
            if (!Unlocked(id)) journal.unlockedCosmetics = journal.unlockedCosmetics.Append(id).ToArray();
            if (!Wearing(id)) journal.wornCosmetics = journal.wornCosmetics.Append(id).ToArray();
            SaveMissionReward();
            if (mode != 0 && hero) AttachMissionCosmetics(hero, false);
            Say($"Novo enfeite grátis: {MissionCosmetics.First(c => c.id == id).name}", 5);
        }

        void ToggleCosmetic(string id)
        {
            if (!Unlocked(id)) return;
            journal.wornCosmetics = Wearing(id) ? journal.wornCosmetics.Where(c => c != id).ToArray() : journal.wornCosmetics.Append(id).ToArray();
            SaveMissionReward();
        }

        void AttachMissionCosmetics(Transform wearer, bool hub)
        {
            var old = wearer.Find("Enfeites");
            if (old) { old.name = "Enfeites antigos"; old.gameObject.SetActive(false); Destroy(old.gameObject); }
            // Pieces are built at the origin and then follow the wearer's own rotation.
            var root = new GameObject("Enfeites").transform;
            GameObject Piece(PrimitiveType type, Vector3 p, Vector3 size, string color, Vector3 turn = default, bool glow = false)
            {
                var piece = Primitive(type, "Peça", p, size, Ink(color), root);
                piece.transform.localRotation = Quaternion.Euler(turn);
                if (glow) piece.GetComponent<Renderer>().sharedMaterial = LootGlow(Ink(color));
                return piece;
            }
            if (Wearing("capa_quadriculada"))
                for (int x = 0; x < 4; x++) for (int y = 0; y < 5; y++)
                    Piece(PrimitiveType.Cube, new Vector3((x - 1.5f) * .19f, 1.08f - y * .19f, -.36f - y * .035f), new Vector3(.19f, .19f, .035f),
                        ((x + y) & 1) == 0 ? "D8424C" : "F6EBD2", new Vector3(10, 0, 0));
            if (Wearing("picareta_cristal"))
            {
                Piece(PrimitiveType.Cylinder, new Vector3(0, .95f, -.52f), new Vector3(.07f, .55f, .07f), "7A5234", new Vector3(0, 0, 38));
                Piece(PrimitiveType.Cube, new Vector3(-.34f, 1.38f, -.52f), new Vector3(.62f, .13f, .13f), "6FE3F5", new Vector3(0, 0, 38), true);
                Piece(PrimitiveType.Cube, new Vector3(-.34f, 1.38f, -.52f), new Vector3(.2f, .2f, .2f), "D0F7FF", new Vector3(0, 0, 38));
            }
            if (Wearing("orelhas_bastet"))
                for (int side = -1; side <= 1; side += 2)
                {
                    Piece(PrimitiveType.Cube, new Vector3(side * .2f, 1.76f, 0), new Vector3(.2f, .2f, .09f), "2B2736", new Vector3(0, 0, 45));
                    Piece(PrimitiveType.Cube, new Vector3(side * .2f, 1.75f, .04f), new Vector3(.12f, .12f, .05f), "F2C14E", new Vector3(0, 0, 45), true);
                }
            if (Wearing("aura_brasa"))
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * Mathf.PI / 5;
                    Piece(PrimitiveType.Cube, new Vector3(Mathf.Cos(angle) * .72f, .09f, Mathf.Sin(angle) * .72f), new Vector3(.11f, .11f + i % 3 * .06f, .11f),
                        "FFB93F", new Vector3(0, i * 36, 45), true);
                }
            if (Wearing("corujinha_ombro"))
            {
                var perch = new Trigger { model = new GameObject("Corujinha"), position = Vector3.zero };
                Animal(perch, "coruja", .42f);
                perch.model.transform.SetParent(root); perch.model.transform.localPosition = new Vector3(.38f, 1.2f, -.02f);
            }
            root.SetParent(wearer, false);
            if (hub) BuildHubCosmetics();
        }

        GameObject hubPets;
        void BuildHubCosmetics()
        {
            if (hubPets) { hubPets.SetActive(false); Destroy(hubPets); }
            hubPets = new GameObject("Lembranças das missões"); hubPets.transform.SetParent(world);
            var root = hubPets.transform;
            if (Wearing("sapo_cavalheiro"))
            {
                Vector3 p = new(-6.05f, 0, -1.65f);
                Model("swamp/frog", p, root, .78f, 170, maxFootprint: 1.05f);
                Primitive(PrimitiveType.Cylinder, "Aba da cartola", p + Vector3.up * .8f, new Vector3(.5f, .02f, .5f), Ink("26222E"), root);
                Primitive(PrimitiveType.Cylinder, "Cartola", p + Vector3.up * .98f, new Vector3(.32f, .17f, .32f), Ink("26222E"), root);
                Primitive(PrimitiveType.Cylinder, "Fita", p + Vector3.up * .86f, new Vector3(.335f, .035f, .335f), Ink("C9474F"), root);
            }
            if (Wearing("boneco_neve")) Snowman(new Vector3(-3.15f, 0, -1.2f), root, .72f);
            if (Array.IndexOf(journal.missionsDone, "8.6") >= 0)
            {
                // The turned shelf shows the alcove behind it.
                Model("dungeon/shelf_large", new Vector3(-6.9f, 0, 3.9f), root, 2.6f, 118, maxFootprint: 2.3f);
                Model("dungeon/chest", new Vector3(-7.7f, 0, 2.7f), root, .8f, 150);
                Lamp(new Vector3(-7.5f, 1.4f, 2.6f), Ink("FFD27A"), 4, 2, root);
            }
        }

        void Snowman(Vector3 p, Transform root, float s)
        {
            void Ball(float y, float size, string color, float x = 0, float z = 0) =>
                Primitive(PrimitiveType.Sphere, "Boneco de neve", p + new Vector3(x, y, z) * s, Vector3.one * size * s, Ink(color), root);
            Ball(.38f, .85f, "F4FAFF"); Ball(1.0f, .62f, "F4FAFF"); Ball(1.46f, .44f, "F4FAFF");
            Primitive(PrimitiveType.Cylinder, "Cachecol", p + Vector3.up * 1.27f * s, new Vector3(.48f, .06f, .48f) * s, Ink("C9474F"), root);
            Ball(1.54f, .07f, "2B2736", .09f, -.2f); Ball(1.54f, .07f, "2B2736", -.09f, -.2f);
            for (int i = 0; i < 3; i++) Ball(.86f + i * .14f, .07f, "2B2736", 0, -.29f);
            var nose = Primitive(PrimitiveType.Cube, "Cenoura", p + new Vector3(0, 1.46f, -.3f) * s, new Vector3(.07f, .07f, .3f) * s, Ink("F08A35"), root);
            nose.transform.rotation = Quaternion.Euler(0, 0, 45);
        }

        void DrawMissionWardrobe()
        {
            ClearUI();
            var body = Panel(804, 590);
            Label("Enfeites das missões", body, 32, 22, 730, 56, 38, parchment, true);
            Label("Todos grátis. Encontre os segredos dos livros.", body, 34, 84, 730, 32, 20, golden);
            for (int i = 0; i < MissionCosmetics.Length; i++)
            {
                var item = MissionCosmetics[i];
                bool open = Unlocked(item.id);
                var row = SlicedPanel(body, 32 + i % 2 * 374, 130 + i / 2 * 90, 366, 80, plate).transform;
                Label(open ? item.name : "???", row, 18, 8, 330, 28, 19, parchment, true);
                var button = UI(!open ? "A descobrir" : Wearing(item.id) ? "Guardar" : "Usar", row, 186, 36, 162, 38,
                    () => { ToggleCosmetic(item.id); DrawMissionWardrobe(); }, size: 17);
                button.interactable = open;
            }
            UI("Voltar", body, 32, 507, 180, 58, DrawWardrobe, size: 19);
            if (hubHero) AttachMissionCosmetics(hubHero, true);
        }

        // ---------- Quest helper (v18: sequential step-by-step + clickable to open Quest Panel) ----------
        RectTransform missionHelper;
        Text missionLines;
        Image missionPlate;
        Text questBtnLabel;

        void BuildMissionHelper()
        {
            missionPlate = Fill(ui, 24, 146, 446, 84, NightInk, 0, 1, Card);
            missionPlate.raycastTarget = true;
            var plateBtn = missionPlate.gameObject.AddComponent<Button>();
            plateBtn.targetGraphic = missionPlate;
            plateBtn.onClick.AddListener(OpenQuestPanel);
            missionHelper = missionPlate.rectTransform;
            missionLines = Label("", missionHelper, 16, 8, 414, 64, 17, parchment);
            missionLines.alignment = TextAnchor.UpperLeft; missionLines.lineSpacing = 1.08f;
            missionLines.horizontalOverflow = HorizontalWrapMode.Wrap; missionLines.verticalOverflow = VerticalWrapMode.Overflow;
            missionLines.supportRichText = true;

            // Dedicated HUD button to open Quest Panel (next to Pause)
            var qBtn = UI("Quests", ui, -382, 22, 110, 44, OpenQuestPanel, new Color(0.22f, 0.18f, 0.30f, 0.94f), 17);
            var qRt = qBtn.GetComponent<RectTransform>();
            qRt.anchorMin = qRt.anchorMax = new Vector2(1, 1);
            qRt.anchoredPosition = new Vector2(-382, -22);
            questBtnLabel = qBtn.GetComponentInChildren<Text>();
        }

        IEnumerable<Mission> ShownMissions()
        {
            var followed = ActiveTrackedMission();
            return missions.Where(m => m.Active && (m.found || m == followed))
                .OrderBy(m => m == followed ? -1 : m.rank == MissionRank.Mandatory ? 0 : 1);
        }

        void DrawMissionHelper()
        {
            if (!missionHelper) return;
            int foundCount = missions.Count(m => m.found);
            if (questBtnLabel) questBtnLabel.text = foundCount > 0 ? $"Quests ({foundCount})" : "Quests";
            var tracked = ActiveTrackedMission();
            var shown = ShownMissions().Take(4).ToArray();
            missionPlate.gameObject.SetActive(tracked != null);
            if (tracked == null) return;

            string modeTag = IsManuallyTracked(tracked) ? "Rastreada" : "Auto";

            string distStr = "";
            if (hero && SequentialQuestTarget(tracked) is Vector3 dest)
                distStr = $"  <color=#8FD8F5>→ {Mathf.RoundToInt(Distance(hero.position, dest))} m</color>";

            var lines = new List<string>
            {
                $"<color=#FFD468><b>★ {tracked.title}</b></color>  <size=14><color=#B8B0C4>[{modeTag}]</color></size>{distStr}"
            };
            var lore = LoreFor(tracked);
            int total = lore?.etapas != null && lore.etapas.Length > 0 ? lore.etapas.Length : 1;
            lines.Add($"<size=15>Passo {Mathf.Min(CurrentStepIndex(tracked, lore), total - 1) + 1}/{total}: {CurrentStepText(tracked)}</size>");
            foreach (var other in shown)
            {
                if (other == tracked) continue;
                string count = other.goal > 1 ? $" {other.step}/{other.goal}" : "";
                lines.Add($"<size=14><color=#BFE3D0>• {other.title}{count}</color></size>");
            }
            missionLines.text = string.Join("\n", lines);
            float height = Mathf.Max(40, missionLines.preferredHeight);
            missionLines.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            missionHelper.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height + 18);
        }

        void BuildBossWard()
        {
            int boss = Array.FindIndex(book.areas, a => a.type == "chefe");
            var strips = new MacroMesh();
            foreach (var link in book.joins)
            {
                int a = board.Tiles[link.a.Key].area, b = board.Tiles[link.b.Key].area;
                if (a == b || a != boss && b != boss) continue;
                int other = a == boss ? b : a;
                if (other >= 0 && book.areas[other].type == "tesouro") continue;
                Vector3 pa = board.Center(link.a), pb = board.Center(link.b), middle = (pa + pb) * .5f;
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 rune = middle + new Vector3(pa.z != pb.z ? i : 0, 0, pa.x != pb.x ? i : 0);
                    rune.y = board.Height(rune.x, rune.z) + .042f;
                    strips.Quad(rune, .2f, .2f);
                }
            }
            macroWards.Add((PublishMacro(strips, "Selo do chefe", MaterialFor(Ink("F0566B")), world), new[] { boss }));
        }
    }
}
