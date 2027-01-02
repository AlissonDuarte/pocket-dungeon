using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        sealed class MineBarrel
        {
            public GameObject go;
            public Vector3 pos;
            public int area;
            public bool exploded;
        }

        struct ForestLightZone
        {
            public Vector3 pos;
            public float radius;
        }

        sealed class BossEventState
        {
            public bool triggeredA;
            public bool triggeredB;
            public bool howlA;
            public bool howlB;
            public float eventTimer;
            public int subWavesLeft;
            public float nextSubWave;
            public string activeEvent;
        }

        readonly List<MineBarrel> mineBarrels = new();
        readonly List<ForestLightZone> forestLightZones = new();
        readonly Dictionary<Opponent, BossEventState> bossEvents = new();
        float forestLightHintClock;

        void ResetDungeonMechanicsAndBossEvents()
        {
            mineBarrels.Clear();
            forestLightZones.Clear();
            bossEvents.Clear();
            forestLightHintClock = 0f;
            ResetBossReworkState();
        }

        // ---------- FLORESTA: ZONAS DE LUZ VS SOMBRA ----------
        void RegisterForestLightZone(Vector3 pos, float radius)
        {
            forestLightZones.Add(new ForestLightZone { pos = pos, radius = radius });
        }

        bool IsInForestLight(Vector3 pos)
        {
            for (int i = 0; i < forestLightZones.Count; i++)
            {
                var z = forestLightZones[i];
                if (Flat(pos - z.pos).sqrMagnitude <= z.radius * z.radius)
                    return true;
            }
            return false;
        }

        float ForestShadowSpeedMult(Opponent foe)
        {
            if (selectedBook != 5 || foe == null || !foe.body) return 1f;
            return IsInForestLight(foe.body.position) ? 1f : 1.15f;
        }

        float ForestShadowDefenseMult(Opponent foe)
        {
            if (selectedBook != 5 || foe == null || !foe.body) return 1f;
            return IsInForestLight(foe.body.position) ? 1f : 0.80f;
        }

        // ---------- MINAS: VANTAGEM DE ALTURA & BARRIS EXPLOSIVOS ----------
        bool HasMineHeightAdvantage(Opponent foe)
        {
            if (selectedBook != 2 || !hero || foe == null || !foe.body) return false;
            return hero.position.y > foe.body.position.y + 0.80f;
        }

        void SpawnMineExplosiveBarrels(System.Random rng)
        {
            if (selectedBook != 2 || !world) return;
            var barrelRoot = new GameObject("BarrisExplosivosMina").transform;
            barrelRoot.SetParent(world, false);

            for (int areaId = 0; areaId < book.areas.Length; areaId++)
            {
                string type = book.areas[areaId].type;
                if (type is not ("combate" or "mini" or "chefe" or "enigma")) continue;
                var candidates = book.cells.Where(t => t.area == areaId && t.c == "." && !t.bridge && string.IsNullOrEmpty(t.up)
                    && !constructionColliders.ContainsKey(t.Key)).ToList();
                if (candidates.Count < 4) continue;

                int count = type == "chefe" ? 3 : 2;
                Vector3 zc = ZoneCenter(areaId);
                for (int k = 0; k < count && candidates.Count > 0; k++)
                {
                    var pick = candidates[rng.Next(candidates.Count)];
                    candidates.Remove(pick);
                    Vector3 p = board.Center(pick);
                    if (Distance(p, zc) < 2.2f) continue;
                    if (mineBarrels.Any(b => Distance(b.pos, p) < 4.5f)) continue;

                    var root = new GameObject("BarrilPolvora_" + areaId + "_" + k);
                    root.transform.SetParent(barrelRoot, false);
                    root.transform.position = p;

                    var mdl = Model("bits/Fuel_B_Barrels", p, root.transform, 1.05f, rng.Next(360), maxFootprint: 1.0f);
                    if (mdl)
                    {
                        foreach (var col in mdl.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
                        TintRenderers(mdl, Ink("D94A2A"));
                    }
                    // Anel de aviso sutil na base para leitura imediata de objeto explosivo.
                    PlaceDecal("decal_heroi_anel", p + Vector3.up * 0.045f, 1.85f, 0f, new Color(1f, 0.42f, 0.14f, 0.72f), root.transform);
                    mineBarrels.Add(new MineBarrel { go = root, pos = p, area = areaId, exploded = false });
                }
            }
        }

        void DetonateMineBarrelsNear(Vector3 hitPos, float triggerRadius)
        {
            if (selectedBook != 2 || mineBarrels.Count == 0) return;
            for (int i = mineBarrels.Count - 1; i >= 0; i--)
            {
                var b = mineBarrels[i];
                if (b.exploded) continue;
                if (Distance(b.pos, hitPos) > triggerRadius) continue;

                b.exploded = true;
                if (b.go) Destroy(b.go);
                Vector3 p = b.pos;

                // Explosão em área: faca de dois gumes (ferir inimigos pesado + ignora couraça do Golem, mas machuca o herói se estiver colado).
                VfxSpecialBurst(p + Vector3.up * 0.6f, Ink("FF9B26"), Ink("FF3A1A"), 4.2f);
                FadeQuad(p + Vector3.up * 0.08f, CrackTex(), new Color(1f, 0.45f, 0.15f, 0.92f), 6.2f, 1.4f, 0.25f);
                shake = Mathf.Max(shake, 0.34f);
                Sfx("hero_charge", 0.9f, 0.78f, 0.88f);

                float foeDmg = Mathf.Max(42f, EffDamage() * 2.8f);
                foreach (var f in foes.ToArray())
                {
                    if (f.hp <= 0) continue;
                    if (Distance(f.body.position, p) <= 4.5f)
                    {
                        f.broken = Mathf.Max(f.broken, 4.0f);
                        Damage(f, foeDmg, tick: false, crit: true, bypassArmor: true);
                        if (f.hp > 0) ApplyFoeBurn(f, 3.0f);
                    }
                }
                if (hero && Distance(hero.position, p) <= 2.65f)
                {
                    Receive(13f * DamageScale, p);
                    Say("Explosão de pólvora!", 1.2f);
                }
            }
        }

        // ---------- PASSIVAS & EVENTOS DE CHEFE / MINI-CHEFE (FACA DE DOIS GUMES) ----------
        BossEventState GetEventState(Opponent foe)
        {
            if (!bossEvents.TryGetValue(foe, out var st))
            {
                st = new BossEventState();
                bossEvents[foe] = st;
            }
            return st;
        }

        // Lobisomem Alfa (Floresta): Frenesi — Cheiro de Sangue (dano e velocidade/cadência escalam conforme vida cai).
        float EnemyPassiveDamageMult(Opponent foe)
        {
            if (foe?.data == null) return 1f;
            float mult = ReworkEnemyDamageMult(foe);
            if (foe.data.id == "lobisomem" && IsMiniBoss(foe) && foe.max > 0f)
            {
                float missing = 1f - Mathf.Clamp01(foe.hp / foe.max);
                mult *= 1f + missing * 0.60f;
            }
            return mult;
        }

        float EnemyPassiveSpeedMult(Opponent foe)
        {
            if (foe?.data == null) return 1f;
            float mult = ForestShadowSpeedMult(foe) * ReworkEnemySpeedMult(foe);
            if (foe.data.id == "lobisomem" && IsMiniBoss(foe) && foe.max > 0f)
            {
                float missing = 1f - Mathf.Clamp01(foe.hp / foe.max);
                mult *= 1f + missing * 0.35f;
            }
            return mult;
        }

        float EnemyPassiveDefenseMult(Opponent foe, Vector3 hitFrom, bool bypassArmor)
        {
            if (foe?.data == null) return 1f;
            float mult = ReworkEnemyDefenseMult(foe);
            if (bypassArmor) return mult;
            mult *= ForestShadowDefenseMult(foe);

            // Guardião do Posto (*golem nas Minas): Couraça de Rocha Viva reduz dano frontal em 35% (costas ou barril ignoram).
            if (selectedBook == 2 && foe.data.id == "golem" && IsMiniBoss(foe) && foe.broken <= 0f)
            {
                Vector3 foeFwd = foe.body ? Flat(foe.body.forward).normalized : Vector3.forward;
                Vector3 toAttacker = foe.body ? Flat(hitFrom - foe.body.position).normalized : Vector3.forward;
                if (Vector3.Dot(foeFwd, toAttacker) > 0.15f)
                    mult *= 0.65f;
            }
            return mult;
        }

        void UpdateBossAndMiniBossEvents(float dt)
        {
            UpdateBossRework(dt);
            if (selectedBook is not (2 or 5)) return;
            forestLightHintClock -= dt;

            foreach (var foe in foes.ToArray())
            {
                if (foe == null || foe.hp <= 0 || !foe.body) continue;
                if (!foe.boss && !IsMiniBoss(foe)) continue;

                string id = foe.data.id;
                float hpRatio = foe.max > 0f ? foe.hp / foe.max : 1f;
                var st = GetEventState(foe);
                var sk = GetSkillState(foe);

                // 1) Lobisomem Alfa (Floresta): Passiva Frenesi + Skill reutilizável Caçada da Matilha (3º bote com delay Souls!)
                if (selectedBook == 5 && id == "lobisomem")
                {
                    if (!st.howlA && hpRatio <= 0.65f)
                    {
                        st.howlA = true;
                        Say("Lobisomem Alfa: Frenesi · Cheiro de Sangue!", 2.0f);
                        if (foe.model) FlashModel(foe.model, new Color(2.6f, 0.25f, 0.2f), 0.35f);
                        VfxRadialSparks(foe.body.position + Vector3.up * 0.9f, Ink("FF3B30"), Ink("990D0D"), 18);
                        shake = Mathf.Max(shake, 0.22f);
                    }
                    if (!st.howlB && hpRatio <= 0.35f)
                    {
                        st.howlB = true;
                        Say("Frenesi Máximo: o Alfa fareja sangue!", 2.2f);
                        if (foe.model) FlashModel(foe.model, new Color(3.2f, 0.18f, 0.14f), 0.45f);
                        VfxRadialSparks(foe.body.position + Vector3.up * 0.9f, Ink("FF241A"), Ink("660000"), 26);
                        shake = Mathf.Max(shake, 0.28f);
                    }

                    if (hpRatio <= 0.65f && st.subWavesLeft <= 0)
                    {
                        sk.packHuntCd -= dt;
                        if (sk.packHuntCd <= 0f)
                        {
                            sk.packHuntCd = 10.5f;
                            st.activeEvent = "cacada_matilha";
                            st.subWavesLeft = 3;
                            st.nextSubWave = 0.25f;
                            Say("Caçada da Matilha! Cuidado com o atraso do 3º bote!", 2.2f);
                        }
                    }
                }
                // 2) Ent Ancião (Floresta): Passiva Casca Regenerativa + Skill reutilizável Labirinto de Raízes
                else if (selectedBook == 5 && id == "ent_anciao")
                {
                    if (time - foe.hurtAt > 4.0f && foe.hp < foe.max)
                    {
                        foe.hp = Mathf.Min(foe.max, foe.hp + foe.max * 0.018f * dt);
                        if (Mathf.FloorToInt(time * 2f) != Mathf.FloorToInt((time - dt) * 2f))
                            VfxRadialSparks(foe.body.position + Vector3.up * 1.4f, Ink("52E87A"), Ink("1B7A3A"), 6);
                    }

                    if (hpRatio <= 0.66f && !entHealingRoots.Any(r => !r.dead && r.ent == foe))
                    {
                        sk.rootLabCd -= dt;
                        if (sk.rootLabCd <= 0f)
                        {
                            sk.rootLabCd = 13.5f;
                            TriggerEntRootLabyrinth(foe);
                        }
                    }
                }
                // 3) Guardião do Posto (*golem nas Minas): Skill reutilizável Sobrecarga Sísmica
                else if (selectedBook == 2 && id == "golem")
                {
                    if (hpRatio <= 0.65f)
                    {
                        sk.seismicCd -= dt;
                        if (sk.seismicCd <= 0f)
                        {
                            sk.seismicCd = 10.0f;
                            TriggerGolemSeismicOverload(foe);
                        }
                    }
                }
                // 4) Golem Capataz (Chefe das Minas): Skill reutilizável Trem de Minério Desgovernado
                else if (selectedBook == 2 && id == "golem_capataz")
                {
                    if (hpRatio <= 0.66f && st.subWavesLeft <= 0)
                    {
                        sk.minecartCd -= dt;
                        if (sk.minecartCd <= 0f)
                        {
                            sk.minecartCd = 14.5f;
                            st.activeEvent = "trem_minerio";
                            st.subWavesLeft = 3;
                            st.nextSubWave = 0.45f;
                            Say("Trem de Minério Desgovernado! Saia dos trilhos!", 2.6f);
                            PlayBossSpecialClip(foe, "Boss_Quake", 1.25f);
                            shake = Mathf.Max(shake, 0.32f);
                        }
                    }
                }

                // Processa sub-ondas de eventos multi-etapa (sem stun gratuito no chefe ao terminar!).
                if (st.subWavesLeft > 0)
                {
                    st.nextSubWave -= dt;
                    if (st.nextSubWave <= 0f)
                    {
                        st.subWavesLeft--;
                        if (st.activeEvent == "cacada_matilha")
                        {
                            bool isThirdDelayed = st.subWavesLeft == 0;
                            ExecuteWerewolfZigZagLunge(foe, delayedThird: isThirdDelayed);
                            // 3º bote tem delay extra de +0.5s estilo Souls para punir esquiva automática!
                            st.nextSubWave = st.subWavesLeft == 1 ? 1.28f : 0.78f;
                        }
                        else if (st.activeEvent == "trem_minerio")
                        {
                            ExecuteMinecartStampedeWave(foe, st.subWavesLeft);
                            st.nextSubWave = 1.65f;
                        }
                    }
                }
            }
        }

        void ExecuteWerewolfZigZagLunge(Opponent foe, bool delayedThird = false)
        {
            if (!hero || !foe.body) return;
            Vector3 p = foe.body.position;
            Vector3 dir = Flat(hero.position - p).normalized;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            float dmg = foe.data.dmg * book.dmg * DamageScale * EnemyPassiveDamageMult(foe) * (delayedThird ? 1.45f : 1.25f);

            // Linha vermelha rápida no chão + bote rasante (no 3º bote, +0.50s de atraso Souls-like!).
            float telegraph = delayedThird ? 1.06f : 0.56f;
            Schedule(p, dir, 1.05f, 8.8f, telegraph, dmg, false, true, StrikeStyle.Fire);
            Vector3 target = Move(Move(Move(p, dir * 2.2f), dir * 2.2f), dir * 2.2f);
            foe.jumpFrom = p; foe.jumpTo = target; foe.jumpTime = foe.jumpDuration = delayedThird ? 0.96f : 0.52f; foe.jumpArc = 0.35f;
            if (foe.model) FlashModel(foe.model, delayedThird ? new Color(3.2f, 1.6f, 0.2f) : new Color(2.8f, 0.25f, 0.2f), delayedThird ? 0.55f : 0.22f);
            Sfx("monster_attack_warning", 0.85f, delayedThird ? 0.65f : 0.85f, delayedThird ? 0.75f : 0.95f);
        }

        void TriggerEntRootLabyrinth(Opponent foe)
        {
            if (!hero || !foe.body) return;
            Vector3 center = foe.body.position;
            float dmg = foe.data.dmg * book.dmg * DamageScale * 1.15f;
            Say("Labirinto de Raízes! Corte o caminho para impedir a cura!", 2.4f);
            PlayBossSpecialClip(foe, "Boss_RootChannel", 1.45f);
            shake = Mathf.Max(shake, 0.28f);

            // 6 linhas cruzadas de raízes espinhosas + 3 poças de esporos pressionando o herói.
            for (int i = 0; i < 6; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 60f + 15f, 0f) * Vector3.forward;
                Schedule(center, dir, 0.95f, 11.5f, 1.05f + (i % 2) * 0.35f, dmg, false, true, StrikeStyle.Poison);
            }
            for (int k = 0; k < 3; k++)
            {
                Vector3 spot = k == 0 ? hero.position : SpawnSpot(fighting >= 0 ? fighting : currentArea);
                Schedule(spot, Vector3.forward, 2.2f, 0f, 1.25f + k * 0.28f, dmg * 0.85f, false, false, StrikeStyle.Poison);
            }
        }

        void TriggerGolemSeismicOverload(Opponent foe)
        {
            if (!foe.body) return;
            Vector3 p = foe.body.position;
            float dmg = foe.data.dmg * book.dmg * DamageScale * 1.35f;
            Say("Sobrecarga Sísmica! Desvie das ondas!", 2.1f);
            shake = Mathf.Max(shake, 0.30f);

            // 2 anéis expansivos de choque (sem stun gratuito ao escapar).
            for (int i = 0; i < 2; i++)
            {
                Schedule(p, Vector3.forward, 3.6f * (i + 1), 0f, 0.95f + i * 0.65f, dmg, false, false, StrikeStyle.Shockwave);
                strikes[^1].inner = 3.2f * i;
            }
        }

        void ExecuteMinecartStampedeWave(Opponent foe, int waveIdx)
        {
            if (!hero || !foe.body) return;
            int area = fighting >= 0 ? fighting : currentArea;
            var room = book.cells.Where(x => x.area == area && x.c != "o").ToArray();
            if (room.Length == 0) return;

            float dmg = foe.data.dmg * book.dmg * DamageScale * 1.45f;
            Vector3 center = ZoneCenter(area);
            bool alongX = (waveIdx % 2 == 0);
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            Vector3 perp = alongX ? Vector3.forward : Vector3.right;

            // 3 faixas paralelas de vagonetes em chamas atravessando a arena (deixa corredores claros para esquivar).
            float[] offsets = { -4.4f, 0f, 4.4f };
            float shift = (waveIdx == 1) ? 2.1f : 0f;
            foreach (float off in offsets)
            {
                Vector3 laneStart = center - axis * 9.5f + perp * (off + shift);
                laneStart.y = board.Height(center.x, center.z);
                Schedule(laneStart, axis, 1.35f, 19f, 1.15f, dmg, false, true, StrikeStyle.Fire);
                // Rastro visual de faíscas na entrada da faixa.
                VfxRadialSparks(laneStart + Vector3.up * 0.7f, Ink("FF9B26"), Ink("FF3A1A"), 10);
            }
            shake = Mathf.Max(shake, 0.25f);
        }

        void OnBossHeavyMoveMiningRocks(Opponent foe, string move)
        {
            if (selectedBook != 2 || foe?.data?.id != "golem_capataz") return;
            if (move is not ("slam" or "quake" or "sweep")) return;
            float dmg = foe.data.dmg * book.dmg * DamageScale * 0.85f;
            for (int i = 0; i < 2; i++)
            {
                Vector3 spot = i == 0 ? hero.position + Flat(hero.forward) * 1.5f : SpawnSpot(fighting >= 0 ? fighting : currentArea);
                Schedule(spot, Vector3.forward, 1.75f, 0f, 1.15f + i * 0.25f, dmg, false, false, StrikeStyle.Rock);
            }
        }
    }
}
