using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // v18 captures & automated QA test:
    // (a) Spike room with physical 3D spikes erupting from the floor,
    // (b) Real attack/status/heal/shield VFX using Kenney Particle Pack (zero generic red spheres/lines),
    // (c) Quest Panel open (story/reason/steps from QuestLore.json) + HUD sequential Quest Help.
    public sealed partial class PocketGame
    {
        IEnumerator V18Film(string folder)
        {
            // ---------- (a) SPIKE ROOM: Claustro dos Espinhos (Crypt, area 6 has spikes=true) ----------
            OpenBook(0); FinishFirstLeaf();
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            int spikeArea = Array.FindIndex(book.areas, a => a.spikes);
            if (spikeArea < 0) spikeArea = 6;
            EnterZone(spikeArea);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            touchMove = Vector2.zero;

            Vector3 c = hero.position;
            hero.position = Move(c, new Vector3(0f, 0f, -2.2f));
            forward = Vector3.forward;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);

            // Schedule 3 spike clusters right in front of the hero: 2 erupting now + 1 in telegraph phase
            Schedule(Move(c, new Vector3(-1.6f, 0f, 0.8f)), forward, 1.25f, 2f, 0.05f, 0f, false, false, StrikeStyle.Spike);
            Schedule(Move(c, new Vector3(0.3f, 0f, 1.4f)), forward, 1.25f, 2f, 0.05f, 0f, false, false, StrikeStyle.Spike);
            Schedule(Move(c, new Vector3(1.8f, 0f, 0.6f)), forward, 1.25f, 2f, 0.85f, 0f, false, false, StrikeStyle.Spike);

            for (int f = 0; f < 10; f++)
            {
                UpdateHazards(0.033f);
                UpdateV18Traps(0.033f);
                UpdateV16Vfx(0.033f);
                yield return null;
            }
            Still(folder, "v18_01_sala_espinhos");

            // ---------- (b) COMBAT VFX: Slash + Styled Telegraphs (no red spheres/lines) + Heal + Shield + Status ----------
            EnterZone(1);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            strikes.Clear();
            Vector3 arena = hero.position;
            hero.position = Move(arena, new Vector3(0f, 0f, -2.0f));
            forward = Vector3.forward;
            hero.rotation = Quaternion.LookRotation(forward);

            // Spawn 3 foes with distinct status effects: Burn, Slow, Stun
            Spawn("guerreiro", arena + new Vector3(-2.3f, 0f, 1.3f));
            Spawn("mago", arena + new Vector3(0.0f, 0f, 1.6f));
            Spawn("carcereiro", arena + new Vector3(2.4f, 0f, 1.3f));
            if (foes.Count >= 3)
            {
                foes[0].burn = 5f; foes[0].stun = 0.01f;
                foes[1].slow = 5f; foes[1].stun = 0.01f;
                foes[2].stun = 5f;
                foreach (var f in foes) f.body.rotation = Quaternion.LookRotation(Vector3.back);
            }

            // Hero shield + poison status + heal burst + styled ground telegraphs (arcane circle + fire line) + big slash
            orbShield = MaxNow * 0.25f; orbShieldTime = 18f;
            poison = 4f;
            VfxHealBurst(hero.position);
            VfxShieldAbsorb(hero.position, perfectBlock: true);
            Schedule(arena + new Vector3(-2.0f, 0f, -0.4f), Vector3.right, 1.6f, 2f, 0.7f, 0f, false, false, StrikeStyle.Arcane);
            Schedule(arena + new Vector3(0.4f, 0f, -0.8f), (Vector3.forward + Vector3.right * 0.4f).normalized, 0.75f, 5.5f, 0.7f, 0f, false, true, StrikeStyle.Fire);
            SpawnSwoosh(hero.position, forward, 3.0f, 190f, Color.white);
            VfxHitImpact(arena + new Vector3(0.0f, 1.0f, 1.4f), crit: true, isSkeleton: true);
            CameraFollow(true);

            for (int f = 0; f < 8; f++)
            {
                UpdateHazards(0.033f);
                UpdateV18Traps(0.033f);
                UpdateV16Vfx(0.033f);
                UpdateStatusVfx(0.033f);
                AnimatePresentation(0.033f);
                DrawPlayStatus();
                yield return null;
            }
            Still(folder, "v18_02_combate_vfx_status");

            // ---------- (c) QUEST HELP HUD (sequential step + manual tracking) & QUEST PANEL OPEN ----------
            poison = 0f; orbShield = 0f;
            // Discover 3 quests in Crypt so the list and tracking toggle are rich and realistic
            foreach (var m in missions.Take(4)) m.found = true;
            var squireQuest = missions.FirstOrDefault(m => m.id == "1.2");
            if (squireQuest != null)
            {
                squireQuest.step = 1; // step 2 of 4 in progress
                trackedMissionId = squireQuest.id;
            }
            DrawPlayStatus();
            yield return Film(4);
            Still(folder, "v18_03_quest_help_hud");

            // Open Quest Panel on the tracked quest
            OpenQuestPanel();
            yield return Film(3);
            Still(folder, "v18_04_painel_quests");
            CloseQuestPanel();

            view.targetTexture = null;
            Debug.Log("POCKET V18 OK");
            Application.Quit();
        }

        void TestV18(Action<bool, string> Check)
        {
            // 1. Kenney Particle Pack textures loaded in URP
            string[] mustExist = { "circle_03", "magic_05", "fire_01", "smoke_04", "spark_04", "spark_05", "star_04", "star_06", "scorch_02", "trace_05" };
            int loaded = mustExist.Count(n => Resources.Load<Texture2D>("Pocket/VfxPack/" + n) != null);
            Check(loaded == mustExist.Length, $"Kenney Particle Pack URP: {loaded}/{mustExist.Length} texturas carregadas");

            // 2. QuestLore.json loaded with 55 quests
            var lore = QuestLore();
            Check(lore.Count >= 54, $"QuestLore.json carregado com {lore.Count} quests");

            // 3. Open Crypt: verify physical spike cluster on StrikeStyle.Spike and no generic red primitive
            OpenBook(0); FinishFirstLeaf();
            int spikeArea = Array.FindIndex(book.areas, a => a.spikes);
            Check(spikeArea >= 0, $"Sala de espinhos encontrada na Cripta (area {spikeArea})");
            strikes.Clear(); activeTrapAnims.Clear();
            Schedule(hero.position + Vector3.forward * 2f, forward, 1.2f, 2f, 0.05f, 0f, false, false, StrikeStyle.Spike);
            Check(strikes.Count == 1 && strikes[0].prop != null && strikes[0].mark.name == "Telegraph_Spike",
                "Telegraph estilizado de espinhos criado com malha 3D física (sem cubo/cilindro vermelho)");
            UpdateHazards(0.1f);
            Check(activeTrapAnims.Count >= 1 && activeTrapAnims[0].movable != null,
                "Detonação dos espinhos gera animação física 3D subindo do chão");

            // 4. Quest tracking manual -> untrack -> auto fallback + sequential step
            foreach (var m in missions.Take(3)) m.found = true;
            var q2 = missions.FirstOrDefault(m => m.id == "1.2");
            Check(q2 != null, "Quest 1.2 presente na Cripta");
            if (q2 != null)
            {
                ToggleTrackMission(q2);
                Check(ActiveTrackedMission() == q2 && IsManuallyTracked(q2), "Rastreamento manual selecionou quest 1.2");
                string step0 = CurrentStepText(q2);
                q2.step = 1;
                string step1 = CurrentStepText(q2);
                Check(!string.IsNullOrEmpty(step0) && !string.IsNullOrEmpty(step1) && step0 != step1,
                    $"Quest Help sequencial avança de etapa: '{step0}' -> '{step1}'");
                ToggleTrackMission(q2);
                var autoAfter = ActiveTrackedMission();
                Check(!IsManuallyTracked(q2) && autoAfter != null && autoAfter.id == "1.1",
                    $"Ao desmarcar, Quest Help volta automaticamente para outra quest ativa ({autoAfter?.id})");
            }
        }
    }
}
