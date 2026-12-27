using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // Magias automáticas: o herói escolhe 1 de 3 no começo da partida.
    // Cada efeito é montado em camadas: antecipação, núcleo, rastro, faíscas, luz, impacto e dissipação.
    public sealed partial class PocketGame
    {
        const int SpellBlade = 1, SpellStorm = 2, SpellGround = 3;
        const float StormEvery = 6f, StormWarmup = .5f, GroundEvery = 12f, GroundLasts = 4f, GroundRadius = 3.6f;

        // Salvos com a partida (ver BonusFields).
        int spell;
        float spellClock, solarLeft;

        static readonly BoonInfo[] SpellCatalog =
        {
            new BoonInfo {
                key = "brasa", title = "Espada de Brasa", category = "MAGIA AUTOMÁTICA",
                description = "Sua lâmina pega fogo. Cada golpe deixa o inimigo queimando por 3 s.",
                accentHex = "FF7A38"
            },
            new BoonInfo {
                key = "eco", title = "Tempestade Arcana", category = "MAGIA AUTOMÁTICA",
                description = "A cada 6 s, dispara 8 mísseis que perseguem os inimigos.",
                accentHex = "8F7BFF"
            },
            new BoonInfo {
                key = "sede", title = "Solo Sagrado", category = "MAGIA AUTOMÁTICA",
                description = "A cada 12 s, um círculo de luz dura 4 s: cura você e fere quem chegar perto.",
                accentHex = "FFD15C"
            }
        };

        class Missile
        {
            public Transform body;
            public ParticleSystem sparks;
            public Vector3 velocity;
            public Opponent target;
            public float age;
        }
        class BurnRig { public Opponent foe; public ParticleSystem flames, tongues, embers; }
        class Fading { public GameObject body; public Material material; public Color color; public float age, life, grow; }

        readonly List<Missile> missiles = new();
        readonly List<BurnRig> burnRigs = new();
        readonly List<Fading> fades = new();
        readonly Dictionary<Opponent, float> dotBank = new();
        float dotClock, groundTick, bladeClock, bladeFrom, bladeTo;
        Transform bladeOf, solarRoot, solarOuter, solarInner;
        Material solarDisc, solarRunes, solarRunesIn, solarCurtain, solarShade;
        ParticleSystem solarMotes, bladeFlames, bladeTongues, bladeEmbers, stormCharge;
        LineRenderer bladeCore;
        Light bladeLight, solarLight;

        static Texture2D runeTex, discTex, curtainTex;

        // Os objetos vivem em "world", que já foi destruído quando isto roda.
        void ResetSpells()
        {
            spell = 0; spellClock = solarLeft = 0;
            missiles.Clear(); burnRigs.Clear(); fades.Clear(); dotBank.Clear();
            dotClock = groundTick = bladeClock = 0;
            bladeOf = solarRoot = solarOuter = solarInner = null;
            solarMotes = bladeFlames = bladeTongues = bladeEmbers = stormCharge = null;
            bladeCore = null; bladeLight = solarLight = null;
        }

        void OfferSpells()
        {
            mode = 3; pendingChoices = new[] { -SpellBlade, -SpellStorm, -SpellGround };
            DrawBlessings(pendingChoices);
        }

        void ChooseSpell(int chosen)
        {
            spell = chosen; spellClock = chosen == SpellStorm ? 2.5f : 3f; solarLeft = 0; pendingChoices = null;
            mode = 1; BuildPlayUI(); Sfx("ui_upgrade_choice");
            var colour = Ink(SpellCatalog[chosen - 1].accentHex);
            SpellBurst(hero.position, colour, 2.6f);
        }

        float SpellPower => journal.Damage * journal.Magic;

        void UpdateSpells(float dt)
        {
            if (!hero || !world) return;
            UpdateFades(dt);
            UpdateMissiles(dt);
            if (spell == SpellBlade) UpdateBlade(dt);
            else if (spell == SpellStorm) UpdateStorm(dt);
            else if (spell == SpellGround) UpdateGround(dt);
            UpdateBurnRigs();
            dotClock -= dt;
            if (dotClock <= 0) FlushDots();
        }

        // Dano contínuo aparece somado, duas vezes por segundo, para a tela não virar uma sopa de números.
        void DotDamage(Opponent foe, float amount)
        {
            dotBank.TryGetValue(foe, out var sum);
            dotBank[foe] = sum + amount;
            Damage(foe, amount, true);
        }
        void FlushDots()
        {
            dotClock = .5f;
            foreach (var pair in dotBank)
                if (pair.Key.body && pair.Key.hp > 0)
                    PopNumber(pair.Key.body.position + Vector3.up * (1.6f * Mathf.Max(1, pair.Key.data.scale)) + new Vector3(Random.Range(-.3f, .3f), 0, 0),
                        pair.Value, spell == SpellGround ? Ink("FFE58A") : Ink("FF9A45"), .14f);
            dotBank.Clear();
        }

        bool FoeWithin(Vector3 from, float range)
        {
            foreach (var f in foes) if (f.hp > 0 && f.body && Distance(f.body.position, from) < range) return true;
            return false;
        }

        // ---------- peças comuns ----------
        Light SpellLight(Transform parent, Vector3 position, Color colour, float range, float intensity)
        {
            var go = new GameObject("LuzMagia");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point; light.color = colour; light.range = range; light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        Fading FadeQuad(Vector3 position, Texture2D texture, Color colour, float size, float life, float grow, bool flat = true)
        {
            var go = new GameObject("Clarao", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(world, false);
            go.transform.position = position;
            go.transform.rotation = flat ? Quaternion.identity : view.transform.rotation * Quaternion.Euler(-90, 0, 0);
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            var material = new Material(PocketFx.Mat(true, texture, "spellfade"));
            material.SetColor("_BaseColor", colour);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            var fading = new Fading { body = go, material = material, color = colour, life = life, grow = grow };
            fades.Add(fading);
            return fading;
        }

        static Mesh flatQuad;
        static Mesh FlatQuad()
        {
            if (flatQuad) return flatQuad;
            flatQuad = new Mesh
            {
                name = "PocketFlatQuad",
                vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            flatQuad.RecalculateNormals();
            return flatQuad;
        }

        void UpdateFades(float dt)
        {
            for (int i = fades.Count - 1; i >= 0; i--)
            {
                var f = fades[i]; f.age += dt;
                float t = f.age / f.life;
                if (t >= 1 || !f.body) { if (f.body) Destroy(f.body); Destroy(f.material); fades.RemoveAt(i); continue; }
                var c = f.color; c.a *= (1 - t) * (1 - t);
                f.material.SetColor("_BaseColor", c);
                f.body.transform.localScale *= 1 + f.grow * dt * (1 - t);
            }
        }

        ParticleSystem Stream(string name, string texture, Color from, Color to, float life, float size, float speed, float gravity, int max, bool additive = true)
        {
            var ps = PocketFx.Make(name, world, hero.position, additive, VfxPackTex(texture));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = gravity;
            main.maxParticles = max;
            var emission = ps.emission; emission.enabled = false;
            var colour = ps.colorOverLifetime; colour.enabled = true;
            colour.color = PocketFx.Fade(from, to, 1f, .08f, .5f);
            var shrink = ps.sizeOverLifetime; shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .45f), new Keyframe(.25f, 1f), new Keyframe(1, .1f)));
            ps.Play();
            return ps;
        }

        // Labaredas em pé: a textura é uma língua de fogo, então quase não gira.
        ParticleSystem Tongues(string name, float life, float size, int max)
        {
            var ps = Stream(name, "flame_05", new Color(1f, .92f, .5f), new Color(1f, .28f, .03f), life, size, .15f, -.4f, max);
            var main = ps.main; main.startRotation = new ParticleSystem.MinMaxCurve(-.25f, .25f);
            return ps;
        }

        void Puff(ParticleSystem ps, Vector3 position, Vector3 velocity, int count = 1)
        {
            if (!ps) return;
            ps.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity, applyShapeToPosition = false }, count);
        }

        // Clarão no chão, anel que se abre, faíscas e luz curta.
        void SpellBurst(Vector3 position, Color colour, float radius)
        {
            if (!world) return;
            var low = position + Vector3.up * .12f;
            FadeQuad(low, VfxPackTex("light_02"), colour * 1.6f, radius * 1.6f, .35f, 1.2f);
            FadeQuad(low + Vector3.up * .02f, PocketVfxTex.Ring(), colour * 2.2f, radius, .45f, 5f);
            var sparks = OneShotFx("VFX_MagiaFaiscas", position + Vector3.up * .8f, true, VfxPackTex("star_06"), 1f);
            if (sparks)
            {
                var main = sparks.main; main.maxParticles = 30; main.gravityModifier = .5f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.3f, .7f);
                for (int i = 0; i < 24; i++)
                {
                    var main2 = sparks.main;
                    main2.startSize = Random.Range(.15f, .42f);
                    main2.startColor = Color.Lerp(colour, Color.white, Random.value * .6f);
                    var away = Random.onUnitSphere; away.y = Mathf.Abs(away.y);
                    Puff(sparks, position + Vector3.up * .8f, away * Random.Range(2f, radius * 2.2f));
                }
            }
            var light = SpellLight(world, position + Vector3.up * 1.6f, colour, radius * 2.4f, 4.5f);
            Destroy(light.gameObject, .18f);
        }

        // ---------- 1. Espada de Brasa ----------
        void UpdateBlade(float dt)
        {
            var weapon = runWeapon;
            if (!weapon) return;
            if (bladeOf != weapon || !bladeFlames)
            {
                bladeOf = weapon;
                var bounds = weapon.childCount > 0 ? LocalBounds(weapon.GetChild(weapon.childCount - 1), weapon) : new Bounds(Vector3.up * .5f, Vector3.one);
                bladeFrom = Mathf.Lerp(0, bounds.max.y, .22f); bladeTo = bounds.max.y * 1.02f;
                if (!bladeFlames)
                {
                    bladeFlames = Stream("VFX_LaminaChamas", "fire_01", new Color(1f, .72f, .25f), new Color(.95f, .16f, .02f), .34f, .62f, .25f, -.45f, 70);
                    bladeTongues = Tongues("VFX_LaminaLinguas", .4f, 1.05f, 50);
                    bladeEmbers = Stream("VFX_LaminaBrasas", "star_04", new Color(1f, .8f, .3f), new Color(1f, .25f, .05f), .8f, .14f, .6f, -.12f, 40);
                    var go = new GameObject("VFX_LaminaNucleo"); go.transform.SetParent(world, false);
                    bladeCore = go.AddComponent<LineRenderer>();
                    bladeCore.material = PocketFx.Mat(true, PocketFx.SoftDot(), "bladecore");
                    bladeCore.positionCount = 3; bladeCore.numCapVertices = 4;
                    bladeCore.widthCurve = new AnimationCurve(new Keyframe(0, .2f), new Keyframe(.5f, .34f), new Keyframe(1, .08f));
                    bladeCore.startColor = new Color(1f, .62f, .18f, .95f); bladeCore.endColor = new Color(1f, .3f, .08f, .8f);
                    bladeCore.shadowCastingMode = ShadowCastingMode.Off;
                    bladeLight = SpellLight(world, hero.position, new Color(1f, .48f, .14f), 5.5f, 2.2f);
                }
            }
            Vector3 root = weapon.TransformPoint(0, bladeFrom, 0), tip = weapon.TransformPoint(0, bladeTo, 0);
            bladeCore.SetPosition(0, root); bladeCore.SetPosition(1, Vector3.Lerp(root, tip, .5f)); bladeCore.SetPosition(2, tip);
            bladeCore.widthMultiplier = 1 + Mathf.Sin(Time.time * 23) * .14f;
            bladeLight.transform.position = Vector3.Lerp(root, tip, .6f);
            bladeLight.intensity = 2.1f + Mathf.PerlinNoise(Time.time * 9, 0) * 1.2f;
            bladeClock += dt * 75;
            while (bladeClock >= 1)
            {
                bladeClock--;
                var at = Vector3.Lerp(root, tip, Random.value) + Random.insideUnitSphere * .05f;
                Puff(bladeFlames, at, Vector3.up * Random.Range(.2f, .8f));
                if (Random.value < .55f) Puff(bladeTongues, at + Vector3.up * .22f, Vector3.up * Random.Range(.5f, 1.2f));
                if (Random.value < .2f) Puff(bladeEmbers, at, Random.insideUnitSphere * .8f + Vector3.up * .7f);
            }
        }

        // Rastro de fogo no arco do golpe.
        void BladeSwing(float reach, float degrees)
        {
            SpawnSwoosh(hero.position, forward, reach * .98f, degrees, new Color(1f, .45f, .1f, .9f));
            var slash = slashes.Count > 0 ? slashes[slashes.Count - 1] : null;
            if (slash != null) { slash.color = new Color(2.4f, .85f, .2f, .95f); slash.material.SetColor("_BaseColor", slash.color); }
            var fire = OneShotFx("VFX_ArcoDeFogo", hero.position + Vector3.up, true, VfxPackTex("flame_05"), .9f);
            if (!fire) return;
            var main = fire.main; main.maxParticles = 40; main.gravityModifier = -.3f;
            var colour = fire.colorOverLifetime; colour.enabled = true;
            colour.color = PocketFx.Fade(new Color(1f, .9f, .45f), new Color(1f, .18f, .02f), 1f, .08f, .4f);
            var shrink = fire.sizeOverLifetime; shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, .15f));
            for (int i = 0; i < 30; i++)
            {
                var ray = Quaternion.Euler(0, Mathf.Lerp(-degrees * .5f, degrees * .5f, i / 29f), 0) * forward;
                main.startLifetime = Random.Range(.25f, .55f);
                main.startSize = Random.Range(.4f, .85f);
                main.startRotation = Random.Range(0, 6.28f);
                Puff(fire, hero.position + Vector3.up * Random.Range(.75f, 1.15f) + ray * reach * Random.Range(.65f, 1.02f), ray * 1.1f + Vector3.up * Random.Range(.2f, 1f));
            }
        }

        // Inimigo ardendo: labaredas no corpo, brasas subindo e o modelo tingido de laranja.
        void UpdateBurnRigs()
        {
            if (spell != SpellBlade) return;
            foreach (var f in foes)
            {
                if (f.hp <= 0 || f.burn <= 0 || !f.body || burnRigs.Exists(r => r.foe == f)) continue;
                burnRigs.Add(new BurnRig
                {
                    foe = f,
                    flames = Stream("VFX_Ardendo", "fire_01", new Color(1f, .65f, .2f), new Color(.9f, .12f, .02f), .5f, 1.1f, .2f, -.55f, 30),
                    tongues = Tongues("VFX_ArdendoLinguas", .55f, 1.9f, 30),
                    embers = Stream("VFX_ArdendoBrasas", "star_04", new Color(1f, .75f, .25f), new Color(.9f, .2f, .05f), .9f, .13f, .4f, -.2f, 20)
                });
            }
            for (int i = burnRigs.Count - 1; i >= 0; i--)
            {
                var r = burnRigs[i];
                if (r.foe.hp <= 0 || r.foe.burn <= 0 || !r.foe.body)
                {
                    foreach (var ps in new[] { r.flames, r.tongues, r.embers })
                        if (ps) { ps.Stop(); Destroy(ps.gameObject, 1f); }
                    burnRigs.RemoveAt(i); continue;
                }
                float size = Mathf.Max(1, r.foe.data.scale);
                if (Random.value < .6f)
                    Puff(r.flames, r.foe.body.position + new Vector3(Random.Range(-.4f, .4f), Random.Range(.3f, 1.4f), Random.Range(-.45f, .1f)) * size, Vector3.up * .5f);
                if (Random.value < .5f)
                    Puff(r.tongues, r.foe.body.position + new Vector3(Random.Range(-.5f, .5f), Random.Range(.6f, 1.6f), Random.Range(-.5f, -.2f)) * size, Vector3.up * .8f);
                if (Random.value < .16f)
                    Puff(r.embers, r.foe.body.position + Vector3.up * size, Random.insideUnitSphere * .7f + Vector3.up);
            }
        }

        // ---------- 2. Tempestade Arcana ----------
        void UpdateStorm(float dt)
        {
            spellClock -= dt;
            var chest = hero.position + Vector3.up * 1.3f;
            if (spellClock > StormWarmup) return;
            // Sem alvo, segura a carga em vez de gastar os mísseis no vazio.
            if (!FoeWithin(hero.position, 13f)) { spellClock = StormWarmup; return; }
            if (!stormCharge) stormCharge = Stream("VFX_Carga", "star_06", Color.white, new Color(.5f, .35f, 1f), .3f, .3f, 0, 0, 60);
            for (int i = 0; i < 2; i++)
            {
                var from = Random.onUnitSphere * 1.5f;
                Puff(stormCharge, chest + from, -from * 4.2f);
            }
            if (spellClock + dt > StormWarmup)
            {
                FadeQuad(hero.position + Vector3.up * .1f, RuneTexture(), new Color(1.2f, .8f, 2.8f, 1f), 3.2f, StormWarmup + .3f, -.6f);
                Sfx("status_freeze", .5f, 1.3f, 1.4f);
            }
            if (spellClock > 0) return;
            spellClock = StormEvery;
            LaunchStorm();
        }

        void LaunchStorm()
        {
            var chest = hero.position + Vector3.up * 1.4f;
            SpellBurst(hero.position, new Color(.55f, .4f, 1f), 2.2f);
            FadeQuad(chest, VfxPackTex("flare_01"), new Color(1.6f, 1.3f, 3f, 1f), 3.5f, .22f, 3f, false);
            Sfx("monster_witch_potion", .8f, 1.35f, 1.45f);
            shake = Mathf.Max(shake, .12f);
            var targets = foes.FindAll(f => f.hp > 0 && f.body);
            targets.Sort((a, b) => Distance(a.body.position, hero.position).CompareTo(Distance(b.body.position, hero.position)));
            for (int i = 0; i < 8; i++)
            {
                var out_ = Quaternion.Euler(0, i * 45 + 22.5f, 0) * forward;
                var go = new GameObject("MisselArcano");
                go.transform.SetParent(world, false);
                go.transform.position = chest + out_ * .5f;

                var trail = go.AddComponent<TrailRenderer>();
                trail.material = PocketFx.Mat(true, PocketFx.SoftDot(), "missiletrail");
                trail.time = .26f; trail.minVertexDistance = .08f; trail.numCapVertices = 3;
                trail.widthCurve = new AnimationCurve(new Keyframe(0, .42f), new Keyframe(1, 0));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(.85f, .9f, 1f), 0), new GradientColorKey(new Color(.55f, .35f, 1f), .3f), new GradientColorKey(new Color(.9f, .2f, .8f), 1) },
                    new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .4f), new GradientAlphaKey(0, 1) });
                trail.colorGradient = g;
                trail.shadowCastingMode = ShadowCastingMode.Off;

                // Núcleo branco dentro de um halo violeta, presos ao míssil.
                foreach (var (tex, size, tint) in new[] { ("light_02", 1.05f, new Color(.62f, .42f, 1f, .9f)), ("star_06", .55f, new Color(1f, .97f, 1f, 1f)) })
                {
                    var core = PocketFx.Make("Nucleo", go.transform, go.transform.position, true, VfxPackTex(tex));
                    var main = core.main; main.simulationSpace = ParticleSystemSimulationSpace.Local;
                    main.startSpeed = 0; main.startLifetime = 9f; main.startSize = size; main.startColor = tint; main.maxParticles = 1;
                    var emission = core.emission; emission.enabled = false;
                    core.Play();
                    core.Emit(1);
                }
                var sparks = Stream("VFX_MisselFaiscas", "star_04", new Color(.9f, .85f, 1f), new Color(.6f, .25f, 1f), .42f, .22f, .5f, .15f, 24);
                missiles.Add(new Missile
                {
                    body = go.transform, sparks = sparks,
                    velocity = out_ * 8f + Vector3.up * Random.Range(2f, 5f),
                    target = targets.Count > 0 ? targets[i % targets.Count] : null
                });
            }
        }

        void UpdateMissiles(float dt)
        {
            for (int i = missiles.Count - 1; i >= 0; i--)
            {
                var m = missiles[i];
                if (!m.body) { missiles.RemoveAt(i); continue; }
                m.age += dt;
                if (m.target == null || m.target.hp <= 0 || !m.target.body)
                {
                    float best = 14f; m.target = null;
                    foreach (var f in foes)
                        if (f.hp > 0 && f.body && Distance(f.body.position, m.body.position) < best) { best = Distance(f.body.position, m.body.position); m.target = f; }
                }
                var at = m.body.position;
                bool hit = false;
                if (m.target != null && m.age > .16f)
                {
                    var aim = m.target.body.position + Vector3.up * 1f;
                    var want = (aim - at).normalized * 17f;
                    m.velocity = Vector3.Lerp(m.velocity, want, 1 - Mathf.Exp(-(3f + m.age * 14f) * dt));
                    hit = (aim - at).sqrMagnitude < Mathf.Pow(.45f + m.velocity.magnitude * dt, 2);
                }
                at += m.velocity * dt;
                m.body.position = at;
                for (int p = 0; p < 2; p++) Puff(m.sparks, at - m.velocity * (dt * p * .5f), Random.insideUnitSphere);
                if (!hit && m.age < (m.target == null ? .8f : 2.4f)) continue;

                if (hit) Damage(m.target, SpellPower * .75f);
                SpellBurst(at - Vector3.up * .9f, new Color(.62f, .38f, 1f), 1.1f);
                FadeQuad(at, VfxPackTex("flare_01"), new Color(2.2f, 1.6f, 3.2f, 1f), 1.6f, .16f, 4f, false);
                var trail = m.body.GetComponent<TrailRenderer>();
                trail.emitting = false; trail.autodestruct = false;
                foreach (var core in m.body.GetComponentsInChildren<ParticleSystem>()) core.gameObject.SetActive(false);
                Destroy(m.body.gameObject, trail.time);
                if (m.sparks) Destroy(m.sparks.gameObject, .6f);
                missiles.RemoveAt(i);
            }
        }

        // ---------- 3. Solo Sagrado ----------
        void UpdateGround(float dt)
        {
            if (solarLeft <= 0)
            {
                if (solarRoot) DismissGround();
                spellClock -= dt;
                if (spellClock > 0) return;
                if (!FoeWithin(hero.position, 8f) && health >= MaxNow) { spellClock = 0; return; }
                spellClock = GroundEvery; solarLeft = GroundLasts; groundTick = .25f;
                SpellBurst(hero.position, new Color(1f, .78f, .25f), GroundRadius * .9f);
                Sfx("hero_heal", .9f, .85f, .9f);
            }
            if (!solarRoot) BuildGround();
            solarLeft -= dt;
            float age = GroundLasts - solarLeft;
            // Abre com um estalo, respira e some apagando.
            float open = Mathf.Clamp01(age / .35f);
            float scale = open < 1 ? 1 - Mathf.Pow(1 - open, 3) * .8f + Mathf.Sin(open * Mathf.PI) * .12f : 1 + Mathf.Sin(age * 5f) * .012f;
            float glow = Mathf.Clamp01(solarLeft / .5f) * Mathf.Clamp01(age / .15f);
            var feet = hero.position; feet.y = board.Height(feet.x, feet.z) + .07f;
            solarRoot.position = feet;
            solarRoot.localScale = new Vector3(scale, 1, scale);
            solarOuter.localRotation = Quaternion.Euler(0, age * 26, 0);
            solarInner.localRotation = Quaternion.Euler(0, -age * 44, 0);
            float pulse = .85f + .15f * Mathf.Sin(age * 7f);
            solarShade.SetColor("_BaseColor", new Color(.16f, .08f, 0, .5f * glow));
            solarDisc.SetColor("_BaseColor", new Color(1f, .7f, .18f, .34f * glow * pulse));
            solarRunes.SetColor("_BaseColor", new Color(2.6f, 1.75f, .5f, glow));
            solarRunesIn.SetColor("_BaseColor", new Color(2.2f, 1.9f, .9f, .8f * glow * pulse));
            solarCurtain.SetColor("_BaseColor", new Color(1.5f, 1f, .3f, .38f * glow * pulse));
            solarLight.intensity = 3f * glow * pulse;
            for (int i = 0; i < 2; i++)
            {
                if (Random.value > .7f) continue;
                var spot = Random.insideUnitCircle * GroundRadius * .95f;
                Puff(solarMotes, feet + new Vector3(spot.x, .1f, spot.y), Vector3.up * Random.Range(.7f, 2.2f));
            }
            groundTick -= dt;
            if (groundTick > 0) return;
            groundTick = .5f;
            float heal = Mathf.Min(MaxNow - health, MaxNow * .025f);
            if (heal > 0) { health += heal; PopNumber(hero.position + Vector3.up * 2.5f, heal, Ink("8CFF8A"), .16f); VfxHealBurst(hero.position); }
            foreach (var f in foes.ToArray())
            {
                if (f.hp <= 0 || !f.body || Distance(f.body.position, feet) > GroundRadius) continue;
                FadeQuad(f.body.position + Vector3.up * 1.4f, VfxPackTex("trace_05"), new Color(2.6f, 1.9f, .6f, 1f), 2.2f, .28f, 1.5f, false);
                DotDamage(f, SpellPower * .4f);
            }
        }

        void BuildGround()
        {
            solarRoot = new GameObject("VFX_SoloSagrado").transform;
            solarRoot.SetParent(world, false);
            Transform Layer(string name, float size, float height, Texture2D texture, bool additive, out Material material)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(solarRoot, false);
                go.transform.localPosition = Vector3.up * height;
                go.transform.localScale = new Vector3(size, 1, size);
                go.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
                material = new Material(PocketFx.Mat(additive, texture, "solo" + name));
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                return go.transform;
            }
            // A sombra escura por baixo dá contraste ao dourado em pisos claros.
            Layer("sombra", GroundRadius * 2.25f, 0, PocketFx.SoftDot(), false, out solarShade);
            Layer("disco", GroundRadius * 2.1f, .01f, DiscTexture(), true, out solarDisc);
            solarOuter = Layer("runas", GroundRadius * 2.05f, .02f, RuneTexture(), true, out solarRunes);
            solarInner = Layer("runasdentro", GroundRadius * 1.12f, .03f, RuneTexture(), true, out solarRunesIn);

            // Cortina de luz na borda.
            const int segments = 48;
            var vertices = new Vector3[(segments + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                var ray = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * GroundRadius * .96f;
                vertices[i * 2] = ray; vertices[i * 2 + 1] = ray + Vector3.up * 1.25f;
                uv[i * 2] = new Vector2(i / (float)segments, 0); uv[i * 2 + 1] = new Vector2(i / (float)segments, 1);
                if (i == segments) continue;
                int k = i * 6, v = i * 2;
                triangles[k] = v; triangles[k + 1] = v + 1; triangles[k + 2] = v + 3; triangles[k + 3] = v; triangles[k + 4] = v + 3; triangles[k + 5] = v + 2;
            }
            var wall = new GameObject("cortina", typeof(MeshFilter), typeof(MeshRenderer));
            wall.transform.SetParent(solarRoot, false);
            wall.GetComponent<MeshFilter>().sharedMesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles };
            solarCurtain = new Material(PocketFx.Mat(true, CurtainTexture(), "solocortina"));
            var wallRenderer = wall.GetComponent<MeshRenderer>();
            wallRenderer.sharedMaterial = solarCurtain; wallRenderer.shadowCastingMode = ShadowCastingMode.Off; wallRenderer.receiveShadows = false;

            if (!solarMotes) solarMotes = Stream("VFX_SoloPoeira", "star_04", new Color(1f, .97f, .72f), new Color(1f, .62f, .1f), 1.2f, .26f, 0, -.05f, 80);
            solarLight = SpellLight(solarRoot, solarRoot.position + Vector3.up * 1.8f, new Color(1f, .76f, .3f), 8f, 0);
        }

        void DismissGround()
        {
            var at = solarRoot.position;
            FadeQuad(at + Vector3.up * .08f, RuneTexture(), new Color(2f, 1.35f, .4f, .9f), GroundRadius * 2.05f, .45f, .5f);
            FadeQuad(at + Vector3.up * .1f, PocketVfxTex.Ring(), new Color(2f, 1.5f, .5f, .8f), GroundRadius * 2f, .4f, 1.2f);
            foreach (var renderer in solarRoot.GetComponentsInChildren<MeshRenderer>()) Destroy(renderer.sharedMaterial);
            var wall = solarRoot.Find("cortina");
            if (wall) Destroy(wall.GetComponent<MeshFilter>().sharedMesh);
            Destroy(solarRoot.gameObject);
            solarRoot = null; solarLight = null;
        }

        // ---------- morte com estouro ----------
        void VfxDeathBurst(Vector3 position, bool big)
        {
            var colour = book.theme == "pantano" ? new Color(.7f, .45f, .9f) : book.theme == "gelo" ? new Color(.55f, .8f, 1f) : new Color(1f, .72f, .42f);
            SpellBurst(position, colour, big ? 3.6f : 1.5f);
            var smoke = OneShotFx("VFX_MorteFumaca", position + Vector3.up * .5f, false, VfxPackTex("smoke_04"), 1.1f);
            if (!smoke) return;
            var main = smoke.main; main.maxParticles = 16;
            var fade = smoke.colorOverLifetime; fade.enabled = true;
            fade.color = PocketFx.Fade(Color.white, .75f, .08f, .3f);
            var grow = smoke.sizeOverLifetime; grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, .4f, 1, 1.3f));
            for (int i = 0; i < (big ? 14 : 8); i++)
            {
                var away = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward;
                main.startLifetime = Random.Range(.45f, .9f);
                main.startSize = Random.Range(.55f, 1.1f) * (big ? 1.8f : 1);
                main.startRotation = Random.Range(0, 6.28f);
                main.startColor = Color.Lerp(new Color(.22f, .17f, .25f), colour * .6f, Random.value * .6f);
                Puff(smoke, position + Vector3.up * .5f + away * .2f, away * Random.Range(.6f, 2f) + Vector3.up * Random.Range(.2f, 1.1f));
            }
        }

        // ---------- texturas próprias ----------
        static void Stroke(float[] alpha, int size, Vector2 a, Vector2 b, float width)
        {
            float half = width * size * .5f;
            a = (a * .5f + Vector2.one * .5f) * size; b = (b * .5f + Vector2.one * .5f) * size;
            int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - half - 3)), x1 = Mathf.Min(size - 1, (int)(Mathf.Max(a.x, b.x) + half + 3));
            int y0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - half - 3)), y1 = Mathf.Min(size - 1, (int)(Mathf.Max(a.y, b.y) + half + 3));
            var ab = b - a; float len = Mathf.Max(.0001f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x, y) - a;
                    float d = (p - ab * Mathf.Clamp01(Vector2.Dot(p, ab) / len)).magnitude;
                    float v = Mathf.Max(Mathf.Clamp01(half - d + .5f), Mathf.Clamp01(1 - (d - half) / 3f) * .3f);
                    if (v > alpha[y * size + x]) alpha[y * size + x] = v;
                }
        }

        static Texture2D FromAlpha(string name, float[] alpha, int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = name };
            var pixels = new Color32[alpha.Length];
            for (int i = 0; i < alpha.Length; i++) pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha[i]) * 255));
            tex.SetPixels32(pixels); tex.Apply();
            return tex;
        }

        static Texture2D RuneTexture()
        {
            if (runeTex) return runeTex;
            const int s = 512;
            var alpha = new float[s * s];
            static Vector2 Polar(float turn, float r) => new Vector2(Mathf.Cos(turn * Mathf.PI * 2), Mathf.Sin(turn * Mathf.PI * 2)) * r;
            void Circle(float r, float width) { for (int i = 0; i < 120; i++) Stroke(alpha, s, Polar(i / 120f, r), Polar((i + 1) / 120f, r), width); }
            Circle(.96f, .016f); Circle(.9f, .007f); Circle(.66f, .009f); Circle(.3f, .006f);
            // Dezesseis runas: traços ligando pontos de uma grade pequena, sempre as mesmas.
            var random = new System.Random(7);
            for (int rune = 0; rune < 16; rune++)
            {
                float turn = rune / 16f;
                Vector2 up = Polar(turn, 1), side = new Vector2(-up.y, up.x);
                Vector2 Point(int gx, int gy) => up * (.71f + gy * .05f) + side * ((gx - 1) * .042f);
                var last = Point(1, 0);
                Stroke(alpha, s, last, Point(1, 3), .012f);
                for (int i = 0; i < 3; i++)
                {
                    var next = Point(random.Next(3), random.Next(4));
                    Stroke(alpha, s, last, next, .011f);
                    last = next;
                }
                Stroke(alpha, s, Polar(turn + 1 / 32f, .9f), Polar(turn + 1 / 32f, .85f), .01f);
            }
            // Estrela de oito pontas no centro.
            for (int i = 0; i < 8; i++) Stroke(alpha, s, Polar(i / 8f, .66f), Polar((i + 3) / 8f, .66f), .007f);
            return runeTex = FromAlpha("PocketRunas", alpha, s, s);
        }

        static Texture2D DiscTexture()
        {
            if (discTex) return discTex;
            const int s = 128;
            var alpha = new float[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float r = new Vector2(x + .5f - s * .5f, y + .5f - s * .5f).magnitude / (s * .5f);
                    alpha[y * s + x] = r > 1 ? 0 : Mathf.Lerp(.25f, 1f, r * r * r) * Mathf.Clamp01((1 - r) * 14);
                }
            return discTex = FromAlpha("PocketDisco", alpha, s, s);
        }

        static Texture2D CurtainTexture()
        {
            if (curtainTex) return curtainTex;
            const int w = 256, h = 64;
            var alpha = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)(h - 1);
                    float rays = .55f + .45f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 23) * Mathf.Sin(u * Mathf.PI * 9 + 1));
                    alpha[y * w + x] = Mathf.Pow(1 - v, 2.2f) * rays;
                }
            curtainTex = FromAlpha("PocketCortina", alpha, w, h);
            curtainTex.wrapMode = TextureWrapMode.Repeat;
            return curtainTex;
        }
    }
}
