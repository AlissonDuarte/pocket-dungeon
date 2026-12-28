using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PocketDungeon
{
    // v24: Presença AAA para Chefes, Chefes Menores, Inimigos e NPCs.
    // - Entradas marcantes (runa no chão, pilar de energia, luz, câmera, faixa de título, aura persistente)
    // - Poderes em 5 camadas (carga no conjurador, aviso no chão com contraste escuro, disparo, projétil com rastro, impacto)
    // - Reações de dano e mortes dramáticas (inclusive em chefes e criaturas sem rig)
    // - NPCs vivos (olhar para o herói, gestos periódicos e saudação, anel de presença e ícone flutuante)
    // - Roteador unificado de ganchos de áudio por inimigo e evento (proteção de cauda longa de 1,5–4 s)
    public sealed partial class PocketGame
    {
        enum EnemyAudioEvent
        {
            Appear,
            Windup,
            Attack,
            Power,
            Impact,
            Hurt,
            Death,
            Phase,
            Taunt
        }

        struct EnemyPalette
        {
            public Color primary;
            public Color secondary;
            public Color dark;
        }

        sealed class EnemyBolt
        {
            public GameObject root;
            public Transform core;
            public ParticleSystem trail;
            public Vector3 start, end;
            public float elapsed, duration, arcHeight;
            public Color primary, secondary;
        }

        sealed class LivingNpc
        {
            public Transform body;
            public Vector3 basePos;
            public Vector3 baseScale;
            public Quaternion baseRot;
            public bool rigged;
            public bool greeted;
            public float gestureClock;
            public float gestureLeft;
            public float phase;
            public Transform bubbleRoot;
            public MeshRenderer[] bubbleDots;
            public Transform groundRing;
            public string label;
        }

        readonly List<EnemyBolt> enemyBolts = new();
        readonly List<LivingNpc> livingNpcs = new();
        readonly List<string> enemyAudioHookLog = new();
        bool recordEnemyAudioHooks;

        // Cinematic non-blocking Boss / Mini-Boss intro banner
        RectTransform bossIntroRoot;
        CanvasGroup bossIntroGroup;
        Text bossIntroEyebrow, bossIntroTitle;
        Image bossIntroRule;
        float bossIntroTimer, bossIntroDuration;
        int enemyImpactLightFrame = -1;

        static Texture2D npcBubbleTex;

        void ResetV24Juice()
        {
            enemyBolts.Clear();
            livingNpcs.Clear();
            bossIntroTimer = 0f;
            bossIntroDuration = 0f;
            if (bossIntroRoot) bossIntroRoot.gameObject.SetActive(false);
        }

        // ---------- 1. Classificação & Paleta por Inimigo ----------
        bool IsMiniBoss(Opponent foe)
        {
            if (foe == null || foe.data == null || foe.boss) return false;
            if (foe.elite || foe.data.elite) return true;
            string id = foe.data.id;
            if (id is "carcereiro" or "golem" or "escorpiao" or "yeti" or "lobisomem" or "automato") return true;
            if (id == "bruxa" && (selectedBook == 1 || foe.elite)) return true;
            return false;
        }

        EnemyPalette EnemyPaletteFor(Opponent e)
        {
            string id = e?.data?.id ?? "";
            switch (id)
            {
                case "rei":
                    return new EnemyPalette { primary = Ink("A96BFF"), secondary = Ink("FFE078"), dark = new Color(0.10f, 0.04f, 0.18f, 0.85f) };
                case "carcereiro":
                    return new EnemyPalette { primary = Ink("FF582E"), secondary = Ink("FFC654"), dark = new Color(0.18f, 0.05f, 0.04f, 0.85f) };
                case "mago":
                    return new EnemyPalette { primary = Ink("6B82FF"), secondary = Ink("66F5FF"), dark = new Color(0.05f, 0.07f, 0.20f, 0.82f) };
                case "guerreiro":
                case "minion":
                    return new EnemyPalette { primary = Ink("FFB24A"), secondary = Ink("F0E6CC"), dark = new Color(0.16f, 0.11f, 0.06f, 0.80f) };
                case "bruxa":
                    return new EnemyPalette { primary = Ink("5FF548"), secondary = Ink("D25CFF"), dark = new Color(0.08f, 0.14f, 0.06f, 0.85f) };
                case "sapo_rei":
                case "sapo":
                case "lodo":
                case "lodinho":
                case "lodao":
                    return new EnemyPalette { primary = Ink("55F04A"), secondary = Ink("C8FF4A"), dark = new Color(0.06f, 0.14f, 0.06f, 0.82f) };
                case "golem":
                case "golem_capataz":
                case "goblin":
                case "bombeiro":
                    return new EnemyPalette { primary = Ink("FF9838"), secondary = Ink("FFE182"), dark = new Color(0.18f, 0.10f, 0.04f, 0.84f) };
                case "farao":
                case "escorpiao":
                case "cobra":
                case "mumia":
                    return new EnemyPalette { primary = Ink("FFD24C"), secondary = Ink("FF7A28"), dark = new Color(0.18f, 0.11f, 0.04f, 0.84f) };
                case "rainha":
                case "mago_gelo":
                case "yeti":
                case "lobo":
                    return new EnemyPalette { primary = Ink("5AE4FF"), secondary = Ink("E0F8FF"), dark = new Color(0.04f, 0.12f, 0.20f, 0.82f) };
                case "ent_anciao":
                case "ent":
                case "lobisomem":
                    return new EnemyPalette { primary = Ink("52E87A"), secondary = Ink("FF6B42"), dark = new Color(0.06f, 0.15f, 0.08f, 0.84f) };
                case "ferreiro":
                case "diabrete":
                case "salamandra":
                    return new EnemyPalette { primary = Ink("FF521A"), secondary = Ink("FFE34A"), dark = new Color(0.20f, 0.05f, 0.03f, 0.88f) };
                case "cartografo":
                case "automato":
                case "livro":
                case "fantasma":
                    return new EnemyPalette { primary = Ink("B062FF"), secondary = Ink("FFE26E"), dark = new Color(0.11f, 0.05f, 0.20f, 0.84f) };
                default:
                    return new EnemyPalette { primary = Ink("FF6E38"), secondary = Ink("FFD166"), dark = new Color(0.16f, 0.06f, 0.05f, 0.80f) };
            }
        }

        StrikeStyle StrikeStyleForEnemy(Opponent e)
        {
            if (e?.data == null) return StrikeStyle.EnemyMelee;
            return e.data.id switch
            {
                "bruxa" or "sapo" or "sapo_rei" or "lodo" or "lodao" or "cobra" => StrikeStyle.Poison,
                "mago" or "cartografo" or "fantasma" or "livro" => StrikeStyle.Arcane,
                "mago_gelo" or "rainha" or "yeti" => StrikeStyle.Ice,
                "ferreiro" or "diabrete" or "salamandra" or "bombeiro" => StrikeStyle.Fire,
                "carcereiro" or "guerreiro" or "golem" or "golem_capataz" or "automato" => StrikeStyle.Shockwave,
                _ => e.data.attack is "shoot" or "lob" ? StrikeStyle.EnemyMagic : StrikeStyle.EnemyMelee
            };
        }

        StrikeStyle StrikeStyleForBossMove(Opponent boss, string move)
        {
            if (move is "quake" or "slam" or "sweep" or "rush")
                return boss?.data?.id == "ferreiro" ? StrikeStyle.Fire
                    : boss?.data?.id == "rainha" ? StrikeStyle.Ice
                    : boss?.data?.id == "sapo_rei" ? StrikeStyle.Poison
                    : StrikeStyle.Shockwave;
            if (move is "flood" or "tongue")
                return boss?.data?.id == "ferreiro" ? StrikeStyle.Fire
                    : boss?.data?.id == "rainha" ? StrikeStyle.Ice
                    : StrikeStyle.Poison;
            if (move is "rocks") return StrikeStyle.Rock;
            if (move is "bones" or "volley" or "nova" or "half" or "grid" or "pull")
                return boss?.data?.id == "rainha" ? StrikeStyle.Ice
                    : boss?.data?.id == "ferreiro" ? StrikeStyle.Fire
                    : StrikeStyle.Arcane;
            return StrikeStyleForEnemy(boss);
        }

        // ---------- 2. Entrada Marcante de Chefe e Chefe Menor ----------
        void BuildBossIntroBanner()
        {
            if (!ui) return;
            var panel = Fill(ui, -280, 122, 560, 86, new Color(0.06f, 0.05f, 0.10f, 0.88f), 0.5f, 1f, Card);
            panel.raycastTarget = false;
            bossIntroRoot = panel.rectTransform;
            bossIntroGroup = panel.gameObject.AddComponent<CanvasGroup>();
            bossIntroGroup.blocksRaycasts = false;
            bossIntroGroup.interactable = false;

            bossIntroEyebrow = Label("CHEFE", bossIntroRoot, 16, 8, 528, 22, 14, golden, true, true);
            bossIntroTitle = Label("", bossIntroRoot, 16, 28, 528, 42, 30, parchment, true, true);
            bossIntroRule = Fill(bossIntroRoot, 70, 74, 420, 4, golden, 0f, 1f, Pill);
            bossIntroRule.raycastTarget = false;
            bossIntroRoot.gameObject.SetActive(false);
        }

        void ShowBossIntroBanner(Opponent foe)
        {
            if (!bossIntroRoot || foe?.data == null) return;
            var pal = EnemyPaletteFor(foe);
            string role = foe.boss ? "CHEFE DA MASMORRA" : "CHEFE MENOR";
            string title = string.IsNullOrWhiteSpace(foe.data.title) ? foe.data.id.ToUpperInvariant() : foe.data.title.ToUpperInvariant();
            bossIntroEyebrow.text = role;
            bossIntroEyebrow.color = pal.secondary;
            bossIntroTitle.text = title;
            bossIntroRule.color = pal.primary;
            bossIntroDuration = foe.boss ? 2.5f : 2.0f;
            bossIntroTimer = bossIntroDuration;
            bossIntroRoot.gameObject.SetActive(true);
            if (bossIntroGroup) bossIntroGroup.alpha = 1f;
        }

        void UpdateBossIntroBanner(float dt)
        {
            if (!bossIntroRoot || !bossIntroRoot.gameObject.activeSelf) return;
            bossIntroTimer -= dt;
            if (bossIntroTimer <= 0f)
            {
                bossIntroRoot.gameObject.SetActive(false);
                return;
            }
            float elapsed = bossIntroDuration - bossIntroTimer;
            float fadeIn = Mathf.Clamp01(elapsed / 0.22f);
            float fadeOut = Mathf.Clamp01(bossIntroTimer / 0.45f);
            if (bossIntroGroup) bossIntroGroup.alpha = Mathf.Min(fadeIn, fadeOut);
            float pop = 1f + 0.08f * Mathf.Clamp01(1f - elapsed / 0.25f);
            bossIntroRoot.localScale = Vector3.one * pop;
        }

        void TriggerEnemyEntrance(Opponent foe)
        {
            if (foe == null || !foe.body || !world) return;
            bool isBoss = foe.boss;
            bool isMini = IsMiniBoss(foe);
            var pal = EnemyPaletteFor(foe);
            Vector3 p = foe.body.position;

            if (!isBoss && !isMini)
            {
                // Entrada limpa para inimigos comuns (nuvem + runa rápida ao surgir)
                VfxDustBurst(p, new Color(pal.primary.r, pal.primary.g, pal.primary.b, 0.42f), 0.7f, 6);
                FadeQuad(p + Vector3.up * 0.06f, VfxPackTex("circle_02"), new Color(pal.primary.r, pal.primary.g, pal.primary.b, 0.55f), 1.6f, 0.36f, 0.8f);
                return;
            }

            float radius = isBoss ? 4.4f : 2.9f;
            foe.emerge = Mathf.Max(foe.emerge, isBoss ? 0.85f : 0.60f);
            foe.introTime = foe.emerge;

            if (foe.rigged && foe.model)
            {
                if (ClipLength(foe.model, "Spawn_Ground") > 0f) PlayChar(foe.model, "Spawn_Ground", isBoss ? 1.45f : 1.75f, true);
                else PlayChar(foe.model, "Attack_C", 0.9f, true);
            }
            if (foe.model) FlashModel(foe.model, pal.secondary * 1.9f, isBoss ? 0.35f : 0.24f);

            // Camada 1: sombra de contraste ("black twin") para destacar o brilho no chão
            FadeQuad(p + Vector3.up * 0.04f, DiscTexture(), pal.dark, radius * 1.9f, isBoss ? 1.15f : 0.85f, 0.35f, true, false);
            // Camada 2: o chão racha e a cor do chefe vaza pelas fendas
            FadeQuad(p + Vector3.up * 0.08f, CrackTex(), new Color(pal.primary.r * 1.7f, pal.primary.g * 1.7f, pal.primary.b * 1.7f, 0.95f), radius * 2.0f, isBoss ? 1.15f : 0.85f, 0.3f);
            // Camada 3: anel de choque expansivo
            FadeQuad(p + Vector3.up * 0.11f, PocketVfxTex.Ring(), new Color(pal.secondary.r * 1.8f, pal.secondary.g * 1.8f, pal.secondary.b * 1.8f, 0.95f), radius * 1.25f, 0.62f, 1.45f);
            // Camada 4: pilar vertical de energia + faíscas ascendentes
            SpawnEnergyPillar(p, pal.primary, pal.secondary, radius * 0.55f, isBoss ? 5.6f : 3.8f, isBoss ? 0.95f : 0.70f);
            VfxRadialSparks(p + Vector3.up * 0.6f, pal.secondary, pal.primary, isBoss ? 26 : 16);
            VfxDustBurst(p, new Color(pal.dark.r + 0.18f, pal.dark.g + 0.14f, pal.dark.b + 0.18f, 0.78f), radius * 0.65f, isBoss ? 14 : 9);

            // Camada 5: luz pontual dramática + tremida de câmera
            var light = SpellLight(world, p + Vector3.up * 1.6f, pal.primary, isBoss ? 11f : 7.5f, isBoss ? 5.2f : 3.4f);
            fades.Add(new Fading { body = light.gameObject, light = light, life = isBoss ? 0.95f : 0.65f, lightIntensity = light.intensity, lightRange = light.range });
            shake = Mathf.Max(shake, isBoss ? 0.36f : 0.22f);

            AttachBossAura(foe, pal, isBoss);
            ShowBossIntroBanner(foe);
        }

        void SpawnEnergyPillar(Vector3 pos, Color primary, Color secondary, float radius, float height, float life)
        {
            if (!world) return;
            var go = new GameObject("VFX_PilarEntrada", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(world, false);
            go.transform.position = pos + Vector3.up * 0.08f;

            const int segs = 24;
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * radius, z = Mathf.Sin(a) * radius;
                verts[i * 2] = new Vector3(x, 0f, z);
                verts[i * 2 + 1] = new Vector3(x * 1.18f, height, z * 1.18f);
                uvs[i * 2] = new Vector2(u * 2f, 0f);
                uvs[i * 2 + 1] = new Vector2(u * 2f, 1f);
                if (i == segs) continue;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 3;
                tris[k + 3] = v; tris[k + 4] = v + 3; tris[k + 5] = v + 2;
            }
            var mesh = new Mesh { name = "PilarEntradaMesh", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(PocketFx.Mat(true, CurtainTexture(), "pilar_entrada_mat"));
            Color hdr = new Color(primary.r * 1.6f, primary.g * 1.6f, primary.b * 1.6f, 0.85f);
            mat.SetColor("_BaseColor", hdr);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            fades.Add(new Fading { body = go, mesh = mesh, material = mat, color = hdr, life = life, grow = 0.35f });

            var sparks = OneShotFx("VFX_PilarFaiscas", pos + Vector3.up * 0.25f, true, VfxPackTex("star_06"), life + 0.35f);
            if (sparks)
            {
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.55f, life * 1.05f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.6f, 6.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
                main.startColor = new ParticleSystem.MinMaxGradient(secondary, primary);
                main.gravityModifier = -0.55f;
                var shape = sparks.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = radius * 0.85f; shape.rotation = new Vector3(-90f, 0f, 0f);
                var col = sparks.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.08f, 0.55f);
                sparks.Emit(18);
            }
        }

        void AttachBossAura(Opponent foe, EnemyPalette pal, bool isBoss)
        {
            if (foe == null || !foe.body || foe.auraRoot) return;
            var aura = new GameObject("AuraPresenca").transform;
            aura.SetParent(foe.body, false);
            aura.localPosition = Vector3.zero;
            foe.auraRoot = aura;

            float dia = isBoss ? 3.8f : 2.6f;
            var darkRing = MakeGroundQuad("AuraContraste", aura, foe.body.position + Vector3.up * 0.03f, dia * 1.08f, dia * 1.08f,
                DiscTexture(), new Color(pal.dark.r, pal.dark.g, pal.dark.b, 0.42f), false);
            darkRing.transform.localPosition = new Vector3(0f, 0.03f, 0f);

            var runeRing = MakeGroundQuad("AuraRuna", aura, foe.body.position + Vector3.up * 0.055f, dia, dia,
                ThornTex(), new Color(pal.primary.r * 1.25f, pal.primary.g * 1.25f, pal.primary.b * 1.25f, isBoss ? 0.92f : 0.8f), true);
            runeRing.transform.localPosition = new Vector3(0f, 0.055f, 0f);

            var ps = PocketFx.Make("AuraBrasas", aura, foe.body.position + Vector3.up * 0.25f, true, VfxPackTex("spark_04"));
            ps.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, isBoss ? 0.36f : 0.26f);
            main.startColor = new ParticleSystem.MinMaxGradient(pal.secondary, pal.primary);
            main.gravityModifier = -0.32f;
            main.maxParticles = isBoss ? 18 : 12;
            var em = ps.emission; em.rateOverTime = isBoss ? 11f : 7f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = dia * 0.36f; shape.rotation = new Vector3(-90f, 0f, 0f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.orbitalY = new ParticleSystem.MinMaxCurve(1.4f);
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.15f, 0.55f);
            ps.Play();
        }

        void TriggerBossPhaseVfx(Opponent boss)
        {
            if (boss == null || !boss.body || !world) return;
            var pal = EnemyPaletteFor(boss);
            Vector3 p = boss.body.position;
            FadeQuad(p + Vector3.up * 0.05f, DiscTexture(), pal.dark, 9.2f, 0.9f, 0.45f, true, false);
            FadeQuad(p + Vector3.up * 0.09f, SurgeTex(), new Color(pal.secondary.r * 1.9f, pal.secondary.g * 1.9f, pal.secondary.b * 1.9f, 0.98f), 8.2f, 0.85f, 0.7f);
            FadeQuad(p + Vector3.up * 0.12f, PocketVfxTex.Ring(), new Color(pal.primary.r * 2f, pal.primary.g * 2f, pal.primary.b * 2f, 0.95f), 5.0f, 0.55f, 1.8f);
            SpawnEnergyPillar(p, pal.secondary, pal.primary, 2.3f, 6.2f, 0.85f);
            VfxRadialSparks(p + Vector3.up * 1.0f, pal.secondary, pal.primary, 30);
            if (boss.model) FlashModel(boss.model, pal.secondary * 2.4f, 0.35f);
            shake = Mathf.Max(shake, 0.40f);
        }

        // ---------- 3. Poderes de Inimigos e Chefes: Carga, Disparo, Projétil + Rastro, Impacto ----------
        void VfxEnemyCharge(Opponent e)
        {
            if (e == null || !e.body || !world) return;
            var pal = EnemyPaletteFor(e);
            bool heavy = e.boss || IsMiniBoss(e) || e.data.id is "mago" or "bruxa" or "mago_gelo" or "diabrete";
            float lead = Mathf.Clamp(e.windup, 0.25f, 1.1f);
            float h = Mathf.Clamp((e.data.scale > 0f ? e.data.scale : 1f) * 1.05f, 0.85f, 2.2f);
            Vector3 p = e.body.position;
            Vector3 castSpot = p + Vector3.up * h + e.body.forward * 0.45f;

            // Pulso de carga no chão sob o conjurador
            FadeQuad(p + Vector3.up * 0.06f, VfxPackTex("magic_04"),
                new Color(pal.primary.r * 1.45f, pal.primary.g * 1.45f, pal.primary.b * 1.45f, heavy ? 0.85f : 0.62f),
                heavy ? 2.8f : 1.75f, lead, 0.35f);

            // Orbe / clarão de concentração no ponto de disparo
            var ps = OneShotFx("VFX_CargaInimigo", castSpot, true, VfxPackTex("flare_01"), lead + 0.22f);
            if (ps)
            {
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(lead * 0.65f, lead);
                main.startSpeed = new ParticleSystem.MinMaxCurve(-1.8f, -0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.20f, heavy ? 0.54f : 0.36f);
                main.startColor = new ParticleSystem.MinMaxGradient(pal.secondary, pal.primary);
                var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = heavy ? 0.85f : 0.45f;
                var col = ps.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.1f, 0.65f);
                ps.Emit(heavy ? 12 : 6);
            }

            if (e.model) FlashModel(e.model, Color.Lerp(Color.white, pal.secondary, 0.65f) * 1.65f, Mathf.Min(0.18f, lead * 0.5f));
            if (heavy && enemyImpactLightFrame != Time.frameCount)
            {
                enemyImpactLightFrame = Time.frameCount;
                var light = SpellLight(world, castSpot, pal.primary, 5.5f, 2.6f);
                fades.Add(new Fading { body = light.gameObject, light = light, life = lead, lightIntensity = light.intensity, lightRange = light.range });
            }
        }

        void OnEnemyStrikeScheduled(Strike s, Opponent caster, string powerKind = null, bool heavy = false)
        {
            if (s == null || s.player || caster == null || !caster.body || !world) return;
            var pal = EnemyPaletteFor(caster);
            s.origin = caster.body.position;
            s.caster = caster;
            s.powerKind = powerKind ?? caster.data.attack;
            s.customTint = pal.primary;
            s.heavyImpact = heavy || caster.boss || IsMiniBoss(caster);

            // Atualiza a cor do aviso já criado em BuildStyledStrike para casar com a paleta do inimigo
            TintStrikeMark(s, pal);

            // Disparo + projétil com núcleo e rastro para golpes à distância / lob / rajada / língua / baforada / ácido
            if (s.powerKind == "tongue_lash")
            {
                Vector3 mouth = s.origin + Vector3.up * 0.72f + (s.axis.sqrMagnitude > 0.01f ? s.axis.normalized : Vector3.forward) * 0.45f;
                Vector3 tip = s.center + (s.axis.sqrMagnitude > 0.01f ? s.axis.normalized : Vector3.forward) * s.length + Vector3.up * 0.65f;
                SpawnToadTongueVfx(mouth, tip, Mathf.Max(0.24f, s.delay + 0.06f));
                return;
            }
            if (s.powerKind == "flame_breath")
            {
                Vector3 mouth = s.origin + Vector3.up * 0.65f + (s.axis.sqrMagnitude > 0.01f ? s.axis.normalized : Vector3.forward) * 0.4f;
                SpawnFlameBreathVfx(mouth, s.axis.sqrMagnitude > 0.01f ? s.axis.normalized : Vector3.forward, s.length, Mathf.Max(0.28f, s.delay));
                return;
            }
            bool isRanged = s.line
                || s.powerKind is "shoot" or "lob" or "bones" or "volley" or "tongue" or "rain" or "rocks" or "roots" or "line" or "acid_spit" or "poison_spit";
            if (!isRanged) return;

            Vector3 from = s.origin + Vector3.up * Mathf.Clamp((caster.data.scale > 0f ? caster.data.scale : 1f) * 1.15f, 0.75f, 2.3f);
            Vector3 to = s.line
                ? s.center + (s.axis.sqrMagnitude > 0.01f ? s.axis.normalized : Vector3.forward) * s.length + Vector3.up * 0.85f
                : s.center + Vector3.up * 0.35f;

            float arc = 0.25f;
            if (s.powerKind is "lob") arc = 3.2f;
            else if (s.powerKind is "acid_spit" or "poison_spit") arc = 2.15f;
            else if (s.powerKind is "rain" or "rocks")
            {
                from = s.center + Vector3.up * 9.5f + new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), 0f, UnityEngine.Random.Range(-1.2f, 1.2f));
                arc = 0f;
            }

            // Clarão de disparo no conjurador (quando não cai do céu)
            if (s.powerKind is not ("rain" or "rocks"))
            {
                string mTex = s.powerKind is "acid_spit" or "poison_spit" ? "smoke_04" : "muzzle_04";
                var muzzle = OneShotFx("VFX_DisparoInimigo", from, true, VfxPackTex(mTex), 0.32f);
                if (muzzle)
                {
                    var m = muzzle.main;
                    m.startLifetime = 0.22f; m.startSpeed = 0f;
                    m.startSize = s.heavyImpact ? 1.55f : 1.05f;
                    m.startColor = new Color(pal.secondary.r * 1.5f, pal.secondary.g * 1.5f, pal.secondary.b * 1.5f, 0.95f);
                    var col = muzzle.colorOverLifetime; col.enabled = true;
                    col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.4f);
                    muzzle.Emit(1);
                }
            }

            if (s.powerKind is "acid_spit" or "poison_spit")
            {
                var acidPal = s.powerKind == "poison_spit"
                    ? new EnemyPalette { primary = new Color(0.55f, 0.95f, 0.28f), secondary = new Color(0.82f, 0.45f, 1.0f), dark = new Color(0.06f, 0.14f, 0.06f, 0.85f) }
                    : new EnemyPalette { primary = new Color(0.38f, 0.96f, 0.26f), secondary = new Color(0.84f, 1.0f, 0.42f), dark = new Color(0.05f, 0.16f, 0.05f, 0.85f) };
                SpawnEnemyBolt(from, to, Mathf.Max(0.22f, s.delay), arc, acidPal, s.heavyImpact ? 0.52f : 0.42f);
                return;
            }

            SpawnEnemyBolt(from, to, Mathf.Max(0.18f, s.delay), arc, pal, s.heavyImpact ? 0.56f : 0.38f);
        }

        // Língua elástica de sapo (3D com ponta viscosa e respingo de veneno)
        void SpawnToadTongueVfx(Vector3 mouth, Vector3 target, float duration)
        {
            if (!world) return;
            var root = new GameObject("VFX_LinguaSapo");
            root.transform.SetParent(world, false);
            root.transform.position = mouth;
            Vector3 dir = target - mouth;
            float dist = Mathf.Max(0.6f, dir.magnitude);
            root.transform.rotation = Quaternion.LookRotation(dir.normalized);

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.name = "Lingua";
            Destroy(shaft.GetComponent<Collider>());
            shaft.transform.SetParent(root.transform, false);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localPosition = new Vector3(0f, 0f, dist * 0.5f);
            shaft.transform.localScale = new Vector3(0.24f, dist * 0.5f, 0.24f);
            var tongueMat = MaterialFor(new Color(0.92f, 0.34f, 0.52f, 1f));
            shaft.GetComponent<Renderer>().sharedMaterial = tongueMat;

            var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tip.name = "PontaLingua";
            Destroy(tip.GetComponent<Collider>());
            tip.transform.SetParent(root.transform, false);
            tip.transform.localPosition = new Vector3(0f, 0f, dist);
            tip.transform.localScale = new Vector3(0.42f, 0.34f, 0.52f);
            tip.GetComponent<Renderer>().sharedMaterial = MaterialFor(new Color(0.98f, 0.48f, 0.62f, 1f));

            fades.Add(new Fading { body = root, life = duration });
            VfxDustBurst(target, new Color(0.42f, 0.94f, 0.34f, 0.85f), 0.95f, 10);
        }

        // Baforada de fogo da salamandra em camadas (núcleo quente + chamas + fagulhas)
        void SpawnFlameBreathVfx(Vector3 mouth, Vector3 axis, float length, float duration)
        {
            if (!world) return;
            var ps = OneShotFx("VFX_BaforadaFogo", mouth, true, VfxPackTex("fire_01"), duration + 0.35f);
            if (!ps) return;
            ps.transform.rotation = Quaternion.LookRotation(axis);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(length * 1.6f, length * 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.45f, 1f), new Color(1f, 0.34f, 0.08f, 0.95f));
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 14f; shape.radius = 0.18f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.4f);
            ps.Emit(22);
        }

        void TintStrikeMark(Strike s, EnemyPalette pal)
        {
            if (s == null || !s.mark) return;
            foreach (var r in s.mark.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r || !r.sharedMaterial) continue;
                string n = r.gameObject.name;
                if (n == "ContrasteChao") continue;
                if (n == "RunaBase" || n == "TrilhaBase")
                    r.sharedMaterial.SetColor("_BaseColor", new Color(pal.primary.r * 1.15f, pal.primary.g * 1.15f, pal.primary.b * 1.15f, 0.58f));
                else if (n == "RunaCarga" || n == "TrilhaCarga" || n == "RunaOrigem")
                    r.sharedMaterial.SetColor("_BaseColor", new Color(pal.secondary.r * 1.35f, pal.secondary.g * 1.35f, pal.secondary.b * 1.35f, 0.86f));
            }
        }

        void SpawnEnemyBolt(Vector3 from, Vector3 to, float duration, float arcHeight, EnemyPalette pal, float size)
        {
            if (!world || enemyBolts.Count >= 28) return;
            var root = new GameObject("VFX_ProjetilInimigo");
            root.transform.SetParent(world, false);
            root.transform.position = from;

            // Camada 1: halo escuro de contraste ("black twin") em billboard para destacar o brilho
            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            halo.name = "HaloContraste";
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(root.transform, false);
            halo.transform.localScale = Vector3.one * (size * 2.4f);
            var hMat = new Material(PocketFx.Mat(false, PocketFx.SoftDot(), "bolt_dark"));
            hMat.SetColor("_BaseColor", new Color(pal.dark.r, pal.dark.g, pal.dark.b, 0.72f));
            var hr = halo.GetComponent<Renderer>();
            hr.sharedMaterial = hMat;
            hr.shadowCastingMode = ShadowCastingMode.Off;

            // Camada 2: aura colorida aditiva (flare_01)
            var aura = GameObject.CreatePrimitive(PrimitiveType.Quad);
            aura.name = "AuraProjetil";
            Destroy(aura.GetComponent<Collider>());
            aura.transform.SetParent(root.transform, false);
            aura.transform.localScale = Vector3.one * (size * 2.85f);
            var aMat = new Material(PocketFx.Mat(true, VfxPackTex("flare_01"), "bolt_aura"));
            aMat.SetColor("_BaseColor", new Color(pal.primary.r * 1.9f, pal.primary.g * 1.9f, pal.primary.b * 1.9f, 0.96f));
            var ar = aura.GetComponent<Renderer>();
            ar.sharedMaterial = aMat;
            ar.shadowCastingMode = ShadowCastingMode.Off;

            // Camada 3: núcleo estrela HDR brilhante (star_08)
            var core = GameObject.CreatePrimitive(PrimitiveType.Quad);
            core.name = "NucleoBrilhante";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(root.transform, false);
            core.transform.localScale = Vector3.one * (size * 1.75f);
            var cMat = new Material(PocketFx.Mat(true, VfxPackTex("star_08"), "bolt_core"));
            cMat.SetColor("_BaseColor", new Color(pal.secondary.r * 2.1f, pal.secondary.g * 2.1f, pal.secondary.b * 2.1f, 1f));
            var cr = core.GetComponent<Renderer>();
            cr.sharedMaterial = cMat;
            cr.shadowCastingMode = ShadowCastingMode.Off;

            // Rastro de partículas esticadas em mundo
            var trail = PocketFx.Make("RastroProjetil", root.transform, from, true, VfxPackTex("spark_05"));
            trail.transform.localPosition = Vector3.zero;
            var main = trail.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.72f, size * 1.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(pal.secondary, pal.primary);
            main.maxParticles = 26;
            var em = trail.emission; em.rateOverTime = 46f;
            var col = trail.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.45f);
            var sz = trail.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var tr = trail.GetComponent<ParticleSystemRenderer>();
            tr.renderMode = ParticleSystemRenderMode.Stretch;
            tr.lengthScale = 2.8f;
            trail.Play();

            enemyBolts.Add(new EnemyBolt
            {
                root = root,
                core = core.transform,
                trail = trail,
                start = from,
                end = to,
                duration = duration,
                arcHeight = arcHeight,
                primary = pal.primary,
                secondary = pal.secondary
            });
        }

        void UpdateEnemyProjectiles(float dt)
        {
            for (int i = enemyBolts.Count - 1; i >= 0; i--)
            {
                var b = enemyBolts[i];
                if (!b.root) { enemyBolts.RemoveAt(i); continue; }
                b.elapsed += dt;
                float t = Mathf.Clamp01(b.elapsed / Mathf.Max(0.05f, b.duration));
                Vector3 pos = Vector3.Lerp(b.start, b.end, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * b.arcHeight);
                b.root.transform.position = pos;
                if (view) b.root.transform.rotation = view.transform.rotation;
                if (b.core) b.core.localRotation = Quaternion.Euler(0f, 0f, b.elapsed * 320f);
                if (t >= 1f)
                {
                    if (b.trail)
                    {
                        b.trail.transform.SetParent(world, true);
                        var em = b.trail.emission; em.enabled = false;
                        Destroy(b.trail.gameObject, 0.45f);
                    }
                    Destroy(b.root);
                    enemyBolts.RemoveAt(i);
                }
            }
        }

        void VfxEnemyPowerDetonation(Strike s)
        {
            if (s == null || !world) return;
            Color primary = s.customTint ?? StrikeColor(s.style, s.player);
            Color secondary = Color.Lerp(primary, Color.white, 0.52f);
            Color dark = new Color(primary.r * 0.14f, primary.g * 0.10f, primary.b * 0.16f, 0.84f);
            Vector3 at = s.line
                ? s.center + (s.axis.sqrMagnitude > 0.01f ? s.axis.normalized : Vector3.forward) * (s.length * 0.85f)
                : s.center;
            float size = Mathf.Clamp(s.width * 2.35f, 2.2f, 9.5f);

            // 1. Mancha escura de contraste
            FadeQuad(at + Vector3.up * 0.04f, VfxPackTex("scorch_02"), dark, size * 1.15f, s.heavyImpact ? 0.72f : 0.48f, 0.2f, true, false);
            // 2. Onda de choque + respingo luminoso
            FadeQuad(at + Vector3.up * 0.09f, PocketVfxTex.Ring(), new Color(secondary.r * 1.75f, secondary.g * 1.75f, secondary.b * 1.75f, 0.95f), size * 0.9f, 0.42f, 1.15f);
            if (s.heavyImpact)
            {
                FadeQuad(at + Vector3.up * 0.11f, ImpactTex(), new Color(primary.r * 1.65f, primary.g * 1.65f, primary.b * 1.65f, 0.88f), size * 1.25f, 0.56f, 0.45f);
                shake = Mathf.Max(shake, s.width >= 2.8f ? 0.24f : 0.14f);
            }
            // 3. Faíscas + fumaça de dissipação
            VfxRadialSparks(at + Vector3.up * 0.45f, secondary, primary, s.heavyImpact ? 20 : 12);
            VfxDustBurst(at, new Color(primary.r * 0.55f + 0.15f, primary.g * 0.55f + 0.15f, primary.b * 0.55f + 0.15f, 0.65f), Mathf.Max(0.9f, s.width * 0.85f), s.heavyImpact ? 10 : 6);

            // 4. Flash de luz (limitado a 1 por frame para manter FPS alto no iPhone)
            if (s.heavyImpact && enemyImpactLightFrame != Time.frameCount)
            {
                enemyImpactLightFrame = Time.frameCount;
                var light = SpellLight(world, at + Vector3.up * 1.2f, primary, Mathf.Clamp(size * 1.5f, 5f, 11f), 3.6f);
                fades.Add(new Fading { body = light.gameObject, light = light, life = 0.36f, lightIntensity = light.intensity, lightRange = light.range });
            }
        }

        // ---------- 4. Reações de Dano e Morte Dramática ----------
        void ApplyEnemyHitReaction(Opponent foe, bool crit)
        {
            if (foe == null || !foe.body || foe.hp <= 0f) return;
            foe.recoil = crit ? 1.0f : 0.68f;
            foe.recoilDir = hero ? Flat(foe.body.position - hero.position).normalized : -foe.body.forward;
            if (foe.recoilDir.sqrMagnitude < 0.01f) foe.recoilDir = Vector3.back;
        }

        void UpdateEnemyReactionsAndAuras(float dt)
        {
            for (int i = 0; i < foes.Count; i++)
            {
                var e = foes[i];
                if (e.hp <= 0f || !e.body) continue;

                // Gira a runa de aura de chefe / chefe menor suavemente
                if (e.auraRoot)
                {
                    var rune = e.auraRoot.Find("AuraRuna");
                    if (rune) rune.Rotate(0f, 0f, (e.boss ? 48f : 34f) * dt, Space.Self);
                }

                // Entrada suave (escala/emergência visual)
                if (e.introTime > 0f && e.model)
                {
                    e.introTime = Mathf.Max(0f, e.introTime - dt);
                    float k = 1f - Mathf.Clamp01(e.introTime / (e.boss ? 0.85f : 0.60f));
                    float bounce = Mathf.Lerp(0.45f, 1f, 1f - Mathf.Pow(1f - k, 3f));
                    if (e.restSize.sqrMagnitude < 0.001f) e.restSize = e.model.localScale;
                    e.model.localScale = e.restSize * bounce;
                }

                // Reação tátil de recuo/squash em acertos (inclusive chefes e bestas)
                if (e.recoil > 0.001f && e.model)
                {
                    e.recoil = Mathf.MoveTowards(e.recoil, 0f, dt * 5.2f);
                    float punch = Mathf.Sin(e.recoil * Mathf.PI) * (e.boss ? 0.09f : 0.16f);
                    if (e.restSize.sqrMagnitude < 0.001f) e.restSize = e.model.localScale;
                    e.model.localScale = new Vector3(
                        e.restSize.x * (1f + punch * 0.85f),
                        e.restSize.y * (1f - punch * 0.65f),
                        e.restSize.z * (1f + punch * 0.85f));
                }
            }
        }

        void VfxDramaticDeath(Opponent foe)
        {
            if (foe == null || !foe.body || !world) return;
            bool major = foe.boss || IsMiniBoss(foe);
            var pal = EnemyPaletteFor(foe);
            Vector3 p = foe.body.position;

            VfxDeathBurst(p, major);
            if (!major) return;

            // Morte em camadas para chefe / chefe menor: onda de choque + pilar de alma + clarão
            float r = foe.boss ? 5.2f : 3.4f;
            FadeQuad(p + Vector3.up * 0.05f, DiscTexture(), pal.dark, r * 1.8f, 1.25f, 0.45f, true, false);
            FadeQuad(p + Vector3.up * 0.09f, ShardTex(), new Color(pal.secondary.r * 1.9f, pal.secondary.g * 1.9f, pal.secondary.b * 1.9f, 0.96f), r * 1.6f, 1.05f, 0.85f);
            FadeQuad(p + Vector3.up * 0.12f, PocketVfxTex.Ring(), new Color(pal.primary.r * 2.0f, pal.primary.g * 2.0f, pal.primary.b * 2.0f, 0.96f), r * 1.2f, 0.72f, 1.65f);
            SpawnEnergyPillar(p, pal.secondary, pal.primary, r * 0.42f, foe.boss ? 6.5f : 4.2f, 1.05f);
            VfxRadialSparks(p + Vector3.up * 0.8f, pal.secondary, pal.primary, foe.boss ? 34 : 20);
            shake = Mathf.Max(shake, foe.boss ? 0.42f : 0.25f);
        }

        // ---------- 5. NPCs com Vida (Olhar, Gestos, Anel de Presença, Ícone Flutuante) ----------
        static Texture2D NpcSpeechBubbleTexture()
        {
            if (npcBubbleTex) return npcBubbleTex;
            const int s = 128;
            npcBubbleTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PocketNpcBubble" };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y / (float)(s - 1)) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x / (float)(s - 1)) * 2f - 1f;
                    // Rounded speech pill centered slightly up + small tail pointing down
                    float dx = Mathf.Max(0f, Mathf.Abs(nx) - 0.34f);
                    float dy = Mathf.Max(0f, Mathf.Abs(ny - 0.14f) - 0.20f);
                    float dPill = Mathf.Sqrt(dx * dx + dy * dy) - 0.44f;
                    bool inTail = ny < -0.20f && ny > -0.82f && Mathf.Abs(nx + (ny + 0.20f) * 0.28f) < Mathf.Lerp(0.22f, 0.02f, (-0.20f - ny) / 0.62f);
                    float a = inTail ? 1f : Mathf.Clamp01((0.03f - dPill) * 22f);
                    if (a <= 0.01f) { px[y * s + x] = Color.clear; continue; }

                    bool border = !inTail && dPill > -0.075f;
                    // Three expressive dots inside the bubble
                    float dotA = Vector2.Distance(new Vector2(nx, ny - 0.14f), new Vector2(-0.30f, 0f));
                    float dotB = Vector2.Distance(new Vector2(nx, ny - 0.14f), new Vector2(0.00f, 0f));
                    float dotC = Vector2.Distance(new Vector2(nx, ny - 0.14f), new Vector2(0.30f, 0f));
                    bool isDot = Mathf.Min(dotA, Mathf.Min(dotB, dotC)) < 0.105f;

                    Color fill = Color.Lerp(new Color(0.98f, 0.93f, 0.78f, 1f), new Color(0.90f, 0.80f, 0.56f, 1f), Mathf.Clamp01((-ny + 0.6f) * 0.7f));
                    Color col = border ? new Color(0.32f, 0.20f, 0.08f, 1f)
                        : isDot ? new Color(0.24f, 0.14f, 0.07f, 1f)
                        : fill;
                    col.a = a;
                    px[y * s + x] = col;
                }
            }
            npcBubbleTex.SetPixels(px);
            npcBubbleTex.Apply();
            return npcBubbleTex;
        }

        void WakeLivingNpcs()
        {
            livingNpcs.Clear();
            var seen = new HashSet<Transform>();

            void RegisterNpc(Transform body, string label)
            {
                if (!body || !seen.Add(body)) return;
                bool rigged = RigOf(body) != null;
                float topY = MarkHeight(body.gameObject);

                // Anel caloroso no chão (identifica aliado amigável à distância)
                var ring = MakeGroundQuad("NpcAnelPresenca", body, body.position + Vector3.up * 0.04f, 1.95f, 1.95f,
                    VfxPackTex("circle_02"), new Color(1.0f, 0.84f, 0.42f, 0.52f), true);
                ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);

                // Balãozinho de fala flutuante (billboard) acima da cabeça do NPC
                var bubble = GameObject.CreatePrimitive(PrimitiveType.Quad);
                bubble.name = "NpcIconeFala";
                Destroy(bubble.GetComponent<Collider>());
                bubble.transform.SetParent(body, false);
                bubble.transform.localPosition = new Vector3(0f, topY + 0.52f, 0f);
                bubble.transform.localScale = new Vector3(0.76f, 0.76f, 1f);
                var bMat = new Material(PocketFx.Mat(false, NpcSpeechBubbleTexture(), "npc_bubble_mat"));
                bMat.SetColor("_BaseColor", Color.white);
                var br = bubble.GetComponent<Renderer>();
                br.sharedMaterial = bMat;
                br.shadowCastingMode = ShadowCastingMode.Off;

                livingNpcs.Add(new LivingNpc
                {
                    body = body,
                    basePos = body.localPosition,
                    baseScale = body.localScale,
                    baseRot = body.localRotation,
                    rigged = rigged,
                    gestureClock = UnityEngine.Random.Range(1.8f, 4.2f),
                    phase = UnityEngine.Random.Range(0f, 6.28f),
                    bubbleRoot = bubble.transform,
                    groundRing = ring.transform,
                    label = label ?? "NPC"
                });
            }

            foreach (var item in items)
                if (item.kind == "guia" && item.model) RegisterNpc(item.model.transform, "Guia");

            foreach (var prop in missionProps)
            {
                if (!prop.model || prop.tag is "gigante" or "estátua") continue;
                bool isNpcModel = prop.prompt == Talkative
                    || (prop.model.transform.childCount > 0 && prop.model.transform.GetChild(0).name is
                        "guardian" or "ghost" or "goblin" or "automaton" or "bookling" or "Rogue" or "Mage"
                        or "npc_escudeiro" or "npc_herborista" or "npc_aprendiz");
                if (isNpcModel) RegisterNpc(prop.model.transform, prop.tag);
            }
        }

        bool HasQuestMarkAt(Vector3 pos)
        {
            var main = MarkedMission();
            if (main != null && SequentialQuestTarget(main) is Vector3 mainAt && Distance(mainAt, pos) < 1.35f)
                return true;
            for (int i = 0; i < sideTargets.Count; i++)
                if (Distance(sideTargets[i].at, pos) < 1.35f) return true;
            return false;
        }

        void PlayNpcGesture(LivingNpc npc)
        {
            if (npc == null || !npc.body) return;
            npc.gestureLeft = 0.85f;
            if (npc.rigged)
            {
                var rig = RigOf(npc.body);
                if (rig != null)
                {
                    if (ResolveClip(rig.anim, "Cheer") != null) PlayChar(npc.body, "Cheer", 1.05f, true);
                    else if (ResolveClip(rig.anim, "Use_Item") != null) PlayChar(npc.body, "Use_Item", 0.95f, true);
                    else if (ResolveClip(rig.anim, "Interact") != null) PlayChar(npc.body, "Interact", 1.0f, true);
                }
            }
        }

        void TriggerNpcReaction(Vector3 nearPos)
        {
            for (int i = 0; i < livingNpcs.Count; i++)
            {
                var npc = livingNpcs[i];
                if (!npc.body || Distance(npc.body.position, nearPos) > 3.2f) continue;
                PlayNpcGesture(npc);
                VfxRadialSparks(npc.body.position + Vector3.up * 1.4f, new Color(1f, 0.92f, 0.56f), new Color(1f, 0.72f, 0.25f), 8);
            }
        }

        void UpdateLivingNpcs(float dt)
        {
            if (!hero || dt <= 0f) return;
            for (int i = 0; i < livingNpcs.Count; i++)
            {
                var npc = livingNpcs[i];
                if (!npc.body || !npc.body.gameObject.activeInHierarchy) continue;

                Vector3 at = npc.body.position;
                Vector3 toHero = Flat(hero.position - at);
                float dist = toHero.magnitude;

                // 1. Olhar para o herói quando ele se aproxima (até 9,5 m)
                if (dist > 0.2f && dist < 9.5f)
                {
                    Quaternion want = Quaternion.LookRotation(toHero.normalized);
                    npc.body.rotation = Quaternion.Slerp(npc.body.rotation, want, 1f - Mathf.Exp(-7.5f * dt));
                }

                // 2. Saudação ao herói quando entra em alcance de conversa (< 4,5 m)
                if (dist < 4.5f && !npc.greeted)
                {
                    npc.greeted = true;
                    PlayNpcGesture(npc);
                }
                else if (dist > 6.5f)
                {
                    npc.greeted = false;
                }

                // 3. Gestos periódicos e respiração viva
                npc.gestureClock -= dt;
                if (npc.gestureClock <= 0f)
                {
                    npc.gestureClock = UnityEngine.Random.Range(4.2f, 7.2f);
                    if (dist < 13f) PlayNpcGesture(npc);
                }

                if (npc.gestureLeft > 0f)
                {
                    npc.gestureLeft -= dt;
                    float g = Mathf.Sin((1f - Mathf.Clamp01(npc.gestureLeft / 0.85f)) * Mathf.PI);
                    npc.body.localScale = new Vector3(
                        npc.baseScale.x * (1f - g * 0.04f),
                        npc.baseScale.y * (1f + g * 0.08f),
                        npc.baseScale.z * (1f - g * 0.04f));
                    if (npc.gestureLeft <= 0f && npc.rigged)
                        PlayChar(npc.body, "Idle_A", 0.95f);
                }
                else
                {
                    float breathe = Mathf.Sin(time * 2.4f + npc.phase) * 0.022f;
                    npc.body.localScale = new Vector3(
                        npc.baseScale.x * (1f - breathe * 0.5f),
                        npc.baseScale.y * (1f + breathe),
                        npc.baseScale.z * (1f - breathe * 0.5f));
                }

                // 4. Anel de presença no chão pulsando suavemente
                if (npc.groundRing)
                {
                    npc.groundRing.Rotate(0f, 0f, 22f * dt, Space.Self);
                }

                // 5. Ícone flutuante de fala (oculta-se se o '?' de quest estiver em cima e desvia da faixa de avisos do topo)
                if (npc.bubbleRoot && view)
                {
                    bool coveredByQuest = HasQuestMarkAt(at);
                    bool showBubble = !coveredByQuest && dist < 16f;
                    if (npc.bubbleRoot.gameObject.activeSelf != showBubble)
                        npc.bubbleRoot.gameObject.SetActive(showBubble);
                    if (showBubble)
                    {
                        float bob = Mathf.Sin(time * 3.8f + npc.phase) * 0.08f;
                        float topY = MarkHeight(npc.body.gameObject);
                        Vector3 worldPos = at + Vector3.up * (topY + 0.34f + bob);
                        Vector3 vp = view.WorldToViewportPoint(worldPos);
                        bool hasTopHint = hint && !string.IsNullOrEmpty(hint.text);
                        float topSafeY = hasTopHint ? 0.76f : 0.86f;
                        if (vp.z > 0f && vp.y > topSafeY && vp.x > 0.20f && vp.x < 0.80f)
                        {
                            // Desloca para o lado direito da cabeça/ombro do NPC para nunca cobrir avisos do topo ("Encontre a alavanca", etc.)
                            Vector3 right = Flat(view.transform.right).normalized;
                            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
                            worldPos = at + right * 1.15f + Vector3.up * (Mathf.Max(1.05f, topY * 0.68f) + bob);
                        }
                        npc.bubbleRoot.position = worldPos;
                        npc.bubbleRoot.rotation = view.transform.rotation;
                        float pulse = dist < 4.5f ? 1.08f + Mathf.Sin(time * 6f) * 0.05f : 0.90f;
                        npc.bubbleRoot.localScale = Vector3.one * (0.72f * pulse);
                    }
                }
            }
        }

        // ---------- 6. Roteador Unificado de Ganchos de Áudio (Cauda Longa 1,5–4 s) ----------
        // Permite plugar futuros lotes de áudio (Lote 2, 3...) em Resources/Pocket/Audio/Voices/<id>_<evento>(_v1|_v2).wav
        // sem alterar código, preservando os 41 sons do Lote 1 e protegendo caudas longas contra corte de voz.
        string ResolveVoiceClip(string enemyId, string eventKey, string powerMove = null)
        {
            if (string.IsNullOrEmpty(enemyId) || string.IsNullOrEmpty(eventKey)) return null;
            enemyId = VoiceFamily(enemyId);
            if (!string.IsNullOrEmpty(powerMove))
            {
                string[] powerCandidates =
                {
                    $"Voices/{enemyId}_power_{powerMove}",
                    $"Voices/{enemyId}_power_{powerMove}_v1",
                    $"Voices/{enemyId}_power_{powerMove}_v2",
                    $"Voices/power_{powerMove}",
                    $"Voices/power_{powerMove}_v1"
                };
                for (int i = 0; i < powerCandidates.Length; i++)
                    if (GetSfxClip(powerCandidates[i])) return powerCandidates[i];
            }
            string[] candidates =
            {
                $"Voices/{enemyId}_{eventKey}",
                $"Voices/{enemyId}_{eventKey}_v1",
                $"Voices/{enemyId}_{eventKey}_v2"
            };
            for (int i = 0; i < candidates.Length; i++)
                if (GetSfxClip(candidates[i])) return candidates[i];
            return null;
        }

        // Variantes de tamanho usam a voz da espécie, com tom diferente.
        static string VoiceFamily(string id) => id is "lodinho" or "lodao" ? "lodo" : id;
        static float VoicePitch(string id) => id == "lodinho" ? 1.22f : id == "lodao" ? .78f : 1f;

        bool TryPlayEnemyAudioHook(Opponent foe, EnemyAudioEvent ev, string powerMove = null)
        {
            if (foe == null || foe.data == null) return false;
            string id = foe.data.id;
            string evName = ev.ToString().ToLowerInvariant();
            string hookTag = string.IsNullOrEmpty(powerMove) ? $"{id}:{evName}" : $"{id}:{evName}:{powerMove}";
            if (recordEnemyAudioHooks) enemyAudioHookLog.Add(hookTag);

            // 1. Lote 1 já integrado (41 WAVs dedicados com proteção de cauda longa)
            switch (ev)
            {
                case EnemyAudioEvent.Appear:
                    if (TryPlayLote1Spawn(foe)) return true;
                    break;
                case EnemyAudioEvent.Windup:
                    if (HasDedicatedAttackVoice(foe) && !foe.boss) { PlayLote1Windup(foe); return true; }
                    break;
                case EnemyAudioEvent.Attack:
                    if (id == "carcereiro") { PlayLote1AttackRelease(foe); return true; }
                    break;
                case EnemyAudioEvent.Power:
                    if (TryPlayLote1BossPower(foe, powerMove)) return true;
                    break;
                case EnemyAudioEvent.Hurt:
                    if (foe.boss && id == "rei" || id is "carcereiro" or "bruxa" || IsSkeletonEnemy(id))
                    {
                        TryPlayLote1Hurt(foe);
                        return true;
                    }
                    break;
                case EnemyAudioEvent.Death:
                    if (TryPlayLote1Death(foe)) return true;
                    break;
            }

            // 2. Drop-in futuro (Lote 2+): Resources/Pocket/Audio/Voices/<id>_<evento>
            string voiceClip = ResolveVoiceClip(id, evName, powerMove);
            if (!string.IsNullOrEmpty(voiceClip))
            {
                string group = ev == EnemyAudioEvent.Hurt ? $"enemy_hurt_{id}"
                    : ev == EnemyAudioEvent.Appear ? $"enemy_appear_{id}"
                    : ev == EnemyAudioEvent.Power ? $"enemy_power_{id}_{powerMove}"
                    : $"enemy_{evName}_{id}";
                float vol = foe.boss ? 1.05f : (IsMiniBoss(foe) ? 0.98f : 0.90f);
                float shift = VoicePitch(id);
                return PlaySfx(voiceClip, vol, 0.97f * shift, 1.03f * shift, group, protectLongTail: true);
            }

            // 3. Fallback existente (sempre com proteção de cauda longa para sons de chefe/poder)
            switch (ev)
            {
                case EnemyAudioEvent.Appear:
                    if (foe.boss) return PlaySfx("monster_boss_roar", 1.0f, 0.96f, 1.04f, $"enemy_appear_{id}", protectLongTail: true);
                    if (IsMiniBoss(foe)) return PlaySfx("monster_boss_roar", 0.84f, 1.06f, 1.14f, $"enemy_appear_{id}", protectLongTail: true);
                    if (id == "bruxa") return PlaySfx("monster_witch_cackle", 0.86f, 0.97f, 1.03f, null, protectLongTail: true);
                    if (id == "fantasma") return PlaySfx("monster_ghost", 0.82f, 0.97f, 1.03f, null, protectLongTail: true);
                    if (id is "lodo" or "lodao") return PlaySfx("monster_slime", 0.76f, 0.96f, 1.04f);
                    return false;
                case EnemyAudioEvent.Power:
                    if (powerMove is "hop" or "dive" && id == "sapo_rei")
                        return PlaySfx("monster_toad_king_jump", 1.0f, 0.97f, 1.03f, null, protectLongTail: true);
                    return PlaySfx("monster_boss_roar", 0.92f, 0.95f, 1.05f, $"enemy_power_{id}", protectLongTail: true);
                case EnemyAudioEvent.Death:
                    return PlaySfx(foe.boss ? "monster_boss_fall" : "monster_death",
                        foe.boss ? 1.0f : 0.94f, foe.boss ? 0.98f : 0.96f, foe.boss ? 1.02f : 1.04f,
                        null, protectLongTail: foe.boss || IsMiniBoss(foe));
                default:
                    return false;
            }
        }

        void UpdateV24Juice(float dt)
        {
            UpdateBossIntroBanner(dt);
            UpdateEnemyProjectiles(dt);
            UpdateEnemyReactionsAndAuras(dt);
        }

        // ---------- 7. Capturas v24 (--capture-fidelity <pasta> --v24) ----------
        IEnumerator V24Film(string folder)
        {
            // Shot 1: Entrada dramática do Rei Esqueleto (chefe) com runa, pilar, aura e banner
            OpenBook(0);
            int bossArea = Array.FindIndex(book.areas, a => a.type == "chefe");
            foreach (var m in missions) m.done = true;
            for (int a = 0; a < book.areas.Length; a++) if (a != bossArea) cleared.Add(a);
            Vector3 bossCenter = ZoneCenter(bossArea);
            hero.position = bossCenter + new Vector3(0f, 0f, -6.2f);
            currentArea = bossArea;
            fighting = bossArea;
            CameraFollow(true);
            Spawn("rei", bossCenter, true);
            for (int i = 0; i < 6; i++)
            {
                float dt = 1f / 30f;
                AnimatePresentation(dt); UpdateSpells(dt); UpdateV24Juice(dt); CameraFollow(false); DrawPlayStatus();
                yield return null;
            }
            Still(folder, "v24_entrada_rei_esqueleto");

            // Shot 2: Poderes do Rei Esqueleto + Bruxa + Carcereiro (aviso com contraste, carga, projéteis com rastro)
            var king = foes.Find(f => f.boss && f.hp > 0);
            if (king != null)
            {
                king.emerge = 0f; king.introTime = 0f;
                king.aim = hero.position;
                VfxEnemyCharge(king);
                BossAttack(king, king.body.position, Flat(hero.position - king.body.position).normalized, 12f);
            }
            Spawn("carcereiro", bossCenter + new Vector3(-4.2f, 0f, -1.2f), false);
            Spawn("bruxa", bossCenter + new Vector3(4.0f, 0f, -1.0f), false);
            var jailer = foes.Find(f => f.data.id == "carcereiro");
            var witch = foes.Find(f => f.data.id == "bruxa");
            if (jailer != null) { jailer.aim = hero.position; VfxEnemyCharge(jailer); Attack(jailer); }
            if (witch != null) { witch.aim = hero.position; VfxEnemyCharge(witch); Attack(witch); }
            for (int i = 0; i < 8; i++)
            {
                float dt = 1f / 30f;
                AnimatePresentation(dt); UpdateHazards(dt); UpdateSpells(dt); UpdateV24Juice(dt); CameraFollow(false); DrawPlayStatus();
                yield return null;
            }
            Still(folder, "v24_poderes_chefes_bruxa");

            // Shot 3: Impacto / explosão dos poderes + reação de dano
            for (int i = 0; i < 16; i++)
            {
                float dt = 1f / 30f;
                if (health < MaxNow * 0.6f) health = MaxNow;
                AnimatePresentation(dt); UpdateHazards(dt); UpdateSpells(dt); UpdateV24Juice(dt); CameraFollow(false); DrawPlayStatus();
                yield return null;
            }
            Still(folder, "v24_impacto_poderes");

            // Shot 4: NPCs vivos na Cripta (olhando para o herói, gesto, anel de presença e ícone flutuante)
            OpenBook(0);
            foreach (var m in missions) m.done = true;
            var npcEntry = livingNpcs.FirstOrDefault(n => n.body != null);
            if (npcEntry != null)
            {
                Vector3 at = npcEntry.body.position;
                Vector3 spot = at + new Vector3(0f, 0f, -3.2f);
                if (!board.Tiles.ContainsKey(Board.Key(spot)))
                    spot = board.Tiles.Values.Select(t => board.Center(t)).OrderBy(c => Distance(c, at + new Vector3(0, 0, -2.8f))).First();
                spot.y = board.Height(spot.x, spot.z);
                hero.position = spot;
                PlayNpcGesture(npcEntry);
                CameraFollow(true);
                for (int i = 0; i < 10; i++)
                {
                    float dt = 1f / 30f;
                    time += dt;
                    TurnResidents(dt); UpdateV24Juice(dt); CameraFollow(false); DrawPlayStatus();
                    yield return null;
                }
            }
            Still(folder, "v24_npc_vivo");

            view.targetTexture = null;
            Debug.Log("POCKET V24 OK");
            Application.Quit();
        }

        // ---------- 8. Teste Automatizado v24 (-pdtest v24) ----------
        void TestV24(Action<bool, string> Check)
        {
            OpenBook(0);
            enemyAudioHookLog.Clear();
            recordEnemyAudioHooks = true;

            // 1. Entrada do Rei Esqueleto (Chefe) e do Carcereiro (Chefe menor)
            Vector3 c = hero.position + Vector3.forward * 4f;
            Spawn("rei", c, true);
            var king = foes.Find(f => f.boss && f.data.id == "rei");
            Check(king != null && king.auraRoot != null, "Rei Esqueleto nasce com aura persistente de chefe");
            Check(bossIntroRoot && bossIntroRoot.gameObject.activeSelf && bossIntroTitle.text.Contains("REI"),
                $"Banner de entrada do chefe exibido: '{bossIntroTitle?.text}'");
            Check(enemyAudioHookLog.Contains("rei:appear"), "Gancho de áudio disparado no aparecimento do Rei Esqueleto");

            Spawn("carcereiro", c + Vector3.right * 3f, false);
            var jailer = foes.Find(f => f.data.id == "carcereiro");
            Check(jailer != null && IsMiniBoss(jailer) && jailer.auraRoot != null, "Carcereiro reconhecido como chefe menor com aura");
            Check(enemyAudioHookLog.Contains("carcereiro:appear"), "Gancho de áudio disparado no aparecimento do Carcereiro");

            // 2. Poderes com aviso, carga, projétil e gancho de áudio
            Spawn("bruxa", c + Vector3.left * 3f, false);
            var witch = foes.Find(f => f.data.id == "bruxa");
            witch.aim = hero.position;
            StartWindup(witch);
            Attack(witch);
            Check(enemyBolts.Count > 0, $"Projétil com núcleo e rastro criado para poder da Bruxa ({enemyBolts.Count})");
            Check(enemyAudioHookLog.Any(h => h.StartsWith("bruxa:", StringComparison.Ordinal)), "Gancho de áudio da Bruxa disparado");

            king.aim = hero.position;
            BossAttack(king, king.body.position, Vector3.back, 10f);
            Check(enemyAudioHookLog.Any(h => h.StartsWith("rei:power:", StringComparison.Ordinal)), "Gancho de áudio de poder do chefe disparado");

            // 3. Reação de dano e morte dramática
            float hpBefore = jailer.hp;
            Damage(jailer, 15f);
            Check(jailer.hp < hpBefore && jailer.recoil > 0f, "Reação visual de recuo aplicada ao receber dano");
            Damage(jailer, jailer.hp + 999f);
            Check(enemyAudioHookLog.Contains("carcereiro:death"), "Gancho de áudio de morte do Carcereiro disparado");

            // 4. Proteção de cauda longa (1,5–4 s) contra rajada de sons curtos
            EnsureSfxVoices();
            AudioClip longClip = GetSfxClip(ResolveLote1Resource("king_appear"));
            Check(longClip != null && longClip.length >= 1.2f, $"Clipe longo carregado para teste de cauda ({longClip?.length:0.2f} s)");
            PlaySfx(ResolveLote1Resource("king_appear"), 1f, 1f, 1f, "test_long_tail", protectLongTail: true);
            int protectedIdx = -1;
            for (int i = 0; i < sfxVoices.Length; i++)
                if (sfxVoices[i].clip == longClip && sfxVoiceProtected[i]) { protectedIdx = i; break; }
            // Dispara 40 sons curtos seguidos para tentar roubar vozes
            for (int k = 0; k < 40; k++)
            {
                sfxClock += 0.1f;
                PlaySfx("ui_coin", 0.5f, 1f, 1f, "test_short_" + k, protectLongTail: false);
            }
            Check(protectedIdx >= 0 && sfxVoices[protectedIdx].clip == longClip && sfxVoiceProtected[protectedIdx],
                "Voz de cauda longa (1,5–4 s) preservada sem corte após rajada de 40 sons curtos");

            // 5. NPCs vivos (lista, olhar, gesto, ícone)
            Check(livingNpcs.Count > 0, $"NPCs vivos registrados na cena ({livingNpcs.Count})");
            if (livingNpcs.Count > 0)
            {
                var npc = livingNpcs[0];
                PlayNpcGesture(npc);
                Check(npc.gestureLeft > 0f && npc.bubbleRoot != null && npc.groundRing != null,
                    "NPC vivo possui gesto, anel de presença e ícone flutuante");
            }

            recordEnemyAudioHooks = false;
        }
    }
}
