using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    /// <summary>
    /// Sobreposição procedural leve em LateUpdate para os 8 chefes principais:
    /// - Flinch direcional aditivo por massa (sem interromper ataques nem alterar balanço);
    /// - Rastreamento sutil de cabeça/tronco para o herói (travado durante o golpe ativo);
    /// - Escalada postural nas Fases 2 e 3 + inclinação natural em curvas;
    /// - Rotação contínua da esfera armilar e astrolábio do Cartógrafo.
    /// </summary>
    [DefaultExecutionOrder(25)]
    public sealed class PocketBossPose : MonoBehaviour
    {
        public string bossId;
        public Transform rootBody;
        public float massFlinchScale = 0.85f;
        public bool isHoverBoss;

        Transform pelvis, spine, chest, head, armL, armR, throat, halo, orb, robeMid, robeHem;

        // Estado atualizado pelo PocketGame
        Transform targetHero;
        int phase = 1;
        int weaponStage = 1;
        float currentPace;
        bool lockGaze;
        bool dead;

        // Dinâmica suavizada
        float lookYaw;
        float bankRoll;
        float prevBodyYaw;
        bool hasPrevYaw;
        float hitTimer;
        Vector3 hitLocalDir;
        float hitStrength;
        float ambientClock;

        public void Bind(string id, Transform body, float flinchScale, bool hover)
        {
            bossId = id ?? "";
            rootBody = body;
            massFlinchScale = Mathf.Clamp(flinchScale, 0.35f, 1.25f);
            isHoverBoss = hover;
            dead = false;
            hasPrevYaw = false;

            var all = GetComponentsInChildren<Transform>(true);
            Transform FindAny(params string[] names)
            {
                for (int n = 0; n < names.Length; n++)
                {
                    for (int i = 0; i < all.Length; i++)
                        if (string.Equals(all[i].name, names[n], StringComparison.OrdinalIgnoreCase))
                            return all[i];
                }
                return null;
            }

            pelvis = FindAny("hips", "Body", "Pelvis");
            spine = FindAny("spine", "Spine");
            chest = FindAny("chest", "Chest", "Back");
            head = FindAny("head", "Head");
            armL = FindAny("upperarm.l", "Arm_L");
            armR = FindAny("upperarm.r", "Arm_R");
            throat = FindAny("Throat");
            halo = FindAny("Halo");
            orb = FindAny("Orb");
            robeMid = FindAny("Robe_Mid");
            robeHem = FindAny("Robe_Hem");
        }

        public void SetRuntimeState(Transform heroTr, int bossPhase, int smithStage, float pace, bool gazeLocked)
        {
            targetHero = heroTr;
            phase = Mathf.Clamp(bossPhase, 1, 3);
            weaponStage = Mathf.Clamp(smithStage, 1, 3);
            currentPace = pace;
            lockGaze = gazeLocked;
        }

        public void TriggerHit(Vector3 worldRecoilDir, bool crit)
        {
            if (dead) return;
            Vector3 local = rootBody ? rootBody.InverseTransformDirection(worldRecoilDir) : Vector3.back;
            local.y = 0f;
            if (local.sqrMagnitude < 0.001f) local = Vector3.back;
            hitLocalDir = local.normalized;
            hitTimer = crit ? 0.28f : 0.20f;
            hitStrength = (crit ? 1.40f : 0.92f) * massFlinchScale;
        }

        public void StopForDeath()
        {
            dead = true;
            hitTimer = 0f;
        }

        public bool HasActiveFlinch => hitTimer > 0.001f;

        void LateUpdate()
        {
            if (dead || !rootBody) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            ambientClock += dt;

            // 1. Inclinação suave em curvas (evita rotação de manequim em plataforma giratória)
            float curYaw = rootBody.eulerAngles.y;
            float yawRate = hasPrevYaw ? Mathf.DeltaAngle(prevBodyYaw, curYaw) / Mathf.Max(0.005f, dt) : 0f;
            prevBodyYaw = curYaw;
            hasPrevYaw = true;
            float wantBank = Mathf.Clamp(-yawRate * (isHoverBoss ? 0.055f : 0.032f), -12f, 12f);
            bankRoll = Mathf.Lerp(bankRoll, wantBank, 1f - Mathf.Exp(-8f * dt));

            // 2. Rastreamento sutil de olhar para o herói (travado durante golpe ativo)
            float wantLook = 0f;
            if (!lockGaze && targetHero)
            {
                Vector3 toHero = targetHero.position - rootBody.position;
                toHero.y = 0f;
                if (toHero.sqrMagnitude > 0.25f)
                {
                    float targetYaw = Mathf.Atan2(toHero.x, toHero.z) * Mathf.Rad2Deg;
                    float rel = Mathf.DeltaAngle(curYaw, targetYaw);
                    wantLook = Mathf.Clamp(rel, -32f, 32f);
                }
            }
            lookYaw = Mathf.Lerp(lookYaw, wantLook, 1f - Mathf.Exp(-7f * dt));

            // 3. Escalada de postura nas Fases 2 e 3 + estilos de arma do Ferreiro
            float phaseAggro = (phase - 1) * 4.5f;
            float stancePitch = phaseAggro;
            float stanceYaw = 0f;
            if (bossId == "ferreiro")
            {
                if (weaponStage == 2) { stancePitch += 7f; stanceYaw = -8f; }
                else if (weaponStage == 3) { stancePitch += 4f; stanceYaw = 6f; }
            }
            else if (isHoverBoss)
            {
                // Rainha Glacial e Cartógrafo ficam mais elevados/imponentes na Fase 2/3
                stancePitch *= 0.45f;
            }

            // 4. Flinch direcional aditivo (sem cancelar animações de ataque!)
            float flinchPitch = 0f, flinchRoll = 0f, flinchYaw = 0f;
            if (hitTimer > 0f)
            {
                hitTimer = Mathf.Max(0f, hitTimer - dt);
                float maxT = hitStrength > massFlinchScale * 1.1f ? 0.28f : 0.20f;
                float u = 1f - Mathf.Clamp01(hitTimer / maxT);
                float wave = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.35f) * hitStrength;
                // hitLocalDir aponta na direção do empurrão: recua na direção do golpe
                flinchPitch = -hitLocalDir.z * 16f * wave;
                flinchRoll = -hitLocalDir.x * 14f * wave;
                flinchYaw = hitLocalDir.x * 12f * wave;
            }

            // Aplica rotações aditivas na cadeia superior (em coordenadas locais seguras)
            if (spine)
                ApplyAdditive(spine, stancePitch * 0.45f + flinchPitch * 0.45f, stanceYaw * 0.4f + lookYaw * 0.14f + flinchYaw * 0.4f, bankRoll * 0.55f + flinchRoll * 0.45f);
            if (chest)
                ApplyAdditive(chest, stancePitch * 0.55f + flinchPitch * 0.65f, stanceYaw * 0.6f + lookYaw * 0.24f + flinchYaw * 0.6f, bankRoll * 0.45f + flinchRoll * 0.55f);
            if (head)
                ApplyAdditive(head, -stancePitch * 0.55f + flinchPitch * 0.9f, lookYaw * 0.58f + flinchYaw * 0.8f, -bankRoll * 0.35f + flinchRoll * 0.5f);

            // Detalhes específicos por anatomia
            if (bossId == "sapo_rei" && throat && hitTimer > 0f)
            {
                float wobble = 1f + Mathf.Sin(ambientClock * 42f) * 0.08f * Mathf.Clamp01(hitTimer * 5f);
                throat.localScale *= wobble;
            }
            else if (bossId == "cartografo")
            {
                float paceNorm = Mathf.Clamp01(currentPace / 3f);
                if (halo)
                    ApplyAdditive(halo, 0f, Mathf.Sin(ambientClock * (1.8f + phase * 0.5f)) * 7f, bankRoll * 1.1f);
                if (orb)
                    orb.localRotation *= Quaternion.Euler(0f, (ambientClock * (55f + phase * 28f)) % 360f * 0.02f, 0f);
                if (robeMid)
                    ApplyAdditive(robeMid, paceNorm * 6f, 0f, -bankRoll * 0.65f);
                if (robeHem)
                    ApplyAdditive(robeHem, paceNorm * 10f, 0f, -bankRoll * 1.15f);
            }
        }

        static void ApplyAdditive(Transform tr, float pitchX, float yawY, float rollZ)
        {
            if (!tr) return;
            if (Mathf.Abs(pitchX) + Mathf.Abs(yawY) + Mathf.Abs(rollZ) < 0.01f) return;
            tr.localRotation *= Quaternion.Euler(pitchX, yawY, rollZ);
        }
    }

    public sealed partial class PocketGame
    {
        struct BossAnimProfile
        {
            public string id;
            public string animPackResource; // null para cartografo (embutido em hi3d/cartografo.fbx)
            public float strideSpeed;       // velocidade (m/s) que corresponde a 1.0x em Boss_Move
            public float minMoveSpeed;
            public float maxMoveSpeed;
            public float flinchMassScale;
            public bool isHover;
            public float deathLife;
        }

        static readonly Dictionary<string, BossAnimProfile> BossAnimProfiles = new(StringComparer.OrdinalIgnoreCase)
        {
            ["rei"] = new BossAnimProfile
            {
                id = "rei",
                animPackResource = "Pocket/Models/boss_anims/boss_rei_anims",
                strideSpeed = 2.15f, minMoveSpeed = 0.62f, maxMoveSpeed = 1.60f,
                flinchMassScale = 0.95f, isHover = false, deathLife = 2.1f
            },
            ["sapo_rei"] = new BossAnimProfile
            {
                id = "sapo_rei",
                animPackResource = "Pocket/Models/boss_anims/boss_sapo_rei_anims",
                strideSpeed = 2.10f, minMoveSpeed = 0.65f, maxMoveSpeed = 1.65f,
                flinchMassScale = 0.78f, isHover = false, deathLife = 1.95f
            },
            ["golem_capataz"] = new BossAnimProfile
            {
                id = "golem_capataz",
                animPackResource = "Pocket/Models/boss_anims/boss_golem_capataz_anims",
                strideSpeed = 1.65f, minMoveSpeed = 0.55f, maxMoveSpeed = 1.45f,
                flinchMassScale = 0.55f, isHover = false, deathLife = 2.25f
            },
            ["farao"] = new BossAnimProfile
            {
                id = "farao",
                animPackResource = "Pocket/Models/boss_anims/boss_farao_anims",
                strideSpeed = 2.20f, minMoveSpeed = 0.65f, maxMoveSpeed = 1.75f,
                flinchMassScale = 0.90f, isHover = false, deathLife = 2.05f
            },
            ["rainha"] = new BossAnimProfile
            {
                id = "rainha",
                animPackResource = "Pocket/Models/boss_anims/boss_rainha_anims",
                strideSpeed = 2.25f, minMoveSpeed = 0.65f, maxMoveSpeed = 1.70f,
                flinchMassScale = 0.95f, isHover = true, deathLife = 2.05f
            },
            ["ent_anciao"] = new BossAnimProfile
            {
                id = "ent_anciao",
                animPackResource = "Pocket/Models/boss_anims/boss_ent_anciao_anims",
                strideSpeed = 1.50f, minMoveSpeed = 0.55f, maxMoveSpeed = 1.40f,
                flinchMassScale = 0.50f, isHover = false, deathLife = 2.40f
            },
            ["ferreiro"] = new BossAnimProfile
            {
                id = "ferreiro",
                animPackResource = "Pocket/Models/boss_anims/boss_ferreiro_anims",
                strideSpeed = 2.15f, minMoveSpeed = 0.65f, maxMoveSpeed = 1.75f,
                flinchMassScale = 0.72f, isHover = false, deathLife = 2.10f
            },
            ["cartografo"] = new BossAnimProfile
            {
                id = "cartografo",
                animPackResource = null, // Embutido diretamente em hi3d/cartografo.fbx (CartografoRig 14 ossos)
                strideSpeed = 2.35f, minMoveSpeed = 0.70f, maxMoveSpeed = 1.80f,
                flinchMassScale = 0.95f, isHover = true, deathLife = 2.20f
            },
        };

        static readonly Dictionary<string, Dictionary<string, AnimationClip>> bossAnimCache = new(StringComparer.OrdinalIgnoreCase);

        static Dictionary<string, AnimationClip> LoadBossAnimPack(string bossId)
        {
            if (string.IsNullOrEmpty(bossId)) return null;
            if (bossAnimCache.TryGetValue(bossId, out var cached)) return cached;
            var map = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            if (BossAnimProfiles.TryGetValue(bossId, out var prof) && !string.IsNullOrEmpty(prof.animPackResource))
            {
                var clips = Resources.LoadAll<AnimationClip>(prof.animPackResource);
                if (clips != null)
                {
                    foreach (var clip in clips)
                    {
                        if (!clip || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                        string key = NormalizeClipName(clip.name);
                        // Apenas clipes Boss_* para nunca contaminar clipes padrão (preserva invariante TestV19 no Sapo Rei!)
                        if (!key.StartsWith("Boss_", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!map.ContainsKey(key))
                        {
                            clip.legacy = true;
                            clip.wrapMode = ClipWrapMode(key);
                            map[key] = clip;
                        }
                    }
                }
            }
            return bossAnimCache[bossId] = map;
        }

        void SetupBossAnim(Opponent foe)
        {
            if (foe == null || !foe.boss || !foe.model || foe.data == null) return;
            string id = foe.data.id;
            if (!BossAnimProfiles.TryGetValue(id, out var prof)) return;

            var rig = RigOf(foe.model);
            if (rig != null && rig.anim != null)
            {
                var pack = LoadBossAnimPack(id);
                if (pack != null)
                {
                    foreach (var kv in pack)
                    {
                        if (rig.anim.GetClip(kv.Key) == null)
                            rig.anim.AddClip(kv.Value, kv.Key);
                    }
                }
                rig.keys.Clear();
            }

            // Conecta o controlador procedural aditivo (flinch direcional, olhar, fase e curva)
            var pose = foe.model.GetComponent<PocketBossPose>() ?? foe.model.gameObject.AddComponent<PocketBossPose>();
            pose.Bind(id, foe.body, prof.flinchMassScale, prof.isHover);
            foe.bossPose = pose;
        }

        static bool IsBossLoopClip(string key) =>
            key.Equals("Boss_Idle", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Boss_Move", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Boss_Summon", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Boss_Channel", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Boss_RootChannel", StringComparison.OrdinalIgnoreCase);

        static string MapBossMoveToClip(string bossId, string move, out float strikeNorm, out float recoveryTail)
        {
            strikeNorm = 0.52f;
            recoveryTail = 0.42f;
            switch (bossId)
            {
                case "rei":
                    if (move == "sweep") { strikeNorm = 0.57f; recoveryTail = 0.45f; return "Boss_Sweep"; }
                    if (move == "rush")  { strikeNorm = 0.58f; recoveryTail = 0.35f; return "Boss_Rush"; }
                    if (move == "nova")  { strikeNorm = 0.50f; recoveryTail = 0.50f; return "Boss_Summon"; }
                    strikeNorm = 0.58f; recoveryTail = 0.52f; return "Boss_Slam";

                case "sapo_rei":
                    if (move == "hop")                { strikeNorm = 0.70f; recoveryTail = 0.45f; return "Boss_Hop"; }
                    if (move is "tongue" or "volley") { strikeNorm = 0.50f; recoveryTail = 0.40f; return "Boss_Tongue"; }
                    if (move == "flood")              { strikeNorm = 0.45f; recoveryTail = 0.55f; return "Boss_Flood"; }
                    strikeNorm = 0.57f; recoveryTail = 0.48f; return "Boss_Slam";

                case "golem_capataz":
                    if (move == "sweep")                 { strikeNorm = 0.58f; recoveryTail = 0.52f; return "Boss_Sweep"; }
                    if (move == "rush")                  { strikeNorm = 0.60f; recoveryTail = 0.40f; return "Boss_Rush"; }
                    if (move is "quake" or "rocks" or "nova") { strikeNorm = 0.65f; recoveryTail = 0.55f; return "Boss_Quake"; }
                    strikeNorm = 0.61f; recoveryTail = 0.55f; return "Boss_Slam";

                case "farao":
                    if (move == "sweep") { strikeNorm = 0.50f; recoveryTail = 0.42f; return "Boss_Sweep"; }
                    if (move == "dive")  { strikeNorm = 0.55f; recoveryTail = 0.42f; return "Boss_Dive"; }
                    if (move == "pull")  { strikeNorm = 0.50f; recoveryTail = 0.45f; return "Boss_Channel"; }
                    strikeNorm = 0.46f; recoveryTail = 0.45f; return "Boss_Cast";

                case "rainha":
                    if (move is "line" or "bones" or "ice_queen_spike") { strikeNorm = 0.55f; recoveryTail = 0.36f; return "Boss_CastLine"; }
                    if (move is "rain" or "roots" or "flood" or "blizzard") { strikeNorm = 0.64f; recoveryTail = 0.48f; return "Boss_SkyCast"; }
                    strikeNorm = 0.52f; recoveryTail = 0.45f; return "Boss_Nova";

                case "ent_anciao":
                    if (move is "sweep" or "line")         { strikeNorm = 0.56f; recoveryTail = 0.52f; return "Boss_BranchSweep"; }
                    if (move is "roots" or "rain" or "grid") { strikeNorm = 0.48f; recoveryTail = 0.55f; return "Boss_RootChannel"; }
                    strikeNorm = 0.61f; recoveryTail = 0.58f; return "Boss_DoubleSlam";

                case "ferreiro":
                    if (move == "blacksmith_hammer")      { strikeNorm = 0.80f; recoveryTail = 0.35f; return "Boss_HammerPrep"; }
                    if (move == "blacksmith_sword")       { strikeNorm = 0.46f; recoveryTail = 0.30f; return "Boss_SwordSlash1"; }
                    if (move is "blacksmith_chain" or "blacksmith_chain_whip" or "blacksmith_chain_bind")
                    { strikeNorm = 0.49f; recoveryTail = 0.42f; return "Boss_ChainWhip"; }
                    strikeNorm = 0.55f; recoveryTail = 0.45f; return "Boss_HammerSlam";

                case "cartografo":
                    if (move == "invert_bolt")            { strikeNorm = 0.55f; recoveryTail = 0.38f; return "Boss_CastBolt"; }
                    if (move is "compass_nova" or "sweep") { strikeNorm = 0.57f; recoveryTail = 0.42f; return "Boss_CompassSweep"; }
                    if (move == "half")                   { strikeNorm = 0.54f; recoveryTail = 0.52f; return "Boss_Fold"; }
                    if (move == "arcane_pull_boom")       { strikeNorm = 0.50f; recoveryTail = 0.52f; return "Boss_Pull"; }
                    strikeNorm = 0.55f; recoveryTail = 0.44f; return "Boss_Blast";

                default:
                    return "Attack_C";
            }
        }

        static float EstimateMoveImpactDelay(Opponent e, string move)
        {
            float haste = 1f + (e.phase - 1) * 0.13f;
            return move switch
            {
                "sweep" => 0.64f / haste,
                "slam" => 0.65f / haste,
                "rush" => 0.69f / haste,
                "tongue" => 0.75f / haste,
                "volley" or "bones" => 0.74f / haste,
                "nova" => 0.95f / haste,
                "quake" => 0.90f / haste,
                "hop" or "dive" => 1.15f / haste,
                "line" => 0.60f,
                "rocks" or "rain" => 1.05f,
                "roots" => 1.10f,
                "pull" => 1.40f,
                "flood" => 1.40f,
                "grid" or "half" => 1.35f,
                "invert_bolt" => 0.56f / (1f + (e.phase - 1) * 0.12f),
                "arcane_blast" => 0.92f / (1f + (e.phase - 1) * 0.12f),
                "compass_nova" => 0.78f / (1f + (e.phase - 1) * 0.12f),
                "arcane_pull_boom" => 1.35f,
                "blacksmith_hammer" => 0.82f,
                "blacksmith_sword" => 0.24f,
                "blacksmith_chain" => 0.48f,
                _ => 0.68f
            };
        }

        // Pré-escolhe o golpe com a EXATA mesma lógica/probabilidades de BossAttack para iniciar o telegraph real já em StartWindup.
        string PreselectBossMove(Opponent enemy)
        {
            if (enemy == null || !enemy.boss || enemy.data == null || !enemy.body) return "slam";
            string id = enemy.data.id;
            Vector3 p = enemy.body.position;

            if (id == "ferreiro")
            {
                var st = GetBlacksmithState(enemy);
                return st.weaponStage == 1 ? "blacksmith_hammer"
                    : st.weaponStage == 2 ? "blacksmith_sword"
                    : "blacksmith_chain";
            }

            if (id == "cartografo")
            {
                float hpRatio = enemy.max > 0f ? enemy.hp / enemy.max : 1f;
                bool isClone = IsCartographerClone(enemy);
                if (!isClone && hpRatio <= 0.33f && cartographerPullBoomCd <= 0f)
                    return "arcane_pull_boom";
                int roll = UnityEngine.Random.Range(0, 100);
                if (roll < 36) return "invert_bolt";
                if (roll < 68) return "arcane_blast";
                if (hero && Distance(p, hero.position) < 4.4f) return "compass_nova";
                return "half";
            }

            var template = enemy.data;
            float dist = hero ? Distance(p, hero.position) : 4f;
            var choices = (dist < 4.5f ? template.near : template.far).AsEnumerable();
            if (enemy.phase >= 2 && template.p2 != null) choices = choices.Concat(template.p2);
            if (enemy.phase >= 3 && template.p3 != null) choices = choices.Concat(template.p3);
            var options = choices.Where(x => x != enemy.previous).Distinct().ToArray();
            return options.Length == 0 ? "slam" : options[UnityEngine.Random.Range(0, options.Length)];
        }

        string ConsumePendingBossMove(Opponent enemy, Vector3 p)
        {
            if (!string.IsNullOrEmpty(enemy.pendingBossMove))
            {
                string m = enemy.pendingBossMove;
                enemy.pendingBossMove = null;
                return m;
            }
            return PreselectBossMove(enemy);
        }

        void StartBossWindup(Opponent e)
        {
            if (e == null || !e.rigged || !e.model || e.data == null) return;
            string move = PreselectBossMove(e);
            e.pendingBossMove = move;
            e.activeBossMove = move;
            e.flinch = 0f;

            string clip = MapBossMoveToClip(e.data.id, move, out float strikeNorm, out float recoveryTail);
            float len = ClipLength(e.model, clip);
            if (len <= 0.01f)
            {
                clip = "Attack_C";
                len = Mathf.Max(0.5f, ClipLength(e.model, clip));
                strikeNorm = 0.5f;
            }

            float lead = Mathf.Max(0.18f, e.windup + EstimateMoveImpactDelay(e, move));
            // Ferreiro Stage 1 tem 0.48s windup + 0.82s hammerPreparing antes do slam: segura o preparo até o topo!
            float speed = move == "blacksmith_hammer"
                ? Mathf.Clamp((len * 0.90f) / Mathf.Max(0.45f, e.windup + 0.82f), 0.55f, 1.5f)
                : Mathf.Clamp((len * strikeNorm) / lead, 0.45f, 2.2f);

            e.swing = lead + recoveryTail;
            PlayChar(e.model, clip, speed, restart: true, fade: 0.08f);
        }

        void NotifyBossMoveExecuted(Opponent e, string move, float actualImpactDelay)
        {
            if (e == null || !e.boss || !e.rigged || !e.model || e.data == null) return;
            e.activeBossMove = move;

            // Saltos, mergulhos e investidas sincronizam diretamente com e.jumpTime no UpdateBossAnimation
            if (move is "hop" or "dive" or "rush")
            {
                string jClip = MapBossMoveToClip(e.data.id, move, out _, out float rec);
                e.swing = Mathf.Max(e.jumpDuration, actualImpactDelay) + rec;
                if (ClipLength(e.model, jClip) > 0f)
                    PlayChar(e.model, jClip, 1f, restart: false, fade: 0.06f);
                return;
            }

            // Canalizações longas (Tempestade de Areia do Faraó) assumem loop dedicado no UpdateBossAnimation
            if (move == "pull" && e.data.id == "farao")
            {
                e.swing = 0.25f;
                return;
            }

            string clip = MapBossMoveToClip(e.data.id, move, out float strikeNorm, out float recoveryTail);
            float len = ClipLength(e.model, clip);
            if (len <= 0.01f) return;

            var rig = RigOf(e.model);
            if (rig != null && rig.now == clip && rig.anim.IsPlaying(clip))
            {
                var st = rig.anim[clip];
                float targetTime = len * strikeNorm;
                float remainingClip = targetTime - st.time;
                if (remainingClip > 0.04f && actualImpactDelay > 0.05f)
                    st.speed = Mathf.Clamp(remainingClip / actualImpactDelay, 0.45f, 2.4f);
                else
                    st.speed = Mathf.Clamp(len / Mathf.Max(0.35f, actualImpactDelay + recoveryTail), 0.7f, 2.0f);
                e.swing = Mathf.Max(0.25f, actualImpactDelay + recoveryTail);
            }
            else
            {
                float speed = Mathf.Clamp((len * strikeNorm) / Mathf.Max(0.18f, actualImpactDelay), 0.55f, 2.2f);
                e.swing = Mathf.Max(0.35f, actualImpactDelay + recoveryTail);
                PlayChar(e.model, clip, speed, restart: true, fade: 0.07f);
            }
        }

        void PlayBossSpecialClip(Opponent e, string clipName, float targetDuration, bool restart = true)
        {
            if (e == null || !e.boss || !e.rigged || !e.model) return;
            float len = ClipLength(e.model, clipName);
            if (len <= 0.01f) return;
            float spd = targetDuration > 0.05f ? Mathf.Clamp(len / targetDuration, 0.55f, 2.4f) : 1.0f;
            e.swing = Mathf.Max(e.swing, Mathf.Max(0.25f, targetDuration));
            PlayChar(e.model, clipName, spd, restart: restart, fade: 0.07f);
        }

        void PlayBossSpawnAnim(Opponent foe)
        {
            if (foe == null || !foe.rigged || !foe.model) return;
            float len = ClipLength(foe.model, "Boss_Spawn");
            if (len > 0.01f)
            {
                float dur = Mathf.Max(0.65f, foe.emerge);
                PlayChar(foe.model, "Boss_Spawn", Mathf.Clamp(len / dur, 0.85f, 2.0f), restart: true, fade: 0.05f);
            }
            else if (ClipLength(foe.model, "Spawn_Ground") > 0f)
                PlayChar(foe.model, "Spawn_Ground", 1.45f, restart: true);
        }

        void TriggerBossPhaseAnim(Opponent boss)
        {
            if (boss == null || !boss.boss || !boss.rigged || !boss.model) return;
            float len = ClipLength(boss.model, "Boss_Phase");
            if (len <= 0.01f) return;
            boss.bossPhaseAnim = 1.05f;
            boss.swing = Mathf.Max(boss.swing, 1.05f);
            PlayChar(boss.model, "Boss_Phase", Mathf.Clamp(len / 1.05f, 0.85f, 1.65f), restart: true, fade: 0.08f);
        }

        void PlayBossDeathAnim(Opponent foe, out float deathLife)
        {
            deathLife = 2.1f;
            if (foe == null || !foe.model) return;
            if (foe.data != null && BossAnimProfiles.TryGetValue(foe.data.id, out var prof))
                deathLife = prof.deathLife;
            if (foe.bossPose) foe.bossPose.StopForDeath();
            rigs.Remove(foe.model);
            if (ClipLength(foe.model, "Boss_Death") > 0f)
                PlayChar(foe.model, "Boss_Death", 1.0f, restart: true, fade: 0.06f);
            else
                PlayChar(foe.model, "Death_A", 0.95f, restart: true, fade: 0.06f);
        }

        void UpdateBossAnimation(Opponent e, float dt)
        {
            if (e == null || !e.rigged || !e.model || e.data == null) return;
            string id = e.data.id;
            if (!BossAnimProfiles.TryGetValue(id, out var prof))
            {
                // Fallback seguro caso um boss futuro não esteja na tabela
                if (e.emerge > 0 || e.flinch > 0 || e.windup > 0 || e.swing > 0) return;
                if (e.stun <= 0 && e.pace > .3f) PlayChar(e.model, "Walking_A", 1.15f);
                else PlayChar(e.model, "Idle_A");
                return;
            }

            e.bossPhaseAnim = Mathf.Max(0f, e.bossPhaseAnim - dt);

            // Atualiza estado do controlador procedural aditivo (olhar, fase, curva, flinch)
            int smithStage = 1;
            bool hammerPrep = false;
            float hammerPrepRem = 0f;
            if (id == "ferreiro" && blacksmithStates.TryGetValue(e, out var bs))
            {
                smithStage = bs.weaponStage;
                hammerPrep = bs.hammerPreparing;
                hammerPrepRem = bs.hammerPrepTimer;
            }
            if (e.bossPose)
            {
                bool gazeLock = (e.swing > 0f && e.windup <= 0f) || e.jumpTime > 0f || e.emerge > 0f;
                e.bossPose.SetRuntimeState(hero, e.phase, smithStage, e.pace, gazeLock);
            }

            // 1. Entrada do chefe
            if (e.emerge > 0f) return;

            // 2. Transição de fase em andamento
            if (e.bossPhaseAnim > 0f && e.windup <= 0f && e.jumpTime <= 0f) return;

            // 3. Estados especiais de canalização e preparo Souls-like
            if (id == "rei" && e == skeletonSummoner && skeletonConjureTimer > 0f)
            {
                PlayChar(e.model, "Boss_Summon", 1.10f, fade: 0.12f);
                return;
            }
            if (id == "farao" && e == pharaohChanneler && pharaohStormTime > 0f)
            {
                PlayChar(e.model, "Boss_Channel", 1.15f, fade: 0.12f);
                return;
            }
            if (id == "ent_anciao" && entHealingRoots.Any(r => !r.dead && r.ent == e))
            {
                PlayChar(e.model, "Boss_RootChannel", 1.0f, fade: 0.14f);
                return;
            }
            if (id == "ferreiro" && hammerPrep)
            {
                var rigH = RigOf(e.model);
                if (rigH != null && rigH.anim.GetClip("Boss_HammerPrep") != null)
                {
                    if (rigH.now != "Boss_HammerPrep") PlayChar(e.model, "Boss_HammerPrep", 0.0f, restart: false, fade: 0.08f);
                    var stH = rigH.anim["Boss_HammerPrep"];
                    if (stH != null)
                    {
                        float u = Mathf.Clamp01(1f - hammerPrepRem / 0.82f);
                        stH.speed = 0f;
                        stH.time = Mathf.Lerp(stH.length * 0.35f, stH.length * 0.96f, u);
                        rigH.anim.Sample();
                    }
                }
                return;
            }

            // 4. Salto / Mergulho / Investida sincronizados diretamente ao progresso real da trajetória!
            if (e.jumpTime > 0f && e.jumpDuration > 0.01f)
            {
                string jClip = id switch
                {
                    "sapo_rei" => "Boss_Hop",
                    "farao" => "Boss_Dive",
                    "rei" or "golem_capataz" => "Boss_Rush",
                    _ => null
                };
                if (jClip != null)
                {
                    var rigJ = RigOf(e.model);
                    if (rigJ != null && rigJ.anim.GetClip(jClip) != null)
                    {
                        if (rigJ.now != jClip) PlayChar(e.model, jClip, 0f, restart: true, fade: 0.05f);
                        var stJ = rigJ.anim[jClip];
                        if (stJ != null)
                        {
                            float u = 1f - Mathf.Clamp01(e.jumpTime / e.jumpDuration);
                            // Mapeia o arco aéreo (0..1) do lançamento (0.24) até a aterrissagem esmagadora (0.76)
                            float clipFrac = id == "sapo_rei" ? Mathf.Lerp(0.24f, 0.74f, u)
                                : id == "farao" ? Mathf.Lerp(0.20f, 0.82f, u)
                                : Mathf.Lerp(0.22f, 0.78f, u);
                            stJ.speed = 0f;
                            stJ.time = clipFrac * stJ.length;
                            rigJ.anim.Sample();
                        }
                        return;
                    }
                }
            }

            // 5. Golpe ativo ou recuperação comprometida em curso
            if (e.flinch > 0f || e.windup > 0f || e.swing > 0f)
            {
                // Se terminou um salto recentemente, solta o playback normal para concluir o impacto/follow-through
                var rigS = RigOf(e.model);
                if (rigS != null && !string.IsNullOrEmpty(rigS.now) && rigS.anim[rigS.now] != null && rigS.anim[rigS.now].speed == 0f)
                    rigS.anim[rigS.now].speed = 1.15f;
                return;
            }

            // 6. Locomoção sincronizada por velocidade real (sem deslize de manequim!)
            float phaseCadence = 1f + (e.phase - 1) * 0.09f;
            if (e.stun <= 0f && e.pace > 0.22f)
            {
                float moveSpeed = Mathf.Clamp((e.pace / Mathf.Max(0.4f, prof.strideSpeed)) * phaseCadence,
                    prof.minMoveSpeed, prof.maxMoveSpeed);
                string moveClip = ClipLength(e.model, "Boss_Move") > 0f ? "Boss_Move" : "Walking_A";
                PlayChar(e.model, moveClip, moveSpeed, fade: 0.14f);
            }
            else
            {
                float idleSpeed = e.stun > 0f ? 0.45f : phaseCadence;
                string idleClip = ClipLength(e.model, "Boss_Idle") > 0f ? "Boss_Idle" : "Idle_A";
                PlayChar(e.model, idleClip, idleSpeed, fade: 0.16f);
            }
        }

        // ---------- Teste automatizado dos 8 chefes (-pdtest boss_anims) ----------
        void TestBossAnimations(Action<bool, string> Check)
        {
            string[] expectedBosses = { "rei", "sapo_rei", "golem_capataz", "farao", "rainha", "ent_anciao", "ferreiro", "cartografo" };
            var distinctMoveClips = new HashSet<AnimationClip>();
            var distinctAttackClips = new HashSet<AnimationClip>();

            for (int bookIdx = 0; bookIdx < expectedBosses.Length; bookIdx++)
            {
                string id = expectedBosses[bookIdx];
                OpenBook(bookIdx);
                foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
                foes.Clear();

                Vector3 spot = ZoneCenter(0);
                Spawn(id, spot + Vector3.forward * 3.5f, boss: true);
                var boss = foes.Find(f => f.boss && f.data.id == id);
                Check(boss != null && boss.rigged && boss.model != null,
                    $"Livro {bookIdx + 1} ({id}): spawnou com esqueleto ativo (rigged={boss?.rigged})");
                if (boss == null || !boss.rigged) continue;

                var anim = boss.model.GetComponentInChildren<Animation>(true);
                Check(anim != null, $"{id}: componente Animation encontrado");
                if (!anim) continue;

                var cSpawn = anim.GetClip("Boss_Spawn");
                var cIdle = anim.GetClip("Boss_Idle");
                var cMove = anim.GetClip("Boss_Move");
                var cPhase = anim.GetClip("Boss_Phase");
                var cDeath = anim.GetClip("Boss_Death");
                Check(cSpawn != null && cIdle != null && cMove != null && cPhase != null && cDeath != null,
                    $"{id}: clipes base proprios carregados (Spawn={cSpawn != null}, Idle={cIdle != null}, Move={cMove != null}, Phase={cPhase != null}, Death={cDeath != null})");

                if (cMove != null) distinctMoveClips.Add(cMove);

                // Garante ausência de contaminação Rig_Medium no Sapo Rei e no Cartógrafo
                if (id is "sapo_rei" or "cartografo")
                    Check(anim.GetClip("Attack_A") == null, $"{id}: zero contaminacao de Rig_Medium (Attack_A ausente)");

                // Verifica locomoção sincronizada por velocidade (sem Walking_A genérico)
                boss.emerge = 0f;
                boss.bossPhaseAnim = 0f;
                boss.windup = 0f;
                boss.swing = 0f;
                boss.lastPos = boss.body.position - Vector3.forward * 0.08f;
                boss.pace = 2.4f;
                UpdateBossAnimation(boss, 0.033f);
                var rig = RigOf(boss.model);
                Check(rig != null && rig.now == "Boss_Move", $"{id}: locomoção toca Boss_Move (atual={rig?.now})");

                // Verifica windup pré-selecionando golpe distinto (nunca Attack_C genérico)
                boss.aim = hero.position;
                boss.windup = 0.48f;
                StartWindup(boss);
                Check(rig != null && rig.now != null && rig.now.StartsWith("Boss_", StringComparison.Ordinal) && rig.now != "Attack_C",
                    $"{id}: windup toca golpe proprio '{rig?.now}' para move '{boss.pendingBossMove}'");
                if (rig != null && rig.now != null && anim.GetClip(rig.now) != null)
                    distinctAttackClips.Add(anim.GetClip(rig.now));

                // Verifica reação aditiva de dano sem cancelar ataque + troca de fase
                ApplyEnemyHitReaction(boss, crit: true);
                Check(boss.bossPose != null && boss.bossPose.HasActiveFlinch && boss.windup > 0f,
                    $"{id}: flinch direcional aditivo ativo sem interromper windup");

                boss.windup = 0f;
                TriggerBossPhaseAnim(boss);
                Check(rig != null && rig.now == "Boss_Phase", $"{id}: transicao de fase dispara Boss_Phase");

                // Verifica morte dedicada
                PlayBossDeathAnim(boss, out float dLife);
                var rigAfterDeath = RigOf(boss.model);
                Check(rigAfterDeath != null && rigAfterDeath.now == "Boss_Death" && dLife >= 1.8f,
                    $"{id}: morte dispara Boss_Death (life={dLife:0.00}s)");
            }

            Check(distinctMoveClips.Count == 8, $"Todos os 8 chefes possuem AnimationClip de locomocao distinto ({distinctMoveClips.Count}/8)");
            Check(distinctAttackClips.Count >= 8, $"Todos os 8 chefes dispararam AnimationClips de ataque proprios distintos ({distinctAttackClips.Count}/8)");
        }
    }
}
