using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // v16: layered URP ParticleSystem VFX above low-poly (procedural soft/ring/smoke/streak/slash textures,
    // HDR glow, trails, noise turbulence, distance-capped torch embers+smoke, combat sparks, heal/shield/water/dust).
    static class PocketVfxTex
    {
        static Texture2D ringTex, smokeTex, streakTex, slashTex;

        public static Texture2D Ring()
        {
            var pack = Resources.Load<Texture2D>("Pocket/VfxPack/circle_03");
            if (pack) return pack;
            if (ringTex) return ringTex;
            const int s = 128;
            ringTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PocketVfx_ring" };
            var px = new Color[s * s];
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float band = Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.11f, 2f));
                    float halo = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.24f, 2f)) * 0.45f;
                    float clip = Mathf.Clamp01((1f - r) * 8f);
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((band + halo) * clip));
                }
            ringTex.SetPixels(px); ringTex.Apply();
            return ringTex;
        }

        public static Texture2D SmokePuff()
        {
            var pack = Resources.Load<Texture2D>("Pocket/VfxPack/smoke_04");
            if (pack) return pack;
            if (smokeTex) return smokeTex;
            const int s = 128;
            smokeTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PocketVfx_smoke" };
            var px = new Color[s * s];
            float c = (s - 1) * 0.5f;
            Vector2[] lobes = { new(0, 0), new(-0.26f, 0.18f), new(0.28f, 0.12f), new(-0.14f, -0.26f), new(0.22f, -0.22f) };
            float[] radii = { 0.62f, 0.46f, 0.44f, 0.42f, 0.40f };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2((x - c) / c, (y - c) / c);
                    float a = 0f;
                    for (int i = 0; i < lobes.Length; i++)
                    {
                        float d = (p - lobes[i]).magnitude / radii[i];
                        float w = Mathf.Clamp01(1f - d);
                        a = Mathf.Max(a, w * w * (3f - 2f * w));
                    }
                    float n = 0.86f + 0.14f * Mathf.Sin(p.x * 9f + p.y * 7f) * Mathf.Cos(p.y * 11f - p.x * 5f);
                    float edge = Mathf.Clamp01((1f - p.magnitude) * 3f);
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * n * edge));
                }
            smokeTex.SetPixels(px); smokeTex.Apply();
            return smokeTex;
        }

        public static Texture2D Streak()
        {
            var pack = Resources.Load<Texture2D>("Pocket/VfxPack/spark_05");
            if (pack) return pack;
            if (streakTex) return streakTex;
            const int s = 64;
            streakTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PocketVfx_streak" };
            var px = new Color[s * s];
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = Mathf.Abs(x - c) / c;
                    float dy = Mathf.Abs(y - c) / c;
                    float core = Mathf.Clamp01(1f - dx * 2.4f) * Mathf.Clamp01(1f - dy);
                    float tail = Mathf.Clamp01(1f - dx * 1.3f) * Mathf.Clamp01(1f - dy * 0.92f) * 0.5f;
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(core * core + tail));
                }
            streakTex.SetPixels(px); streakTex.Apply();
            return streakTex;
        }

        // UV-mapped crescent gradient: u = along arc (fades at tips), v = radial (bright razor leading edge at v=1, soft trail at v=0)
        public static Texture2D SlashArc()
        {
            if (slashTex) return slashTex;
            const int w = 128, h = 64;
            slashTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PocketVfx_slash" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float edge = Mathf.Pow(v, 2.2f);
                float razor = Mathf.Exp(-Mathf.Pow((v - 0.90f) / 0.08f, 2f));
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float arcFade = Mathf.Sin(u * Mathf.PI);
                    float streak = 0.82f + 0.18f * Mathf.Sin(v * 26f + u * 8f);
                    float a = Mathf.Clamp01((edge * 0.65f + razor * 0.95f) * Mathf.Pow(arcFade, 0.7f) * streak);
                    float hot = Mathf.Lerp(0.78f, 1.35f, razor);
                    px[y * w + x] = new Color(hot, hot, hot, a);
                }
            }
            slashTex.SetPixels(px); slashTex.Apply();
            return slashTex;
        }
    }

    public sealed partial class PocketGame
    {
        GameObject heroShieldAura;
        ParticleSystem heroShieldSparks;
        Transform heroShieldRingA, heroShieldRingB;
        float footstepVfxClock, chargeTrailClock, dodgeTrailClock;

        void ResetV16Vfx()
        {
            heroShieldAura = null;
            heroShieldSparks = null;
            heroShieldRingA = heroShieldRingB = null;
            footstepVfxClock = chargeTrailClock = dodgeTrailClock = 0f;
        }

        ParticleSystem OneShotFx(string name, Vector3 pos, bool additive, Texture2D tex, float destroyAfter)
        {
            if (!world) return null;
            var ps = PocketFx.Make(name, world, pos, additive, tex);
            var main = ps.main;
            main.loop = false;
            main.duration = Mathf.Max(0.15f, destroyAfter * 0.6f);
            main.stopAction = ParticleSystemStopAction.Destroy;
            Destroy(ps.gameObject, destroyAfter + 0.25f);
            return ps;
        }

        // ---------- 1. Sword Slash Trail & Directional Hit Sparks ----------
        void VfxSlashTrail(Vector3 pos, Vector3 dir, float radius, float arcDeg, bool heavy)
        {
            if (!world) return;
            var ps = OneShotFx("VFX_RastroEspada", pos + Vector3.up * 0.95f, true, PocketVfxTex.Streak(), 0.55f);
            if (!ps) return;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, heavy ? 6.2f : 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, heavy ? 0.48f : 0.34f);
            main.startColor = heavy
                ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.42f, 1f), new Color(1f, 0.96f, 0.82f, 1f))
                : new ParticleSystem.MinMaxGradient(new Color(0.76f, 0.92f, 1f, 1f), new Color(1f, 0.97f, 0.88f, 1f));
            main.maxParticles = 28;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, heavy ? new Color(1f, 0.55f, 0.15f) : new Color(0.55f, 0.8f, 1f), 1f, 0.05f, 0.45f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 2.4f;
            r.velocityScale = 0.12f;

            Vector3 fwd = dir.sqrMagnitude > 0.001f ? Flat(dir).normalized : Vector3.forward;
            int count = heavy ? 16 : 10;
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                float a = (t - 0.5f) * arcDeg;
                Vector3 ray = Quaternion.Euler(0f, a, 0f) * fwd;
                Vector3 tangent = Vector3.Cross(Vector3.up, ray);
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + Vector3.up * 0.95f + ray * (radius * Random.Range(0.72f, 1.02f)),
                    velocity = (tangent * 2.8f + ray * 1.4f + Vector3.up * Random.Range(-0.4f, 0.9f)) * (heavy ? 1.25f : 1f)
                };
                ps.Emit(ep, 1);
            }
        }

        void VfxHitImpact(Vector3 pos, bool crit, bool isSkeleton)
        {
            if (!world) return;
            // Layer 1: bright hot core flash + expanding shockwave ring
            var ring = OneShotFx("VFX_ImpactoAnel", pos, true, PocketVfxTex.Ring(), 0.35f);
            if (ring)
            {
                var main = ring.main;
                main.startLifetime = crit ? 0.24f : 0.17f;
                main.startSpeed = 0f;
                main.startSize = crit ? 1.65f : 1.05f;
                main.startColor = crit ? new Color(1f, 0.86f, 0.28f, 1f) : new Color(1f, 0.92f, 0.72f, 0.92f);
                var sz = ring.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.35f, 0.92f), new Keyframe(1f, 1.25f)));
                var col = ring.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.3f);
                ring.Emit(1);
            }

            // Layer 2: directional stretched sparks with gravity
            var sparks = OneShotFx("VFX_ImpactoFaiscas", pos, true, PocketVfxTex.Streak(), 0.65f);
            if (sparks)
            {
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, crit ? 0.52f : 0.38f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, crit ? 8.2f : 6.0f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.11f, crit ? 0.24f : 0.17f);
                main.gravityModifier = 1.6f;
                main.startColor = crit
                    ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.58f, 0.14f))
                    : isSkeleton
                        ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.82f), new Color(1f, 0.68f, 0.28f))
                        : new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.35f), new Color(1f, 0.32f, 0.28f));
                var shape = sparks.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.18f;
                var col = sparks.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.04f, 0.5f);
                var sz = sparks.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
                var r = sparks.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 2.6f;
                r.velocityScale = 0.14f;
                sparks.Emit(crit ? 18 : 11);
            }
        }

        // ---------- 2. Special / Charge VFX ----------
        void VfxSpecialBurst(Vector3 pos, Color primary, Color accent, float radius = 2.6f)
        {
            if (!world) return;
            // Ground shockwave ring
            var ring = OneShotFx("VFX_EspecialAnel", pos + Vector3.up * 0.12f, true, PocketVfxTex.Ring(), 0.65f);
            if (ring)
            {
                var main = ring.main;
                main.startLifetime = 0.45f;
                main.startSpeed = 0f;
                main.startSize = radius * 1.9f;
                main.startColor = primary;
                var sz = ring.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.4f, 0.88f), new Keyframe(1f, 1.2f)));
                var col = ring.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(primary, accent, 1f, 0.05f, 0.4f);
                ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                ring.Emit(1);
            }

            // Rising radial pillar of glowing star sparks
            var pillar = OneShotFx("VFX_EspecialPilar", pos + Vector3.up * 0.3f, true, PocketFx.Spark(), 0.95f);
            if (pillar)
            {
                var main = pillar.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.82f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                main.startColor = new ParticleSystem.MinMaxGradient(primary, accent);
                main.gravityModifier = -0.35f;
                var shape = pillar.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 32f; shape.radius = radius * 0.35f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var col = pillar.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.08f, 0.55f);
                var sz = pillar.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
                pillar.Emit(24);
            }
        }

        void VfxChargeTrailTick(Vector3 pos, Vector3 dir)
        {
            if (!world) return;
            var ps = OneShotFx("VFX_InvestidaRastro", pos + Vector3.up * 0.85f, true, PocketVfxTex.Streak(), 0.45f);
            if (!ps) return;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.28f), new Color(1f, 0.48f, 0.14f));
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.45f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 3.0f;
            for (int i = 0; i < 4; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + Vector3.up * Random.Range(0.35f, 1.35f) + Random.insideUnitSphere * 0.35f,
                    velocity = -dir * Random.Range(2.5f, 5.0f) + Vector3.up * Random.Range(0.2f, 1.2f)
                };
                ps.Emit(ep, 1);
            }
        }

        // ---------- 3. Heal Orb Aura & Rising Heal Particles ----------
        void AttachOrbVfx(Transform pivot, bool shield)
        {
            if (!pivot) return;
            var ps = PocketFx.Make(shield ? "VFX_OrbeEscudo" : "VFX_OrbeCura", pivot, pivot.position, true, PocketFx.Spark());
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            main.startColor = shield
                ? new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.82f, 1f), new Color(0.8f, 0.96f, 1f))
                : new ParticleSystem.MinMaxGradient(new Color(1f, 0.36f, 0.45f), new Color(1f, 0.86f, 0.62f));
            main.gravityModifier = -0.18f;
            main.maxParticles = 14;
            var em = ps.emission; em.rateOverTime = 8f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.35f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.15f, 0.6f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            ps.Play();
        }

        void VfxHealBurst(Vector3 pos)
        {
            if (!world) return;
            // Layer 1: ground emerald-gold pulse ring
            var ring = OneShotFx("VFX_CuraAnel", pos + Vector3.up * 0.08f, true, PocketVfxTex.Ring(), 0.75f);
            if (ring)
            {
                var main = ring.main;
                main.startLifetime = 0.6f;
                main.startSpeed = 0f;
                main.startSize = 2.6f;
                main.startColor = new Color(0.42f, 1f, 0.62f, 0.95f);
                var sz = ring.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.45f, 0.95f), new Keyframe(1f, 1.25f)));
                var col = ring.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(new Color(0.42f, 1f, 0.62f), new Color(1f, 0.95f, 0.65f), 1f, 0.1f, 0.55f);
                ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                ring.Emit(1);
            }

            // Layer 2: rising healing motes & star glints swirling up around the hero
            var rise = OneShotFx("VFX_CuraSubindo", pos + Vector3.up * 0.25f, true, PocketFx.Spark(), 1.35f);
            if (rise)
            {
                var main = rise.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.30f, 0.56f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.38f, 1f, 0.58f), new Color(1f, 0.92f, 0.55f));
                main.maxParticles = 32;
                var shape = rise.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.85f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var vel = rise.velocityOverLifetime; vel.enabled = true;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);
                var col = rise.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.12f, 0.6f);
                var sz = rise.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
                rise.Emit(24);
            }
        }

        // ---------- 4. Shield Barrier Ring & Absorb/Block Flash ----------
        void UpdateShieldVfx(float dt)
        {
            if (!hero || !world) return;
            bool active = health > 0 && (orbShield > 0.01f || barrier > 0.01f || action == 2);
            if (!active)
            {
                if (heroShieldAura && heroShieldAura.activeSelf) heroShieldAura.SetActive(false);
                return;
            }
            if (!heroShieldAura)
            {
                heroShieldAura = new GameObject("VFX_BarreiraEscudo");
                heroShieldAura.transform.SetParent(hero, false);
                heroShieldAura.transform.localPosition = Vector3.up * 0.95f;

                var ringMat = PocketFx.Mat(true, PocketVfxTex.Ring(), "shield_aura");
                ringMat.SetColor("_BaseColor", new Color(0.32f, 0.78f, 1f, 0.85f));

                GameObject MakeRing(string n, Quaternion rot, float s)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    q.name = n;
                    Destroy(q.GetComponent<Collider>());
                    q.transform.SetParent(heroShieldAura.transform, false);
                    q.transform.localRotation = rot;
                    q.transform.localScale = Vector3.one * s;
                    var r = q.GetComponent<Renderer>();
                    r.sharedMaterial = ringMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    return q;
                }
                heroShieldRingA = MakeRing("AnelEscudoA", Quaternion.Euler(90f, 0f, 0f), 2.15f).transform;
                heroShieldRingB = MakeRing("AnelEscudoB", Quaternion.Euler(70f, 25f, 0f), 1.85f).transform;

                heroShieldSparks = PocketFx.Make("ParticulasEscudo", heroShieldAura.transform, heroShieldAura.transform.position, true, PocketFx.Spark());
                var main = heroShieldSparks.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.32f, 0.78f, 1f), new Color(0.82f, 0.96f, 1f));
                main.maxParticles = 18;
                var em = heroShieldSparks.emission; em.rateOverTime = 12f;
                var shape = heroShieldSparks.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.92f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var vel = heroShieldSparks.velocityOverLifetime; vel.enabled = true;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(2.6f);
                vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
                var col = heroShieldSparks.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.15f, 0.65f);
                heroShieldSparks.Play();
            }
            if (!heroShieldAura.activeSelf) heroShieldAura.SetActive(true);
            float pulse = 1f + Mathf.Sin(Time.time * 4.5f) * 0.05f;
            float blockBoost = action == 2 ? 1.12f : 1f;
            if (heroShieldRingA) { heroShieldRingA.Rotate(0f, 0f, 42f * dt, Space.Self); heroShieldRingA.localScale = Vector3.one * (2.15f * pulse * blockBoost); }
            if (heroShieldRingB) { heroShieldRingB.Rotate(0f, 0f, -64f * dt, Space.Self); heroShieldRingB.localScale = Vector3.one * (1.85f * (2f - pulse) * blockBoost); }
        }

        void VfxShieldAbsorb(Vector3 pos, bool perfectBlock)
        {
            if (!world) return;
            var ring = OneShotFx("VFX_EscudoAbsorve", pos + Vector3.up * 1.0f, true, PocketVfxTex.Ring(), 0.48f);
            if (ring)
            {
                var main = ring.main;
                main.startLifetime = 0.34f;
                main.startSpeed = 0f;
                main.startSize = perfectBlock ? 2.8f : 2.2f;
                main.startColor = perfectBlock ? new Color(0.65f, 0.95f, 1f, 1f) : new Color(0.32f, 0.76f, 1f, 0.95f);
                var sz = ring.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.35f, 0.95f), new Keyframe(1f, 1.25f)));
                var col = ring.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.4f);
                ring.Emit(1);
            }

            var sparks = OneShotFx("VFX_EscudoFaiscas", pos + Vector3.up * 1.0f, true, PocketVfxTex.Streak(), 0.58f);
            if (sparks)
            {
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.45f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, 6.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.85f, 1f), Color.white);
                var shape = sparks.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.4f;
                var col = sparks.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.5f);
                var r = sparks.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 2.4f;
                sparks.Emit(perfectBlock ? 20 : 14);
            }
        }

        // ---------- 5. Torch & Brazier Embers + Smoke ----------
        void BuildTorchVfx()
        {
            if (!world || torchFlameSpots.Count == 0) return;
            var root = new GameObject("VFX_Tochas").transform;
            root.SetParent(world, false);
            var placed = new List<Vector3>();
            Color emberA = Color.Lerp(TorchColor(), new Color(1f, 0.82f, 0.26f), 0.45f);
            Color emberB = new Color(1f, 0.36f, 0.08f);

            foreach (var spot in torchFlameSpots)
            {
                if (placed.Count >= 28) break;
                bool tooClose = false;
                for (int i = 0; i < placed.Count; i++)
                    if ((placed[i] - spot).sqrMagnitude < 5.5f * 5.5f) { tooClose = true; break; }
                if (tooClose) continue;
                placed.Add(spot);

                // Layer A: rising glowing embers with curl noise
                var embers = PocketFx.Make("Brasas", root, spot + Vector3.up * 0.08f, true, PocketFx.Spark());
                var emMain = embers.main;
                emMain.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
                emMain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
                emMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                emMain.startColor = new ParticleSystem.MinMaxGradient(emberA, emberB);
                emMain.gravityModifier = -0.14f;
                emMain.maxParticles = 10;
                emMain.prewarm = true;
                var emRate = embers.emission; emRate.rateOverTime = 4.5f;
                var emShape = embers.shape; emShape.enabled = true; emShape.shapeType = ParticleSystemShapeType.Sphere; emShape.radius = 0.14f;
                var emNoise = embers.noise; emNoise.enabled = true; emNoise.strength = 0.45f; emNoise.frequency = 1.6f;
                var emCol = embers.colorOverLifetime; emCol.enabled = true;
                emCol.color = PocketFx.Fade(emberA, emberB, 1f, 0.1f, 0.55f);
                var emSz = embers.sizeOverLifetime; emSz.enabled = true;
                emSz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
                embers.Play();

                // Layer B: soft rising smoke wisps above the flame
                var smoke = PocketFx.Make("Fumaca", root, spot + Vector3.up * 0.35f, false, PocketVfxTex.SmokePuff());
                var smMain = smoke.main;
                smMain.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
                smMain.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                smMain.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
                smMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                smMain.startColor = new Color(0.18f, 0.15f, 0.14f, 0.28f);
                smMain.gravityModifier = -0.08f;
                smMain.maxParticles = 6;
                smMain.prewarm = true;
                var smRate = smoke.emission; smRate.rateOverTime = 2.2f;
                var smShape = smoke.shape; smShape.enabled = true; smShape.shapeType = ParticleSystemShapeType.Cone; smShape.angle = 16f; smShape.radius = 0.10f;
                smShape.rotation = new Vector3(-90f, 0f, 0f);
                var smCol = smoke.colorOverLifetime; smCol.enabled = true;
                smCol.color = PocketFx.Fade(Color.white, 0.85f, 0.2f, 0.6f);
                var smSz = smoke.sizeOverLifetime; smSz.enabled = true;
                smSz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1.55f)));
                smoke.Play();
            }
        }

        // ---------- 6. Swamp Water Splashes & Ripples ----------
        void VfxWaterSplash(Vector3 pos, bool big = false)
        {
            if (!world) return;
            // Expanding water surface ripple ring
            var ring = OneShotFx("VFX_AguaOnda", pos + Vector3.up * 0.03f, false, PocketVfxTex.Ring(), 0.7f);
            if (ring)
            {
                var main = ring.main;
                main.startLifetime = big ? 0.62f : 0.45f;
                main.startSpeed = 0f;
                main.startSize = big ? 2.4f : 1.25f;
                main.startColor = new Color(0.72f, 0.96f, 0.88f, big ? 0.72f : 0.55f);
                var sz = ring.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(1f, 1.35f)));
                var col = ring.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.08f, 0.45f);
                ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                ring.Emit(1);
            }

            // Arcing water droplets
            var drops = OneShotFx("VFX_AguaRespingos", pos + Vector3.up * 0.08f, false, PocketVfxTex.Streak(), 0.65f);
            if (drops)
            {
                var main = drops.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.26f, big ? 0.52f : 0.38f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, big ? 4.8f : 3.0f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, big ? 0.18f : 0.13f);
                main.gravityModifier = 1.6f;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.68f, 0.94f, 0.86f, 0.88f), new Color(0.42f, 0.76f, 0.68f, 0.75f));
                var shape = drops.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 38f; shape.radius = big ? 0.42f : 0.2f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var col = drops.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.55f);
                var r = drops.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 1.8f;
                drops.Emit(big ? 16 : 7);
            }
        }

        // ---------- 7. Footstep Dust & Dodge Dust/Wind ----------
        Color BiomeDustColor() => selectedBook switch
        {
            0 => new Color(0.62f, 0.58f, 0.54f, 0.42f),
            1 => new Color(0.48f, 0.44f, 0.34f, 0.40f),
            2 => new Color(0.58f, 0.50f, 0.44f, 0.44f),
            3 => new Color(0.88f, 0.74f, 0.50f, 0.48f),
            4 => new Color(0.84f, 0.92f, 1.00f, 0.46f),
            5 => new Color(0.50f, 0.54f, 0.44f, 0.38f),
            6 => new Color(0.46f, 0.40f, 0.38f, 0.46f),
            _ => new Color(0.64f, 0.58f, 0.68f, 0.40f)
        };

        void VfxFootstepDust(Vector3 pos, Vector3 moveDir)
        {
            if (!world) return;
            var ps = OneShotFx("VFX_PoeiraPasso", pos + Vector3.up * 0.08f, false, PocketVfxTex.SmokePuff(), 0.55f);
            if (!ps) return;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.46f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = BiomeDustColor();
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.1f, 0.45f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.5f)));
            for (int i = 0; i < 3; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + Vector3.up * 0.08f + Random.insideUnitSphere * 0.16f,
                    velocity = -moveDir * 0.6f + Vector3.up * Random.Range(0.35f, 0.85f) + new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f))
                };
                ps.Emit(ep, 1);
            }
        }

        void VfxDodgeDust(Vector3 pos, Vector3 dir)
        {
            if (!world) return;
            // Puff cloud at launch
            var puff = OneShotFx("VFX_EsquivaPoeira", pos + Vector3.up * 0.15f, false, PocketVfxTex.SmokePuff(), 0.7f);
            if (puff)
            {
                var main = puff.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.36f, 0.60f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.36f, 0.68f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Color c = BiomeDustColor(); c.a = Mathf.Min(0.62f, c.a * 1.4f);
                main.startColor = c;
                var shape = puff.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.45f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var col = puff.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.08f, 0.45f);
                var sz = puff.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1.65f)));
                puff.Emit(10);
            }

            // Crisp wind-streak lines behind the dash
            var wind = OneShotFx("VFX_EsquivaVento", pos + Vector3.up * 0.7f, true, PocketVfxTex.Streak(), 0.42f);
            if (wind)
            {
                var main = wind.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.30f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
                main.startColor = new Color(0.86f, 0.92f, 1f, 0.75f);
                var col = wind.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.45f);
                var r = wind.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 3.2f;
                for (int i = 0; i < 6; i++)
                {
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = pos + Vector3.up * Random.Range(0.25f, 1.15f) + Random.insideUnitSphere * 0.35f,
                        velocity = -dir * Random.Range(3.2f, 6.0f)
                    };
                    wind.Emit(ep, 1);
                }
            }
        }

        // Called each frame from Update() for footsteps, water steps, dodge/charge trails, and persistent shield barrier.
        void UpdateV16Vfx(float dt)
        {
            UpdateShieldVfx(dt);
            if (!hero || health <= 0 || won) return;
            footstepVfxClock -= dt;
            chargeTrailClock -= dt;
            dodgeTrailClock -= dt;

            if (action == 4 && chargeTrailClock <= 0f)
            {
                chargeTrailClock = 0.055f;
                VfxChargeTrailTick(hero.position, dash);
            }
            if (action == 3 && dodgeTrailClock <= 0f)
            {
                dodgeTrailClock = 0.07f;
                if (HeroInSwampWater()) VfxWaterSplash(hero.position, big: false);
                else VfxFootstepDust(hero.position, dash);
            }
            if (action == 0 && moveInput > 0.2f && footstepVfxClock <= 0f)
            {
                bool wet = HeroInSwampWater();
                footstepVfxClock = wet ? 0.22f : 0.26f;
                if (wet) VfxWaterSplash(hero.position, big: false);
                else VfxFootstepDust(hero.position, forward);
            }
        }
    }
}
