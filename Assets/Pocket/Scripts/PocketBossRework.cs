using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    /// <summary>
    /// Dinâmicas e skills reutilizáveis dos chefes principais e mini-chefes (Livros 1 a 7).
    /// Todas as habilidades funcionam em cooldown contínuo como skills próprias dos chefes.
    /// </summary>
    public sealed partial class PocketGame
    {
        // ---------- STATUS EXTRAS DO HERÓI ----------
        float heroStun, heroRoot, heroChainsFrenzy;
        float heroKnockUp, heroKnockUpDur, heroKnockSpeed;
        Vector3 heroKnockDir;
        int heroFrostMarks;
        float heroFrostMarkTimer;
        Opponent heroHookPuller;
        float heroHookPullTime;

        // ---------- 1.1 REI ESQUELETO: PILHAS DE OSSOS ----------
        sealed class BonePile
        {
            public GameObject go;
            public Vector3 pos;
            public string kind;
        }
        readonly List<BonePile> skeletonBonePiles = new();
        Opponent skeletonSummoner;
        float skeletonConjureTimer;
        float skeletonConjureCooldown;
        float skeletonFreshSummonCooldown;

        // ---------- 1.0 CARCEREIRO: GANCHO LINEAR RÁPIDO ----------
        sealed class HookProjectile
        {
            public Opponent caster;
            public GameObject go;
            public Transform chainBar;
            public LineRenderer chainLine;
            public Vector3 origin, pos, dir;
            public float speed, traveled, maxDist, damage;
        }
        readonly List<HookProjectile> activeHooks = new();

        // ---------- 2.0 BRUXA DO LODO: POÇAS DE CURA ----------
        sealed class WitchPuddle
        {
            public GameObject go;
            public Vector3 pos;
            public float radius, life, vfxClock;
        }
        readonly List<WitchPuddle> witchPuddles = new();
        float witchHealHintClock;

        // ---------- 2.1 SAPO REI: POÇAS DE FLOOD QUE INVOCAM MONSTROS ----------
        sealed class ToadFloodZone
        {
            public GameObject go;
            public Vector3 pos;
            public float radius, life;
        }
        readonly List<ToadFloodZone> toadFloodZones = new();
        float toadFloodExpose;

        // ---------- 3.1 GOLEM CAPATAZ: GOBLINS COM PEDRAS E BARRIS ----------
        sealed class GoblinThrower
        {
            public Opponent foe;
            public GameObject carriedProp;
            public bool isBarrel;
            public float throwCd;
            public Vector3 flankTarget;
            public float repathClock;
        }
        readonly List<GoblinThrower> goblinThrowers = new();

        // ---------- 4.0 ESCORPIÃO REI: MERGULHO NA AREIA ----------
        sealed class ScorpionBurrow
        {
            public Opponent foe;
            public GameObject columnGo;
            public Vector3 pos, dir;
            public float timer, speed;
        }
        readonly List<ScorpionBurrow> scorpionBurrows = new();

        // ---------- 4.1 FARAÓ SERPENTE: PILARES DESTRUTÍVEIS + TEMPESTADE ----------
        sealed class PharaohPillar
        {
            public GameObject go;
            public Vector3 pos;
            public int hp, maxHp;
            public bool broken;
        }
        readonly List<PharaohPillar> pharaohPillars = new();
        Opponent pharaohChanneler;
        float pharaohStormTime;

        // ---------- 5.0 YETI: BOLA DE NEVE PERSEGUIDORA ----------
        sealed class YetiSnowball
        {
            public Opponent foe;
            public GameObject ballGo;
            public Vector3 pos, dir;
            public float timer, speed, size;
        }
        readonly List<YetiSnowball> yetiSnowballs = new();

        // ---------- 5.1 RAINHA GLACIAL: BRASEIROS, ESPINHOS & TEMPESTADE ----------
        sealed class IceQueenBrazier
        {
            public GameObject go;
            public GameObject flameGo;
            public Light flameLight;
            public Vector3 pos;
            public bool lit;
        }
        readonly List<IceQueenBrazier> iceQueenBraziers = new();
        float iceBlizzardTime;
        float iceBlizzardVfxClock;

        // ---------- 6.1 ENT ANCIÃO: 3 RAÍZES DE CURA DESTRUTÍVEIS ----------
        sealed class EntHealingRoot
        {
            public Opponent ent;
            public GameObject go;
            public Transform tether;
            public LineRenderer beamCore;
            public LineRenderer beamAura;
            public Vector3 pos;
            public float hp, maxHp, life, maxLife, healFraction, healedSoFar;
            public bool dead;
        }
        readonly List<EntHealingRoot> entHealingRoots = new();

        // ---------- 7.0 SENTINELA DE FERRO: SUPERAQUECIMENTO ----------
        sealed class SentinelHeatState
        {
            public float heat; // 0..100
            public float incandescentTimer;
            public float trailClock;
        }
        readonly Dictionary<Opponent, SentinelHeatState> sentinelHeats = new();

        // ---------- 7.1 FERREIRO INFERNAL: 3 ARMAS (MARTELO / ESPADA / CORRENTES) ----------
        sealed class BlacksmithState
        {
            public int weaponStage; // 1 = Martelo, 2 = Espada em chamas, 3 = Correntes
            public bool threwHammer;
            public bool threwSword;
            public int swordComboLeft;
            public float swordComboTimer;
            public float chainBindCd;
            public float hammerPrepTimer;
            public Vector3 hammerPrepAim;
            public bool hammerPreparing;
        }
        readonly Dictionary<Opponent, BlacksmithState> blacksmithStates = new();

        sealed class BossThrownWeapon
        {
            public Opponent caster;
            public GameObject go;
            public Vector3 pos, dir;
            public float speed, life, damage;
            public bool isSword;
        }
        readonly List<BossThrownWeapon> bossThrownWeapons = new();

        // ---------- COOLDOWNS REUTILIZÁVEIS DE SKILLS POR INIMIGO ----------
        sealed class ReworkSkillState
        {
            public float hookCd = 3.2f;
            public float hookTelegraph;
            public Vector3 hookAim;
            public float followUpTimer;
            public Vector3 followUpAxis;
            public float burrowCd = 4.2f;
            public float snowballCd = 4.0f;
            public float iceSpikeCd = 4.5f;
            public int iceSpikesLeft;
            public float iceSpikeNext;
            public float blizzardCd = 5.5f;
            public float entRootsCd = 5.5f;
            public float chainSkillCd = 4.5f;
            public float seismicCd = 4.5f;
            public float packHuntCd = 4.5f;
            public float minecartCd = 5.0f;
            public float rootLabCd = 5.5f;
        }
        readonly Dictionary<Opponent, ReworkSkillState> skillStates = new();

        ReworkSkillState GetSkillState(Opponent foe)
        {
            if (!skillStates.TryGetValue(foe, out var st))
            {
                st = new ReworkSkillState();
                skillStates[foe] = st;
            }
            return st;
        }

        void ResetBossReworkState()
        {
            heroStun = heroRoot = heroChainsFrenzy = 0f;
            heroKnockUp = heroKnockUpDur = heroKnockSpeed = 0f;
            heroFrostMarks = 0; heroFrostMarkTimer = 0f;
            heroHookPuller = null; heroHookPullTime = 0f;

            skeletonBonePiles.Clear();
            skeletonSummoner = null;
            skeletonConjureTimer = 0f;
            skeletonConjureCooldown = 5f;
            skeletonFreshSummonCooldown = 4.0f;

            activeHooks.Clear();
            witchPuddles.Clear();
            witchHealHintClock = 0f;
            toadFloodZones.Clear();
            toadFloodExpose = 0f;
            goblinThrowers.Clear();
            scorpionBurrows.Clear();
            pharaohPillars.Clear();
            pharaohChanneler = null;
            pharaohStormTime = 0f;
            yetiSnowballs.Clear();
            iceQueenBraziers.Clear();
            iceBlizzardTime = 0f;
            iceBlizzardVfxClock = 0f;
            entHealingRoots.Clear();
            sentinelHeats.Clear();
            blacksmithStates.Clear();
            bossThrownWeapons.Clear();
            skillStates.Clear();
            ResetBossReworkVfx();
            ResetCartographerReworkState();
        }

        // ---------- ESTRUTURAS DE ARENA (PILARES DO FARAÓ E BRASEIROS DA RAINHA) ----------
        void SpawnBossArenaStructures(System.Random rng)
        {
            if (!world || book == null) return;
            int bossArea = Array.FindIndex(book.areas, a => a.type == "chefe");
            if (bossArea < 0) return;
            Vector3 center = ZoneCenter(bossArea);
            var roomTiles = book.cells.Where(t => t.area == bossArea && t.c == "." && !t.bridge && string.IsNullOrEmpty(t.up)).ToList();
            if (roomTiles.Count == 0) return;

            // Livro 4 (Templo das Areias): 4 pilares destrutíveis na arena do Faraó Serpente
            if (selectedBook == 3)
            {
                var holder = new GameObject("PilaresArenaFarao").transform;
                holder.SetParent(world, false);
                Vector3[] dirs = { new(1, 0, 1), new(-1, 0, 1), new(1, 0, -1), new(-1, 0, -1) };
                for (int i = 0; i < dirs.Length; i++)
                {
                    Vector3 want = center + dirs[i].normalized * 5.2f;
                    var best = roomTiles.OrderBy(t => Distance(board.Center(t), want)).First();
                    Vector3 p = board.Center(best);
                    if (pharaohPillars.Any(x => Distance(x.pos, p) < 3.2f)) continue;

                    var root = BuildPharaohPillarVisual(holder, p, i);
                    pharaohPillars.Add(new PharaohPillar { go = root, pos = p, hp = 3, maxHp = 3, broken = false });
                }
            }
            // Livro 5 (Fortaleza de Gelo): 2 braseiros acesos na arena da Rainha Glacial
            else if (selectedBook == 4)
            {
                var holder = new GameObject("BraseirosRainhaGlacial").transform;
                holder.SetParent(world, false);
                Vector3[] offsets = { new(-5.4f, 0f, 0.5f), new(5.4f, 0f, 0.5f) };
                for (int i = 0; i < offsets.Length; i++)
                {
                    Vector3 want = center + offsets[i];
                    var best = roomTiles.OrderBy(t => Distance(board.Center(t), want)).First();
                    Vector3 p = board.Center(best);

                    var root = BuildIceBrazierVisual(holder, p, i, out var flame, out var lgt);
                    iceQueenBraziers.Add(new IceQueenBrazier { go = root, flameGo = flame, flameLight = lgt, pos = p, lit = true });
                }
            }
        }

        // ---------- VERIFICAÇÕES DE ESTADO DO HERÓI ----------
        bool IsHeroIncapacitated => heroStun > 0f || heroRoot > 0f || heroKnockUp > 0f || heroHookPullTime > 0f;

        void ApplyHeroStun(float dur, string msg = null)
        {
            heroStun = Mathf.Max(heroStun, dur);
            action = 0; actionTime = 0f;
            if (!string.IsNullOrEmpty(msg)) Say(msg, 1.6f);
            if (hero) VfxRadialSparks(hero.position + Vector3.up * 1.5f, Ink("FFE066"), Ink("FF8800"), 12);
        }

        void ApplyHeroKnockUp(float dur, Vector3 dir, float speed)
        {
            heroKnockUp = Mathf.Max(heroKnockUp, dur);
            heroKnockUpDur = Mathf.Max(heroKnockUpDur, dur);
            heroKnockDir = Flat(dir).sqrMagnitude > 0.01f ? Flat(dir).normalized : Vector3.zero;
            heroKnockSpeed = speed;
            action = 0; actionTime = 0f;
        }

        void UpdateHeroReworkStatus(float dt)
        {
            if (heroStun > 0f) heroStun = Mathf.Max(0f, heroStun - dt);
            if (heroRoot > 0f) heroRoot = Mathf.Max(0f, heroRoot - dt);
            if (heroChainsFrenzy > 0f) heroChainsFrenzy = Mathf.Max(0f, heroChainsFrenzy - dt);

            // Puxão do gancho do Carcereiro
            if (heroHookPullTime > 0f && heroHookPuller != null && heroHookPuller.hp > 0 && heroHookPuller.body)
            {
                heroHookPullTime -= dt;
                Vector3 target = heroHookPuller.body.position + Flat(hero.position - heroHookPuller.body.position).normalized * 1.55f;
                Vector3 step = Flat(target - hero.position);
                hero.position = Move(hero.position, step * Mathf.Clamp01(dt * 12f));
                if (heroHookPullTime <= 0f)
                {
                    float slamDmg = heroHookPuller.data.dmg * book.dmg * DamageScale * 1.15f;
                    invincible = 0f;
                    Receive(slamDmg, heroHookPuller.body.position, heroHookPuller);
                    ApplyHeroStun(1.0f, "Preso pelo gancho do Carcereiro!");
                    VfxSpecialBurst(hero.position + Vector3.up * 0.8f, Ink("FFB84D"), Ink("CC3311"), 2.4f);
                    shake = Mathf.Max(shake, 0.30f);
                    heroHookPuller = null;
                }
            }

            // Knock-up (Yeti bola de neve / Espinhos da Rainha Glacial)
            if (heroKnockUp > 0f)
            {
                heroKnockUp = Mathf.Max(0f, heroKnockUp - dt);
                if (heroKnockSpeed > 0.05f && heroKnockDir.sqrMagnitude > 0.01f)
                    hero.position = Move(hero.position, heroKnockDir * (heroKnockSpeed * dt));
                if (costume)
                {
                    float u = heroKnockUpDur > 0.01f ? 1f - (heroKnockUp / heroKnockUpDur) : 1f;
                    float arc = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * 2.15f;
                    var lp = costume.localPosition;
                    costume.localPosition = new Vector3(lp.x, arc, lp.z);
                }
                if (heroKnockUp <= 0f && costume)
                {
                    var lp = costume.localPosition;
                    costume.localPosition = new Vector3(lp.x, 0f, lp.z);
                    heroKnockUpDur = 0f; heroKnockSpeed = 0f;
                }
            }

            // Marcas de Gelo da Rainha Glacial (reseta em 10s; braseiro aceso derrete mais rápido)
            if (heroFrostMarks > 0)
            {
                bool nearLitBrazier = iceQueenBraziers.Any(b => b.lit && Distance(b.pos, hero.position) < 3.6f);
                heroFrostMarkTimer -= dt * (nearLitBrazier ? 2.4f : 1f);
                if (heroFrostMarkTimer <= 0f)
                {
                    heroFrostMarks = 0;
                    heroFrostMarkTimer = 0f;
                }
            }
        }

        // ---------- MODIFICADORES DE DANO / VELOCIDADE / DEFESA DO REWORK ----------
        float ReworkEnemyDefenseMult(Opponent foe)
        {
            if (foe == null) return 1f;
            float mult = 1f;
            // 4.1 Faraó Serpente: toma 50% menos dano enquanto canaliza a tempestade de areia
            if (foe == pharaohChanneler && pharaohStormTime > 0f) mult *= 0.50f;
            // 6.1 Ent Ancião: enquanto há raízes de cura vivas, parece vulnerável mas toma 65% menos dano
            if (foe.data?.id == "ent_anciao" && entHealingRoots.Any(r => !r.dead && r.ent == foe)) mult *= 0.35f;
            // 7.0 Sentinela de Ferro: incandescente recebe +50% de dano!
            if (sentinelHeats.TryGetValue(foe, out var sh) && sh.incandescentTimer > 0f) mult *= 1.50f;
            return mult;
        }

        float ReworkEnemyDamageMult(Opponent foe)
        {
            if (foe == null) return 1f;
            float mult = 1f;
            if (sentinelHeats.TryGetValue(foe, out var sh) && sh.incandescentTimer > 0f) mult *= 1.30f;
            return mult;
        }

        float ReworkEnemySpeedMult(Opponent foe)
        {
            if (foe == null) return 1f;
            float mult = 1f;
            if (sentinelHeats.TryGetValue(foe, out var sh) && sh.incandescentTimer > 0f) mult *= 1.40f;
            // 7.1 Correntes do Ferreiro Infernal: monstros em frenesi!
            if (heroChainsFrenzy > 0f && !foe.boss) mult *= 1.55f;
            return mult;
        }

        float ReworkHeroIncomingDamageMult(Opponent attacker)
        {
            // 7.1 Enquanto preso nas correntes do Ferreiro, o herói recebe menos dano dos monstros em frenesi
            if (heroChainsFrenzy > 0f && attacker != null && !attacker.boss) return 0.55f;
            return 1f;
        }

        bool IsEnemyUntargetableOrBurrowed(Opponent foe)
        {
            if (foe == null) return false;
            return scorpionBurrows.Any(b => b.foe == foe);
        }

        // ---------- MORTE DE INIMIGOS: PILHA DE OSSOS (REI ESQUELETO) ----------
        void OnEnemyDiedBossRework(Opponent foe, Vector3 deathPos)
        {
            if (foe == null) return;
            goblinThrowers.RemoveAll(g => g.foe == foe);
            sentinelHeats.Remove(foe);
            CleanupSentinelVfx(foe);
            blacksmithStates.Remove(foe);
            skillStates.Remove(foe);
            OnCartographerEnemyDied(foe);

            // 1.1 Rei Esqueleto: esqueletos mortos na luta viram Pilha de Ossos permanente até serem ressuscitados
            if (selectedBook == 0 && !foe.boss && fighting >= 0 && book.areas[fighting].type == "chefe"
                && foes.Any(f => f.boss && f.hp > 0 && f.data.id == "rei"))
            {
                if (skeletonBonePiles.Count < 14)
                {
                    var pileGo = BuildBonePileVisual(deathPos);
                    skeletonBonePiles.Add(new BonePile { go = pileGo, pos = deathPos, kind = foe.data.id });
                }
            }
        }

        // ---------- SPAWN DE GOBLINS COM PEDRAS/BARRIS (3.1 GOLEM CAPATAZ) ----------
        void OnEnemySpawnedBossRework(Opponent foe)
        {
            if (foe == null || foe.boss || !foe.body) return;
            if (selectedBook == 2 && fighting >= 0 && book.areas[fighting].type == "chefe"
                && (foe.data.id == "goblin" || foe.data.id == "bombeiro"))
            {
                bool barrel = foe.data.id == "bombeiro" || (goblinThrowers.Count % 2 == 1);
                var prop = Primitive(barrel ? PrimitiveType.Cylinder : PrimitiveType.Sphere,
                    barrel ? "BarrilGoblin" : "PedraGoblin",
                    foe.body.position + Vector3.up * 1.65f,
                    barrel ? new Vector3(0.55f, 0.42f, 0.55f) : new Vector3(0.52f, 0.48f, 0.52f),
                    barrel ? Ink("D94A2A") : Ink("78716C"),
                    foe.body);
                goblinThrowers.Add(new GoblinThrower
                {
                    foe = foe,
                    carriedProp = prop,
                    isBarrel = barrel,
                    throwCd = 1.6f + (goblinThrowers.Count % 3) * 0.65f,
                    flankTarget = SpawnSpot(fighting),
                    repathClock = 0.2f
                });
            }
        }

        // ---------- GOLPES DE JOGADOR EM CONSTRUCTOS (6.1 RAÍZES DO ENT ANCIÃO) ----------
        void HitBossConstructs(Vector3 origin, float reach, Vector3 dir, float dot, float dmg)
        {
            if (entHealingRoots.Count == 0) return;
            for (int i = entHealingRoots.Count - 1; i >= 0; i--)
            {
                var r = entHealingRoots[i];
                if (r.dead) continue;
                Vector3 delta = Flat(r.pos - origin);
                if (delta.magnitude > reach + 0.85f) continue;
                if (dot > -0.95f && delta.sqrMagnitude > 0.25f && Vector3.Dot(delta.normalized, dir) < dot) continue;
                DamageEntHealingRoot(r, dmg);
            }
        }

        void HitBossConstructsPoint(Vector3 point, float radius, float dmg)
        {
            if (entHealingRoots.Count == 0) return;
            for (int i = entHealingRoots.Count - 1; i >= 0; i--)
            {
                var r = entHealingRoots[i];
                if (r.dead) continue;
                if (Distance(r.pos, point) <= radius + 0.85f)
                    DamageEntHealingRoot(r, dmg);
            }
        }

        void DamageEntHealingRoot(EntHealingRoot r, float dmg)
        {
            r.hp -= dmg;
            PopNumber(r.pos + Vector3.up * 1.4f, dmg, Ink("7CFF8A"), 0.13f, "!");
            VfxRadialSparks(r.pos + Vector3.up * 0.8f, Ink("52E87A"), Ink("1B7A3A"), 10);
            SfxMonsterHit();
            if (r.hp > 0f) return;

            r.dead = true;
            if (r.go) Destroy(r.go);
            VfxSpecialBurst(r.pos + Vector3.up * 0.6f, Ink("7CFF8A"), Ink("268A3E"), 2.1f);

            // Regra 6.1: quando uma raiz quebra, a cura de cada raiz restante aumenta em +3% da vida total!
            int alive = 0;
            foreach (var other in entHealingRoots)
            {
                if (other.dead) continue;
                other.healFraction += 0.03f;
                alive++;
            }
            if (alive > 0)
                Say($"Raiz destruída! As {alive} restantes curam +3%!", 1.8f);
            else
                Say("Todas as raízes quebradas! Cura do Ent interrompida!", 2.0f);
        }

        // ---------- HOOK EM STRIKES INIMIGOS (DETONAÇÃO / IMPACTO NO HERÓI) ----------
        void OnEnemyStrikeDetonatedRework(Strike s, bool hitHero)
        {
            if (s == null || s.player) return;

            // 2.0 Bruxa do Lodo: cada disparo cria uma poça persistente que a cura
            if (s.caster != null && s.caster.data?.id == "bruxa" && IsMiniBoss(s.caster))
            {
                SpawnWitchPuddle(s.center);
            }

            // 2.1 Sapo Rei: flood cria poças que invocam monstros se o herói pisar
            if (s.caster != null && s.caster.data?.id == "sapo_rei" && s.powerKind == "flood")
            {
                SpawnToadFloodZone(s.center);
            }

            // 3.1 Goblin arremessando barril: explode na chegada como barril da mina!
            if (s.powerKind == "goblin_barrel")
            {
                VfxSpecialBurst(s.center + Vector3.up * 0.5f, Ink("FF9B26"), Ink("FF3A1A"), 3.6f);
                shake = Mathf.Max(shake, 0.25f);
                foreach (var f in foes.ToArray())
                    if (f.hp > 0 && f.boss && Distance(f.body.position, s.center) <= 3.6f)
                        Damage(f, Mathf.Max(32f, EffDamage() * 2.0f), tick: false, crit: true, bypassArmor: true);
            }

            // 4.1 Faraó Serpente: dive / roots / line / nova quebram pilares da arena!
            if (selectedBook == 3 && s.caster != null && s.caster.data?.id == "farao"
                && s.powerKind is "dive" or "roots" or "line" or "nova")
            {
                DamagePharaohPillarsInStrike(s, s.powerKind == "dive" ? 2 : 1);
            }

            // 5.1 Rainha Glacial: linhas de gelo apagam braseiros permanentemente na run!
            if (selectedBook == 4 && s.caster != null && s.caster.data?.id == "rainha" && s.line)
            {
                foreach (var b in iceQueenBraziers)
                {
                    if (!b.lit) continue;
                    if (Hits(s, b.pos))
                    {
                        ExtinguishBrazier(b);
                        Say("A linha de gelo apagou um braseiro!", 2.0f);
                    }
                }
            }

            // 5.1 Espinhos de gelo da Rainha Glacial: brotam cristais 3D + empurram o player + slow ao acertar
            if (s.powerKind == "ice_queen_spike")
            {
                VfxIceQueenSpikeErupt(s.center, s.width);
            }
            if (hitHero && s.powerKind == "ice_queen_spike")
            {
                Vector3 pushDir = Flat(hero.position - s.center);
                if (pushDir.sqrMagnitude < 0.01f) pushDir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                ApplyHeroKnockUp(0.45f, pushDir.normalized, 9.5f);
                ApplyHeroChill(2.8f);
            }

            // 5.1 Rainha Glacial: 3 marcas de gelo -> congela e recebe 4º golpe mais forte!
            if (hitHero && s.caster != null && s.caster.data?.id == "rainha" && s.powerKind != "frost_shatter_4th")
            {
                ApplyIceQueenFrostMark(s.caster);
            }

            // 7.1 Ferreiro Infernal: correntes prendem o player + monstros em frenesi!
            if (hitHero && s.powerKind == "blacksmith_chain_bind")
            {
                heroRoot = Mathf.Max(heroRoot, 2.2f);
                heroChainsFrenzy = Mathf.Max(heroChainsFrenzy, 2.6f);
                action = 0; actionTime = 0f;
                Say("Preso pelas Correntes! Os monstros entram em frenesi!", 2.2f);
                VfxSpecialBurst(hero.position + Vector3.up * 0.9f, Ink("FF7722"), Ink("881100"), 2.4f);
            }

            OnCartographerStrikeDetonated(s, hitHero);
        }

        // ---------- INTERCEPTAÇÃO DE ATAQUE DE MINI-CHEFES E CHEFES ----------
        bool TryCustomMiniBossAttack(Opponent e, Vector3 p, Vector3 axis, float dmg)
        {
            if (e == null || e.boss || !IsMiniBoss(e)) return false;
            string id = e.data.id;
            var sk = GetSkillState(e);

            // 3.0 Golem Guardião do Posto (< 50% HP): agenda follow-up horizontal de grande alcance após cada slam
            if (selectedBook == 2 && id == "golem" && e.max > 0f && e.hp <= e.max * 0.50f)
            {
                sk.followUpTimer = 0.38f;
                sk.followUpAxis = axis;
            }

            // 5.0 Yeti Ancião: substitui o slam genérico por patada rápida (a Bola de Neve é skill própria em cooldown)
            if (id == "yeti")
            {
                Schedule(p + axis * 1.15f, axis, 2.0f, 0f, 0.36f, dmg * 0.95f, false, false, StrikeStyle.Ice);
                OnEnemyStrikeScheduled(strikes[^1], e, "yeti_claw", false);
                return true;
            }

            // 7.0 Sentinela de Ferro: cada ataque aquece a armadura até ficar incandescente!
            if (selectedBook == 6 && id == "automato")
            {
                AddSentinelHeat(e, 26f);
                bool hot = sentinelHeats.TryGetValue(e, out var sh) && sh.incandescentTimer > 0f;
                Schedule(p + axis * 0.95f, axis, hot ? 2.85f : 2.35f, 0f, hot ? 0.24f : 0.34f, dmg, false, false, hot ? StrikeStyle.Fire : StrikeStyle.Rock);
                OnEnemyStrikeScheduled(strikes[^1], e, hot ? "sentinel_hot_slam" : "slam", true);
                return true;
            }

            return false;
        }

        bool TryCustomBossAttack(Opponent enemy, Vector3 p, Vector3 axis, float damage)
        {
            if (enemy == null || !enemy.boss) return false;

            // 7.1 Ferreiro Infernal: 3 estilos de arma por fase (Martelo Souls-like -> Espada 3-hit -> Correntes)
            if (enemy.data.id == "ferreiro")
            {
                ExecuteBlacksmithAttack(enemy, p, axis, damage);
                return true;
            }

            // 8.1 O Cartógrafo: kit arcano próprio (inversão de controles, clone, explosões + puxão/empurrão)
            if (TryCustomCartographerBossAttack(enemy, p, axis, damage)) return true;

            return false;
        }

        // ---------- LOOP PRINCIPAL DE ATUALIZAÇÃO (TODAS AS SKILLS REUTILIZÁVEIS) ----------
        void UpdateBossRework(float dt)
        {
            UpdateHeroReworkStatus(dt);
            UpdateHookProjectiles(dt);
            UpdateWitchPuddles(dt);
            UpdateToadFloodZones(dt);
            UpdateGoblinThrowers(dt);
            UpdateScorpionBurrows(dt);
            UpdatePharaohStorm(dt);
            UpdateYetiSnowballs(dt);
            UpdateIceBlizzard(dt);
            UpdateEntHealingRoots(dt);
            UpdateSentinelHeat(dt);
            UpdateBossThrownWeapons(dt);
            UpdateCartographerRework(dt);
            UpdateBossReworkVfx(dt);

            // 1.1 Rei Esqueleto: canalização de ressurreição de ossos
            if (skeletonSummoner != null)
            {
                if (skeletonSummoner.hp <= 0 || !skeletonSummoner.body)
                {
                    skeletonSummoner = null; skeletonConjureTimer = 0f;
                }
                else
                {
                    skeletonConjureTimer -= dt;
                    skeletonSummoner.windup = Mathf.Max(skeletonSummoner.windup, 0.25f);
                    if (Mathf.FloorToInt(time * 4f) != Mathf.FloorToInt((time - dt) * 4f))
                    {
                        VfxRadialSparks(skeletonSummoner.body.position + Vector3.up * 1.4f, Ink("99FF66"), Ink("3B7A28"), 8);
                        foreach (var bp in skeletonBonePiles)
                            VfxRadialSparks(bp.pos + Vector3.up * 0.3f, Ink("99FF66"), Ink("2E5C1E"), 4);
                    }
                    if (skeletonConjureTimer <= 0f)
                    {
                        int activeHelpers = foes.Count(f => !f.boss && f.hp > 0);
                        int revived = 0;
                        for (int i = skeletonBonePiles.Count - 1; i >= 0; i--)
                        {
                            if (activeHelpers + revived >= 12) break;
                            var bp = skeletonBonePiles[i];
                            Spawn(bp.kind, bp.pos, boss: false);
                            VfxBonePileReviveBurst(bp.pos);
                            if (bp.go) Destroy(bp.go);
                            skeletonBonePiles.RemoveAt(i);
                            revived++;
                        }
                        if (revived > 0) Say($"Os ossos se erguem! ({revived} esqueletos revividos)", 2.0f);
                        skeletonSummoner = null;
                        skeletonConjureCooldown = 8.5f;
                    }
                }
            }
            else if (skeletonConjureCooldown > 0f) skeletonConjureCooldown -= dt;
            if (skeletonFreshSummonCooldown > 0f) skeletonFreshSummonCooldown -= dt;

            // Skills reutilizáveis por chefe / mini-chefe ativo
            foreach (var foe in foes.ToArray())
            {
                if (foe == null || foe.hp <= 0 || !foe.body) continue;
                if (!foe.boss && !IsMiniBoss(foe)) continue;
                if (IsEnemyUntargetableOrBurrowed(foe)) continue;

                string id = foe.data.id;
                float hpRatio = foe.max > 0f ? foe.hp / foe.max : 1f;
                var sk = GetSkillState(foe);
                Vector3 p = foe.body.position;
                Vector3 toHero = hero ? Flat(hero.position - p) : Vector3.forward;
                float dist = toHero.magnitude;
                Vector3 axis = dist > 0.01f ? toHero / dist : Vector3.forward;
                float baseDmg = foe.data.dmg * book.dmg * DamageScale * EnemyPassiveDamageMult(foe);

                // --- 1.0 CARCEREIRO: Gancho linear rápido (0.45s aviso -> projétil muito rápido) ---
                if (id == "carcereiro")
                {
                    if (sk.hookTelegraph > 0f)
                    {
                        sk.hookTelegraph -= dt;
                        foe.windup = Mathf.Max(foe.windup, 0.15f);
                        if (sk.hookTelegraph <= 0f)
                        {
                            FireCarcereiroHook(foe, p, sk.hookAim, baseDmg * 0.85f);
                            sk.hookCd = 5.6f;
                        }
                    }
                    else
                    {
                        sk.hookCd -= dt;
                        if (sk.hookCd <= 0f && dist >= 3.0f && dist <= 11.5f && foe.stun <= 0f && !ConstructionBlocks(p, hero.position))
                        {
                            sk.hookTelegraph = 0.45f;
                            sk.hookAim = axis;
                            if (foe.model) FlashModel(foe.model, new Color(3.0f, 1.8f, 0.4f), 0.42f);
                            Schedule(p, axis, 0.65f, 10.5f, 0.44f, 0f, false, true, StrikeStyle.Fire); // aviso visual da linha do gancho
                            VfxBossHookTelegraph(foe, p, axis);
                            Sfx("monster_attack_warning", 0.9f, 1.15f, 1.25f);
                        }
                    }
                }

                // --- 1.1 REI ESQUELETO: Invocação periódica de reforços + Fase 2+ conjura todas as Pilhas de Ossos ---
                if (id == "rei" && skeletonSummoner == null)
                {
                    if (foe.phase >= 2 && skeletonConjureCooldown <= 0f && skeletonBonePiles.Count > 0)
                    {
                        skeletonSummoner = foe;
                        skeletonConjureTimer = 2.6f;
                        PlayLote1("king_summon", 0.98f, 0.75f, 0.79f);
                        Say("Rei Esqueleto conjura os ossos caídos!", 2.4f);
                        if (foe.model) FlashModel(foe.model, new Color(0.6f, 2.8f, 0.6f), 0.6f);
                    }
                    else if (skeletonFreshSummonCooldown <= 0f && foe.stun <= 0f)
                    {
                        int activeHelpers = foes.Count(f => !f.boss && f.hp > 0);
                        if (activeHelpers < 4)
                        {
                            int toSpawn = foe.phase >= 3 ? 4 : 3;
                            for (int s = 0; s < toSpawn; s++)
                            {
                                string kind = (s == toSpawn - 1 && foe.phase >= 2) ? "mago" : (s == 0 ? "guerreiro" : "minion");
                                Vector3 spot = SpawnSpot(fighting);
                                Spawn(kind, spot, boss: false);
                                if (foes.Count > 0) foes[^1].summoned = true;
                                VfxBonePileReviveBurst(spot);
                            }
                            PlayLote1("king_summon", 0.98f, 0.75f, 0.79f);
                            PlayBossSpecialClip(foe, "Boss_Summon", 1.15f);
                            Say("O Rei Esqueleto convoca sua guarda!", 2.2f);
                            if (foe.model) FlashModel(foe.model, new Color(0.5f, 2.4f, 0.6f), 0.45f);
                            skeletonFreshSummonCooldown = foe.phase >= 3 ? 10.5f : 12.5f;
                        }
                    }
                }

                // --- 3.0 GOLEM DE PEDRA: Follow-up horizontal de grande alcance (< 50% HP) ---
                if (selectedBook == 2 && id == "golem" && sk.followUpTimer > 0f)
                {
                    sk.followUpTimer -= dt;
                    if (sk.followUpTimer <= 0f)
                    {
                        Vector3 perp = Vector3.Cross(Vector3.up, sk.followUpAxis).normalized;
                        Vector3 start = p + sk.followUpAxis * 1.45f - perp * 3.2f;
                        Schedule(start, perp, 1.65f, 6.4f, 0.42f, baseDmg * 1.15f, false, true, StrikeStyle.Shockwave);
                        OnEnemyStrikeScheduled(strikes[^1], foe, "golem_horizontal_followup", true);
                        if (foe.model) FlashModel(foe.model, new Color(2.6f, 1.4f, 0.35f), 0.25f);
                    }
                }

                // --- 4.0 ESCORPIÃO REI: Mergulho na areia (reutilizável) ---
                if (selectedBook == 3 && id == "escorpiao")
                {
                    sk.burrowCd -= dt;
                    if (sk.burrowCd <= 0f && dist >= 2.8f && dist <= 12.5f && foe.stun <= 0f)
                    {
                        StartScorpionBurrow(foe, p, axis);
                        sk.burrowCd = 7.2f;
                    }
                }

                // --- 5.0 YETI ANCIÃO: Bola de neve acumulando velocidade (reutilizável) ---
                if (id == "yeti" && !yetiSnowballs.Any(y => y.foe == foe))
                {
                    sk.snowballCd -= dt;
                    if (sk.snowballCd <= 0f && dist >= 2.8f && dist <= 14f && foe.stun <= 0f)
                    {
                        StartYetiSnowball(foe, p, axis);
                        sk.snowballCd = 8.0f;
                    }
                }

                // --- 5.1 RAINHA GLACIAL: 3 espinhos (<= 66% HP) + Tempestade (<= 33% HP), reutilizáveis ---
                if (id == "rainha")
                {
                    if (hpRatio <= 0.66f)
                    {
                        if (sk.iceSpikesLeft > 0)
                        {
                            sk.iceSpikeNext -= dt;
                            if (sk.iceSpikeNext <= 0f)
                            {
                                sk.iceSpikesLeft--;
                                Vector3 spot = hero ? hero.position + Flat(heroMomentum) * 0.28f : p + axis * 3f;
                                Schedule(spot, Vector3.forward, 1.85f, 0f, 0.50f, baseDmg * 1.05f, false, false, StrikeStyle.Ice);
                                OnEnemyStrikeScheduled(strikes[^1], foe, "ice_queen_spike", true);
                                PlayBossSpecialClip(foe, "Boss_CastLine", 0.52f);
                                sk.iceSpikeNext = 0.58f;
                            }
                        }
                        else
                        {
                            sk.iceSpikeCd -= dt;
                            if (sk.iceSpikeCd <= 0f)
                            {
                                sk.iceSpikesLeft = 3;
                                sk.iceSpikeNext = 0.1f;
                                sk.iceSpikeCd = 8.5f;
                                Say("Espinhos de gelo surgindo!", 1.8f);
                            }
                        }
                    }
                    if (hpRatio <= 0.33f)
                    {
                        sk.blizzardCd -= dt;
                        if (sk.blizzardCd <= 0f && iceBlizzardTime <= 0f)
                        {
                            TriggerIceQueenBlizzard();
                            PlayBossSpecialClip(foe, "Boss_SkyCast", 1.45f);
                            sk.blizzardCd = 14.0f;
                        }
                    }
                }

                // --- 6.1 ENT ANCIÃO: Fase 2+ cria 3 raízes de cura conectadas (reutilizável) ---
                if (id == "ent_anciao" && foe.phase >= 2 && !entHealingRoots.Any(r => !r.dead && r.ent == foe))
                {
                    sk.entRootsCd -= dt;
                    if (sk.entRootsCd <= 0f)
                    {
                        SpawnEntHealingRoots(foe);
                        sk.entRootsCd = 19.0f;
                    }
                }
                // Enquanto raízes vivas existem, Ent fica sem atacar ("vulnerável", mas com dano reduzido)
                if (id == "ent_anciao" && entHealingRoots.Any(r => !r.dead && r.ent == foe))
                {
                    foe.rest = Mathf.Max(foe.rest, 0.45f);
                }

                // --- 7.1 FERREIRO INFERNAL: transições de arma (66% arremessa martelo, 33% arremessa espada) + combos ---
                if (id == "ferreiro")
                {
                    UpdateBlacksmithBoss(foe, p, axis, baseDmg, hpRatio, dt);
                }
            }
        }

        // ---------- IMPLEMENTAÇÕES ESPECÍFICAS ----------
        void FireCarcereiroHook(Opponent caster, Vector3 origin, Vector3 dir, float dmg)
        {
            var root = BuildCarcereiroHookVisual(origin, dir, out var chainLr);
            activeHooks.Add(new HookProjectile
            {
                caster = caster,
                go = root,
                chainBar = null,
                chainLine = chainLr,
                origin = origin + Vector3.up * 0.95f,
                pos = origin + Vector3.up * 0.95f,
                dir = dir.normalized,
                speed = 30f, // velocidade altíssima exigindo reflexo imediato!
                traveled = 0f,
                maxDist = 10.5f,
                damage = dmg
            });
            Sfx("hero_dodge", 0.95f, 1.35f, 1.45f);
        }

        void UpdateHookProjectiles(float dt)
        {
            for (int i = activeHooks.Count - 1; i >= 0; i--)
            {
                var h = activeHooks[i];
                float step = h.speed * dt;
                Vector3 next = h.pos + h.dir * step;
                h.traveled += step;
                h.pos = next;
                if (h.go)
                {
                    h.go.transform.position = h.pos;
                    if (h.chainLine)
                        UpdateCarcereiroHookLine(h.chainLine, h.origin, h.pos);
                    else if (h.chainBar)
                    {
                        Vector3 mid = (h.origin + h.pos) * 0.5f;
                        h.chainBar.position = mid;
                        h.chainBar.rotation = Quaternion.LookRotation(h.dir, Vector3.up);
                        h.chainBar.localScale = new Vector3(0.14f, 0.14f, Mathf.Max(0.2f, h.traveled));
                    }
                }
                bool blocked = ConstructionBlocks(h.origin, h.pos) || board.Height(h.pos.x, h.pos.z) < -50f;
                bool hitHero = hero && invincible <= 0f && Distance(h.pos, hero.position) < 1.15f;
                if (hitHero && h.caster != null && h.caster.hp > 0)
                {
                    Receive(h.damage * 0.45f, h.origin, h.caster);
                    heroHookPuller = h.caster;
                    heroHookPullTime = 0.24f;
                    if (h.go) Destroy(h.go);
                    activeHooks.RemoveAt(i);
                    continue;
                }
                if (blocked || h.traveled >= h.maxDist)
                {
                    if (h.go) Destroy(h.go);
                    activeHooks.RemoveAt(i);
                }
            }
        }

        void SpawnWitchPuddle(Vector3 pos)
        {
            if (witchPuddles.Count >= 6)
            {
                if (witchPuddles[0].go) Destroy(witchPuddles[0].go);
                witchPuddles.RemoveAt(0);
            }
            var go = BuildWitchPuddleVisual(pos, 2.15f);
            witchPuddles.Add(new WitchPuddle { go = go, pos = pos, radius = 2.15f, life = 14f, vfxClock = 0.4f });
        }

        void UpdateWitchPuddles(float dt)
        {
            witchHealHintClock -= dt;
            for (int i = witchPuddles.Count - 1; i >= 0; i--)
            {
                var wp = witchPuddles[i];
                wp.life -= dt;
                wp.vfxClock -= dt;
                if (wp.life <= 0f)
                {
                    if (wp.go) Destroy(wp.go);
                    witchPuddles.RemoveAt(i);
                    continue;
                }
                foreach (var f in foes)
                {
                    if (f.hp <= 0 || f.data.id != "bruxa" || !IsMiniBoss(f) || !f.body) continue;
                    if (Distance(f.body.position, wp.pos) <= wp.radius)
                    {
                        f.hp = Mathf.Min(f.max, f.hp + f.max * 0.048f * dt);
                        NotifyWitchHealingInPuddle(f, wp.pos);
                        if (wp.vfxClock <= 0f)
                        {
                            wp.vfxClock = 0.45f;
                            VfxRadialSparks(f.body.position + Vector3.up * 1.1f, Ink("55FF66"), Ink("1B7A28"), 6);
                            if (witchHealHintClock <= 0f) { witchHealHintClock = 5.5f; Say("A Bruxa está se curando na poça! Afaste-a!", 2.0f); }
                        }
                    }
                }
            }
        }

        void SpawnToadFloodZone(Vector3 pos)
        {
            if (toadFloodZones.Count >= 14)
            {
                if (toadFloodZones[0].go) Destroy(toadFloodZones[0].go);
                toadFloodZones.RemoveAt(0);
            }
            var go = BuildToadFloodVisual(pos, 2.0f);
            toadFloodZones.Add(new ToadFloodZone { go = go, pos = pos, radius = 2.0f, life = 10.5f });
        }

        void UpdateToadFloodZones(float dt)
        {
            bool heroInFlood = false;
            for (int i = toadFloodZones.Count - 1; i >= 0; i--)
            {
                var tz = toadFloodZones[i];
                tz.life -= dt;
                if (tz.life <= 0f)
                {
                    if (tz.go) Destroy(tz.go);
                    toadFloodZones.RemoveAt(i);
                    continue;
                }
                if (hero && Distance(hero.position, tz.pos) <= tz.radius) heroInFlood = true;
            }
            if (heroInFlood && fighting >= 0)
            {
                toadFloodExpose += dt;
                UpdateToadFloodExposeVisual(true, toadFloodExpose, dt);
                if (toadFloodExpose >= 2.0f)
                {
                    toadFloodExpose = 0f;
                    int activeSummons = foes.Count(f => f.summoned && f.hp > 0);
                    if (activeSummons < 5)
                    {
                        string kind = UnityEngine.Random.value < 0.55f ? "lodo" : "sapo";
                        Vector3 sp = SpawnSpot(fighting);
                        Spawn(kind, sp, boss: false);
                        if (foes.Count > 0) foes[^1].summoned = true;
                        VfxSpecialBurst(sp + Vector3.up * 0.4f, Ink("44CC88"), Ink("1B5E42"), 1.6f);
                        VfxWaterSplash(sp, big: true);
                        Say("Pisar no alagamento atraiu um monstro do pântano!", 1.8f);
                    }
                }
            }
            else
            {
                toadFloodExpose = Mathf.Max(0f, toadFloodExpose - dt * 0.8f);
                UpdateToadFloodExposeVisual(false, toadFloodExpose, dt);
            }
        }

        void UpdateGoblinThrowers(float dt)
        {
            for (int i = goblinThrowers.Count - 1; i >= 0; i--)
            {
                var g = goblinThrowers[i];
                if (g.foe == null || g.foe.hp <= 0 || !g.foe.body) { goblinThrowers.RemoveAt(i); continue; }
                g.repathClock -= dt;
                g.throwCd -= dt;
                if (g.repathClock <= 0f && fighting >= 0)
                {
                    g.repathClock = 3.2f;
                    g.flankTarget = SpawnSpot(fighting);
                }
                Vector3 toFlank = Flat(g.flankTarget - g.foe.body.position);
                if (toFlank.magnitude > 1.2f && g.foe.stun <= 0f)
                    g.foe.body.position = Move(g.foe.body.position, toFlank.normalized * (3.6f * dt));

                if (g.throwCd <= 0f && hero && g.foe.stun <= 0f)
                {
                    g.throwCd = g.isBarrel ? 4.4f : 3.1f;
                    Vector3 aim = hero.position + Flat(heroMomentum) * 0.3f;
                    float dmg = g.foe.data.dmg * book.dmg * DamageScale * (g.isBarrel ? 1.35f : 0.9f);
                    Schedule(aim, Vector3.forward, g.isBarrel ? 2.2f : 1.45f, 0f, 0.92f, dmg, false, false, g.isBarrel ? StrikeStyle.Fire : StrikeStyle.Rock);
                    OnEnemyStrikeScheduled(strikes[^1], g.foe, g.isBarrel ? "goblin_barrel" : "goblin_rock", g.isBarrel);
                    g.flankTarget = fighting >= 0 ? SpawnSpot(fighting) : g.flankTarget;
                }
            }
        }

        void StartScorpionBurrow(Opponent foe, Vector3 p, Vector3 axis)
        {
            if (foe.model) foe.model.gameObject.SetActive(false);
            var col = BuildScorpionBurrowVisual(p);
            VfxRadialSparks(p + Vector3.up * 0.5f, Ink("E8C57B"), Ink("9C7338"), 12);
            Say("O Escorpião mergulhou na areia! Faça-o bater na parede!", 2.0f);
            scorpionBurrows.Add(new ScorpionBurrow { foe = foe, columnGo = col, pos = p, dir = axis, timer = 2.7f, speed = 8.4f });
        }

        void UpdateScorpionBurrows(float dt)
        {
            for (int i = scorpionBurrows.Count - 1; i >= 0; i--)
            {
                var b = scorpionBurrows[i];
                if (b.foe == null || b.foe.hp <= 0 || !b.foe.body)
                {
                    if (b.columnGo) Destroy(b.columnGo);
                    scorpionBurrows.RemoveAt(i);
                    continue;
                }
                b.timer -= dt;
                if (hero)
                {
                    Vector3 desired = Flat(hero.position - b.pos).normalized;
                    b.dir = Vector3.Slerp(b.dir, desired, dt * 2.2f).normalized;
                }
                Vector3 next = Move(b.pos, b.dir * (b.speed * dt));
                bool hitWall = Flat(next - b.pos).magnitude < (b.speed * dt * 0.35f);
                b.pos = next;
                b.foe.body.position = b.pos;
                if (b.columnGo) UpdateScorpionBurrowVisual(b.columnGo, b.pos, b.dir, dt);

                bool hitHero = hero && Distance(b.pos, hero.position) < 1.45f;
                if (hitHero)
                {
                    if (b.foe.model) b.foe.model.gameObject.SetActive(true);
                    float dmg = b.foe.data.dmg * book.dmg * DamageScale * 1.4f;
                    Receive(dmg, b.pos, b.foe);
                    ApplyHeroPoison(3.5f);
                    VfxSpecialBurst(b.pos + Vector3.up * 0.8f, Ink("99EE33"), Ink("447711"), 2.2f);
                    if (b.columnGo) Destroy(b.columnGo);
                    scorpionBurrows.RemoveAt(i);
                }
                else if (hitWall)
                {
                    if (b.foe.model) b.foe.model.gameObject.SetActive(true);
                    ApplyFoeStun(b.foe, 1.5f);
                    b.foe.broken = Mathf.Max(b.foe.broken, 2.0f);
                    VfxSpecialBurst(b.pos + Vector3.up * 0.9f, Ink("FFD84A"), Ink("CC8822"), 2.4f);
                    Say("Escorpião bateu na parede! Atordoado por 1,5s!", 1.8f);
                    if (b.columnGo) Destroy(b.columnGo);
                    scorpionBurrows.RemoveAt(i);
                }
                else if (b.timer <= 0f)
                {
                    if (b.foe.model) b.foe.model.gameObject.SetActive(true);
                    if (b.columnGo) Destroy(b.columnGo);
                    scorpionBurrows.RemoveAt(i);
                }
            }
        }

        void StartPharaohSandstorm(Opponent pharaoh)
        {
            pharaohChanneler = pharaoh;
            pharaohStormTime = 3.0f;
            pullCenter = pharaoh.body.position;
            pullTime = 0f; // substituído pela lógica com pilares em UpdatePharaohStorm
            Say("Tempestade de Areia! Abrigue-se atrás de um pilar!", 2.4f);
            // Cada conjuração desgasta 1 ponto de resistência do pilar mais próximo
            var nearest = pharaohPillars.Where(p => !p.broken).OrderBy(p => Distance(p.pos, pharaoh.body.position)).FirstOrDefault();
            if (nearest != null) DamagePharaohPillar(nearest, 1);
        }

        void UpdatePharaohStorm(float dt)
        {
            if (pharaohStormTime <= 0f) return;
            if (pharaohChanneler == null || pharaohChanneler.hp <= 0 || !pharaohChanneler.body)
            {
                pharaohStormTime = 0f; pharaohChanneler = null; return;
            }
            pharaohStormTime -= dt;
            if (!hero) return;

            Vector3 toBoss = Flat(pharaohChanneler.body.position - hero.position);
            float d = toBoss.magnitude;
            if (d > 1.2f)
            {
                Vector3 dir = toBoss / d;
                bool sheltered = false;
                foreach (var pil in pharaohPillars)
                {
                    if (pil.broken) continue;
                    Vector3 toPil = Flat(pil.pos - hero.position);
                    float proj = Vector3.Dot(toPil, dir);
                    if (proj > 0.2f && proj < d)
                    {
                        float perp = (toPil - dir * proj).magnitude;
                        if (perp < 1.35f) { sheltered = true; break; }
                    }
                }
                // Pilar atenua 70% do puxão, mas não garante imunidade absoluta!
                float pullSpeed = sheltered ? 1.55f : 5.2f;
                hero.position = Move(hero.position, dir * (pullSpeed * dt));
            }
            if (Mathf.FloorToInt(time * 6f) != Mathf.FloorToInt((time - dt) * 6f))
                VfxRadialSparks(pharaohChanneler.body.position + Vector3.up * 1.2f, Ink("E8C57B"), Ink("B8873D"), 8);
            if (pharaohStormTime <= 0f) pharaohChanneler = null;
        }

        void DamagePharaohPillarsInStrike(Strike s, int dmg)
        {
            foreach (var pil in pharaohPillars)
                if (!pil.broken && Hits(s, pil.pos))
                    DamagePharaohPillar(pil, dmg);
        }

        void DamagePharaohPillar(PharaohPillar pil, int dmg)
        {
            if (pil.broken) return;
            pil.hp -= dmg;
            VfxRadialSparks(pil.pos + Vector3.up * 1.5f, Ink("E2C282"), Ink("8C6B3A"), 14);
            shake = Mathf.Max(shake, 0.18f);
            if (pil.hp <= 0)
            {
                pil.broken = true;
                if (pil.go) Destroy(pil.go);
                UpdatePharaohPillarDamageVisual(pil);
                Say("Um pilar da arena desabou!", 1.8f);
            }
            else if (pil.go)
            {
                UpdatePharaohPillarDamageVisual(pil);
            }
        }

        void StartYetiSnowball(Opponent foe, Vector3 p, Vector3 axis)
        {
            var ball = BuildYetiSnowballVisual(p, 1.55f);
            Say("Yeti rola em Bola de Neve! Leve-o contra uma parede!", 2.2f);
            yetiSnowballs.Add(new YetiSnowball { foe = foe, ballGo = ball, pos = p, dir = axis, timer = 4.5f, speed = 5.4f, size = 1.55f });
        }

        void UpdateYetiSnowballs(float dt)
        {
            for (int i = yetiSnowballs.Count - 1; i >= 0; i--)
            {
                var sb = yetiSnowballs[i];
                if (sb.foe == null || sb.foe.hp <= 0 || !sb.foe.body)
                {
                    if (sb.ballGo) Destroy(sb.ballGo);
                    yetiSnowballs.RemoveAt(i);
                    continue;
                }
                sb.timer -= dt;
                sb.speed = Mathf.Min(11.8f, sb.speed + 1.65f * dt);
                sb.size = Mathf.Min(2.9f, sb.size + 0.34f * dt);
                sb.foe.rest = Mathf.Max(sb.foe.rest, 0.25f);
                if (hero)
                {
                    Vector3 want = Flat(hero.position - sb.pos).normalized;
                    sb.dir = Vector3.Slerp(sb.dir, want, dt * 1.85f).normalized;
                }
                Vector3 next = Move(sb.pos, sb.dir * (sb.speed * dt));
                bool hitWall = Flat(next - sb.pos).magnitude < (sb.speed * dt * 0.35f);
                sb.pos = next;
                sb.foe.body.position = sb.pos;
                if (sb.ballGo) UpdateYetiSnowballVisual(sb, dt);

                bool hitHero = hero && Distance(sb.pos, hero.position) < (sb.size * 0.55f + 0.55f);
                if (hitHero)
                {
                    float dmg = sb.foe.data.dmg * book.dmg * DamageScale * (1.15f + (sb.speed - 5.4f) * 0.08f);
                    Receive(dmg, sb.pos, sb.foe);
                    ApplyHeroChill(3.2f);
                    ApplyHeroKnockUp(1.0f, sb.dir, 6.2f);
                    VfxSpecialBurst(sb.pos + Vector3.up * 0.9f, Ink("D9F2FF"), Ink("66B8FF"), 2.8f);
                    if (sb.ballGo) Destroy(sb.ballGo);
                    yetiSnowballs.RemoveAt(i);
                }
                else if (hitWall)
                {
                    ApplyFoeStun(sb.foe, 1.4f);
                    sb.foe.broken = Mathf.Max(sb.foe.broken, 2.0f);
                    VfxSpecialBurst(sb.pos + Vector3.up * 1.0f, Ink("E6F4FF"), Ink("88CCFF"), 2.8f);
                    Say("Bola de neve desfeita na parede!", 1.8f);
                    if (sb.ballGo) Destroy(sb.ballGo);
                    yetiSnowballs.RemoveAt(i);
                }
                else if (sb.timer <= 0f)
                {
                    if (sb.ballGo) Destroy(sb.ballGo);
                    yetiSnowballs.RemoveAt(i);
                }
            }
        }

        void ExtinguishBrazier(IceQueenBrazier b)
        {
            if (!b.lit) return;
            b.lit = false;
            if (b.flameGo) b.flameGo.SetActive(false);
            if (b.flameLight) b.flameLight.enabled = false;
            VfxExtinguishBrazierVisual(b);
        }

        void ApplyIceQueenFrostMark(Opponent queen)
        {
            heroFrostMarks++;
            heroFrostMarkTimer = 10.0f;
            if (heroFrostMarks < 3)
            {
                Say($"Marca de Gelo ({heroFrostMarks}/3) — derreta no braseiro!", 1.6f);
                return;
            }
            heroFrostMarks = 0;
            heroFrostMarkTimer = 0f;
            ApplyHeroStun(1.35f, "Congelado! A Rainha prepara o 4º golpe!");
            ApplyHeroChill(3.5f);
            VfxHeroFreezePrison();
            float heavyDmg = queen.data.dmg * book.dmg * DamageScale * 1.60f;
            Schedule(hero.position, Vector3.forward, 2.45f, 0f, 0.72f, heavyDmg, false, false, StrikeStyle.Ice);
            OnEnemyStrikeScheduled(strikes[^1], queen, "frost_shatter_4th", true);
            PlayBossSpecialClip(queen, "Boss_Nova", 0.85f);
        }

        void TriggerIceQueenBlizzard()
        {
            iceBlizzardTime = 4.6f;
            Say("Tempestade Glacial! Os braseiros se apagam!", 2.5f);
            foreach (var b in iceQueenBraziers) ExtinguishBrazier(b);
            shake = Mathf.Max(shake, 0.28f);
        }

        void UpdateIceBlizzard(float dt)
        {
            if (iceBlizzardTime <= 0f) return;
            iceBlizzardTime -= dt;
            iceBlizzardVfxClock -= dt;
            if (hero) ApplyHeroChill(1.2f);
            if (iceBlizzardVfxClock <= 0f && hero)
            {
                iceBlizzardVfxClock = 0.28f;
                VfxRadialSparks(hero.position + Vector3.up * 1.8f, Ink("D9F4FF"), Ink("77BBEE"), 10);
            }
        }

        void SpawnEntHealingRoots(Opponent ent)
        {
            if (!ent.body || fighting < 0) return;
            Say("3 Raízes de Cura ligadas ao Ent! Destrua todas rápido!", 2.6f);
            Vector3 center = ent.body.position;
            float rootHp = Mathf.Max(55f, EffDamage() * 2.6f);
            for (int i = 0; i < 3; i++)
            {
                float ang = (i * 120f + 25f) * Mathf.Deg2Rad;
                Vector3 raw = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 5.2f;
                Vector3 pos = board.Height(raw.x, raw.z) > -50f ? raw : SpawnSpot(fighting);
                pos.y = board.Height(pos.x, pos.z);

                var go = BuildEntHealingRootVisual(pos, center, i, out var beamCore, out var beamAura);

                entHealingRoots.Add(new EntHealingRoot
                {
                    ent = ent,
                    go = go,
                    tether = null,
                    beamCore = beamCore,
                    beamAura = beamAura,
                    pos = pos,
                    hp = rootHp,
                    maxHp = rootHp,
                    life = 7.5f,
                    maxLife = 7.5f,
                    healFraction = 0.07f, // 7% base (+3% por cada outra raiz destruída!)
                    healedSoFar = 0f,
                    dead = false
                });
            }
        }

        void UpdateEntHealingRoots(float dt)
        {
            for (int i = entHealingRoots.Count - 1; i >= 0; i--)
            {
                var r = entHealingRoots[i];
                if (r.dead || r.ent == null || r.ent.hp <= 0 || !r.ent.body)
                {
                    if (r.go) Destroy(r.go);
                    entHealingRoots.RemoveAt(i);
                    continue;
                }
                r.life -= dt;
                float rate = (r.ent.max * r.healFraction) / r.maxLife;
                r.ent.hp = Mathf.Min(r.ent.max, r.ent.hp + rate * dt);
                UpdateEntRootVisual(r, dt);
                if (r.life <= 0f)
                {
                    if (r.go) Destroy(r.go);
                    entHealingRoots.RemoveAt(i);
                }
            }
        }

        void AddSentinelHeat(Opponent foe, float delta)
        {
            if (!sentinelHeats.TryGetValue(foe, out var st))
            {
                st = new SentinelHeatState();
                sentinelHeats[foe] = st;
            }
            if (st.incandescentTimer > 0f) return;
            st.heat = Mathf.Min(100f, st.heat + delta);
            UpdateSentinelHeatVisual(foe, st.heat, st.incandescentTimer, 0f);
            if (st.heat >= 100f)
            {
                st.incandescentTimer = 8.0f;
                st.trailClock = 0.25f;
                Say("Sentinela Incandescente! Mais rápido, deixa fogo e recebe +50% de dano!", 2.4f);
                if (foe.model) FlashModel(foe.model, new Color(3.2f, 1.1f, 0.2f), 0.5f);
                VfxSpecialBurst(foe.body.position + Vector3.up * 1.0f, Ink("FFAA22"), Ink("FF2A00"), 2.8f);
                UpdateSentinelHeatVisual(foe, st.heat, st.incandescentTimer, 0f);
            }
        }

        void UpdateSentinelHeat(float dt)
        {
            foreach (var kv in sentinelHeats.ToArray())
            {
                var foe = kv.Key;
                var st = kv.Value;
                if (foe == null || foe.hp <= 0 || !foe.body) { CleanupSentinelVfx(foe); sentinelHeats.Remove(foe); continue; }
                if (st.incandescentTimer > 0f)
                {
                    st.incandescentTimer -= dt;
                    st.trailClock -= dt;
                    if (st.trailClock <= 0f)
                    {
                        st.trailClock = 0.42f;
                        FirePatch(foe.body.position, foe.data.dmg * book.dmg * DamageScale * 0.45f);
                        VfxSentinelFireTrailRich(foe.body.position);
                        VfxRadialSparks(foe.body.position + Vector3.up * 0.9f, Ink("FFAA22"), Ink("FF3300"), 5);
                    }
                    if (st.incandescentTimer <= 0f)
                    {
                        st.heat = 0f;
                    }
                }
                else if (st.heat > 0f)
                {
                    st.heat = Mathf.Max(0f, st.heat - 3.5f * dt);
                }
                UpdateSentinelHeatVisual(foe, st.heat, st.incandescentTimer, dt);
            }
        }

        BlacksmithState GetBlacksmithState(Opponent foe)
        {
            if (!blacksmithStates.TryGetValue(foe, out var st))
            {
                st = new BlacksmithState { weaponStage = 1, chainBindCd = 3.8f };
                blacksmithStates[foe] = st;
            }
            return st;
        }

        void UpdateBlacksmithBoss(Opponent foe, Vector3 p, Vector3 axis, float baseDmg, float hpRatio, float dt)
        {
            var st = GetBlacksmithState(foe);

            // Transição 66%: arremessa o Martelo e saca a Espada em Chamas
            if (!st.threwHammer && hpRatio <= 0.66f)
            {
                st.threwHammer = true;
                st.weaponStage = 2;
                st.hammerPreparing = false;
                LaunchBossWeapon(foe, p, axis, baseDmg * 1.35f, isSword: false);
                PlayBossSpecialClip(foe, "Boss_WeaponThrow", 0.95f);
                Say("Ferreiro arremessa o Martelo e saca a Espada em Chamas!", 2.4f);
            }
            // Transição 33%: arremessa a Espada e puxa as Correntes Infernais
            if (!st.threwSword && hpRatio <= 0.33f)
            {
                st.threwSword = true;
                st.weaponStage = 3;
                st.swordComboLeft = 0;
                LaunchBossWeapon(foe, p, axis, baseDmg * 1.40f, isSword: true);
                PlayBossSpecialClip(foe, "Boss_WeaponThrow", 0.95f);
                Say("Ferreiro arremessa a Espada e puxa as Correntes Infernais!", 2.4f);
            }

            // Fase 1: Preparo Souls-like do Martelo -> golpe ultra-rápido com onda de choque ampla
            UpdateBlacksmithHammerPrepVisual(foe, st.hammerPreparing, st.hammerPrepTimer, dt);
            if (st.hammerPreparing)
            {
                st.hammerPrepTimer -= dt;
                foe.windup = Mathf.Max(foe.windup, 0.15f);
                if (st.hammerPrepTimer <= 0f)
                {
                    st.hammerPreparing = false;
                    UpdateBlacksmithHammerPrepVisual(foe, false, 0f, dt);
                    Vector3 dir = hero ? Flat(hero.position - p).normalized : st.hammerPrepAim;
                    Schedule(p + dir * 1.2f, dir, 6.2f, 0f, 0.22f, baseDmg * 1.35f, false, false, StrikeStyle.Shockwave);
                    OnEnemyStrikeScheduled(strikes[^1], foe, "blacksmith_hammer_shockwave", true);
                    PlayBossSpecialClip(foe, "Boss_HammerSlam", 0.95f);
                    VfxBlacksmithHammerShockwave(p, dir);
                    VfxSpecialBurst(p + dir * 1.4f + Vector3.up * 0.4f, Ink("FFAA22"), Ink("FF3300"), 3.2f);
                    shake = Mathf.Max(shake, 0.32f);
                }
            }

            // Fase 2: Combo rápido de 3 golpes de Espada em Chamas (estilo do jogador)
            if (st.swordComboLeft > 0)
            {
                st.swordComboTimer -= dt;
                if (st.swordComboTimer <= 0f)
                {
                    st.swordComboLeft--;
                    bool finisher = st.swordComboLeft == 0;
                    Vector3 dir = hero ? Flat(hero.position - p).normalized : axis;
                    foe.body.position = Move(p, dir * 1.15f);
                    Schedule(foe.body.position + dir * 1.1f, dir, finisher ? 3.2f : 2.35f, 0f, finisher ? 0.34f : 0.24f, baseDmg * (finisher ? 1.25f : 0.85f), false, false, StrikeStyle.Fire);
                    OnEnemyStrikeScheduled(strikes[^1], foe, "blacksmith_sword_combo", finisher);
                    PlayBossSpecialClip(foe, finisher ? "Boss_SwordFinisher" : (st.swordComboLeft == 2 ? "Boss_SwordSlash1" : "Boss_SwordSlash2"), finisher ? 0.85f : 0.38f);
                    VfxBlacksmithSwordSlash(foe.body.position, dir, st.swordComboLeft, finisher);
                    st.swordComboTimer = 0.34f;
                }
            }

            // Fase 3: Skill reutilizável das Correntes que prendem o herói + frenesi dos monstros
            if (st.weaponStage >= 3)
            {
                st.chainBindCd -= dt;
                if (st.chainBindCd <= 0f && hero && Distance(p, hero.position) <= 11.5f)
                {
                    st.chainBindCd = 9.5f;
                    Schedule(p, axis, 1.35f, 11.2f, 0.56f, baseDmg * 0.95f, false, true, StrikeStyle.Fire);
                    OnEnemyStrikeScheduled(strikes[^1], foe, "blacksmith_chain_bind", true);
                    PlayBossSpecialClip(foe, "Boss_ChainWhip", 0.95f);
                    VfxBlacksmithChainLine(p, axis, 11.2f, isBind: true);
                    Say("Correntes Infernais! Desvie para não ficar preso!", 1.8f);
                }
            }
        }

        void ExecuteBlacksmithAttack(Opponent foe, Vector3 p, Vector3 axis, float dmg)
        {
            var st = GetBlacksmithState(foe);
            if (st.weaponStage == 1)
            {
                // Prepara o martelo por 0.82s (estilo Souls) e desce num estalo com onda de choque!
                st.hammerPreparing = true;
                st.hammerPrepTimer = 0.82f;
                st.hammerPrepAim = axis;
                if (foe.model) FlashModel(foe.model, new Color(3.0f, 1.4f, 0.25f), 0.78f);
                Sfx("monster_attack_warning", 0.9f, 0.72f, 0.80f);
            }
            else if (st.weaponStage == 2)
            {
                // Combo rápido de 3 hits com espada em chamas
                st.swordComboLeft = 3;
                st.swordComboTimer = 0.05f;
            }
            else
            {
                // Fase 3: chicotada de correntes à distância
                Schedule(p, axis, 1.45f, 11.0f, 0.48f, dmg * 1.05f, false, true, StrikeStyle.Fire);
                OnEnemyStrikeScheduled(strikes[^1], foe, "blacksmith_chain_whip", true);
                PlayBossSpecialClip(foe, "Boss_ChainWhip", 0.92f);
                VfxBlacksmithChainLine(p, axis, 11.0f, isBind: false);
            }
        }

        void LaunchBossWeapon(Opponent caster, Vector3 p, Vector3 axis, float dmg, bool isSword)
        {
            var go = BuildBossThrownWeaponVisual(p + Vector3.up * 1.1f, isSword);
            bossThrownWeapons.Add(new BossThrownWeapon
            {
                caster = caster,
                go = go,
                pos = p + Vector3.up * 1.1f,
                dir = axis.normalized,
                speed = 19.5f,
                life = 1.4f,
                damage = dmg,
                isSword = isSword
            });
            Sfx("hero_charge", 0.95f, 0.9f, 1.05f);
        }

        void UpdateBossThrownWeapons(float dt)
        {
            for (int i = bossThrownWeapons.Count - 1; i >= 0; i--)
            {
                var w = bossThrownWeapons[i];
                w.life -= dt;
                w.pos += w.dir * (w.speed * dt);
                if (w.go)
                {
                    w.go.transform.position = w.pos;
                    w.go.transform.Rotate(0f, 720f * dt, 0f, Space.World);
                }
                bool hitHero = hero && invincible <= 0f && Distance(w.pos, hero.position) < 1.25f;
                if (hitHero)
                {
                    Receive(w.damage, w.pos, w.caster);
                    VfxSpecialBurst(w.pos, Ink("FF9922"), Ink("CC2200"), 2.2f);
                    if (w.go) Destroy(w.go);
                    bossThrownWeapons.RemoveAt(i);
                    continue;
                }
                if (w.life <= 0f || board.Height(w.pos.x, w.pos.z) < -50f)
                {
                    if (w.go) Destroy(w.go);
                    bossThrownWeapons.RemoveAt(i);
                }
            }
        }
    }
}
