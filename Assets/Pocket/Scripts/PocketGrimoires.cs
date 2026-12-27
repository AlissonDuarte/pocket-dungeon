using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Grimórios ativos (inspirados no espírito de Frieren): 1 equipado por vez na tela do personagem/Arsenal,
    // ativado em combate por botão próprio no HUD (ou tecla R / L1), com recarga reduzida por Inteligência/Cajado.
    public sealed partial class PocketGame
    {
        float grimoireCd, grimoireCdMax, grimoireBarrierTime, grimoireBuffTime;
        bool touchGrimoire;

        sealed class ActiveFlowerField
        {
            public Transform root;
            public ParticleSystem petals;
            public Vector3 center;
            public float life, tick, radius;
        }
        sealed class ActiveLightEcho
        {
            public Transform root, ring;
            public ParticleSystem motes;
            public Vector3 position;
            public float life, shotTick;
        }
        sealed class ActiveChainBind
        {
            public Opponent foe;
            public LineRenderer[] lines;
            public GameObject root;
            public float life;
        }

        readonly List<ActiveFlowerField> flowerFields = new();
        readonly List<ActiveLightEcho> lightEchoes = new();
        readonly List<ActiveChainBind> chainBinds = new();
        Transform prismBarrierRoot;
        float buffTrailClock;

        void ResetActiveGrimoires()
        {
            grimoireCd = grimoireCdMax = grimoireBarrierTime = grimoireBuffTime = 0f;
            touchGrimoire = false;
            ResetSpellSlotCooldowns();
            SyncRunSpellSlots();
            flowerFields.Clear();
            lightEchoes.Clear();
            chainBinds.Clear();
            prismBarrierRoot = null;
            buffTrailClock = 0f;
        }

        bool CanCastGrimoire()
        {
            var g = RunGrimoireWare;
            return g != null && g.kind == GrimoireTab && grimoireCd <= 0f && toadTime <= 0f && hero && world;
        }

        void CastActiveGrimoire()
        {
            var g = RunGrimoireWare;
            if (g == null || g.kind != GrimoireTab || grimoireCd > 0f || !hero || !world) return;
            float baseCd = g.grimoireCd > 0f ? g.grimoireCd : 10f;
            grimoireCdMax = Mathf.Max(3.5f, baseCd * EffCooldownMult());
            grimoireCd = grimoireCdMax;
            CastGrimoireByKey(g.grimoireKey, g.name, Ink(g.tint));
        }

        void CastGrimoireByKey(string key, string displayName, Color tint)
        {
            if (string.IsNullOrEmpty(key) || !hero || !world) return;
            Vector3 aimDir = Aim(Vector3.zero, 9f);
            if (aimDir.sqrMagnitude > .01f)
            {
                forward = Flat(aimDir).normalized;
                hero.rotation = Quaternion.LookRotation(forward);
            }
            PlayHero("Use_Item", 1.35f, true);
            if (!string.IsNullOrEmpty(displayName)) Say(displayName + "!", 1.4f);

            switch (key)
            {
                case "lance": CastGrimoireLance(forward, tint); break;
                case "barrier": CastGrimoireBarrier(tint); break;
                case "flowers": CastGrimoireFlowers(tint); break;
                case "chains": CastGrimoireChains(tint); break;
                case "echo": CastGrimoireEcho(forward, tint); break;
                case "feather": CastGrimoireFeather(tint); break;
            }
        }

        // 1. Lança do Alvorecer: raio perfurante de luz azul-prateada em linha longa.
        void CastGrimoireLance(Vector3 dir, Color tint)
        {
            Sfx("hero_charge", .95f, 1.12f, 1.18f);
            Vector3 start = hero.position + Vector3.up * 1.02f;
            float len = 10.5f;
            Quaternion look = Quaternion.LookRotation(dir);
            Vector3 mid = start + dir * (len * .5f);

            // Círculo rúnico de conjuração na frente do herói + feixe em 4 camadas (gêmeo escuro + corpo ciano + núcleo branco + anéis).
            FadeOrientedQuad("AlvorecerSelo", start + dir * .75f, look * Quaternion.Euler(90f, 0f, 0f),
                new Vector3(2.4f, 1f, 2.4f), RuneTexture(), true, tint * 2.5f, .42f, 1.4f);
            FadeOrientedQuad("AlvorecerSombra", mid - Vector3.up * .06f, look,
                new Vector3(2.05f, 1f, len), SpearLanceTexture(), false, new Color(.02f, .06f, .16f, .88f), .46f, .25f);
            FadeOrientedQuad("AlvorecerFeixe", mid, look,
                new Vector3(1.55f, 1f, len * 1.04f), SpearLanceTexture(), true, tint * 2.65f, .38f, .35f);
            FadeOrientedQuad("AlvorecerNucleo", mid + Vector3.up * .03f, look,
                new Vector3(.62f, 1f, len * 1.06f), SpearLanceTexture(), true, new Color(2.85f, 2.95f, 3.1f, 1f), .24f, .40f);

            for (int k = 1; k <= 4; k++)
                FadeOrientedQuad("AlvorecerAnel", start + dir * (k * 2.2f), look * Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(1.4f + k * .22f, 1f, 1.4f + k * .22f), PocketVfxTex.Ring(), true, tint * 2.3f, .30f + k * .04f, 2.8f);

            FadeFlashLight(start + dir * 2.8f + Vector3.up * .4f, tint, 9.5f, 4.8f, .28f);
            shake = Mathf.Max(shake, .28f);

            float dmg = SpellPower * 2.6f;
            foreach (var foe in foes.ToArray())
            {
                if (foe.hp <= 0 || !foe.body) continue;
                Vector3 rel = Flat(foe.body.position - hero.position);
                float along = Vector3.Dot(rel, dir);
                if (along < -.4f || along > len + foe.data.radius) continue;
                float perp = (rel - dir * along).magnitude;
                if (perp > 1.35f + foe.data.radius) continue;
                Damage(foe, dmg, false, true);
                if (foe.hp > 0) foe.push = dir * (foe.boss ? 2.5f : 11.5f);
                SpellBurst(foe.body.position, tint, 1.6f);
            }
        }

        // 2. Muralha de Prisma: barreira hexagonal de cristal por 6 s que absorve e devolve dano.
        void CastGrimoireBarrier(Color tint)
        {
            Sfx("hero_shield", .95f, 1.02f, 1.08f);
            float shieldValue = 28f + EffAttr(4) * 4f;
            barrier = Mathf.Max(barrier, shieldValue);
            grimoireBarrierTime = 6f;

            if (prismBarrierRoot) Destroy(prismBarrierRoot.gameObject);
            prismBarrierRoot = new GameObject("VFX_MuralhaPrisma").transform;
            prismBarrierRoot.SetParent(world, false);
            prismBarrierRoot.position = hero.position;

            // 6 painéis hexagonais translúcidos em volta do herói + anel rúnico no piso.
            var hexMat = new Material(PocketFx.Mat(true, PocketVfxTex.Ring(), "prism_hex"));
            hexMat.SetColor("_BaseColor", new Color(.55f, 1.75f, 2.85f, .88f));
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f * Mathf.Deg2Rad;
                var panel = new GameObject("Hex_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                panel.transform.SetParent(prismBarrierRoot, false);
                panel.transform.localPosition = new Vector3(Mathf.Sin(ang) * 1.32f, 1.02f, Mathf.Cos(ang) * 1.32f);
                panel.transform.localRotation = Quaternion.Euler(90f, i * 60f, 0f);
                panel.transform.localScale = new Vector3(1.18f, 1f, 1.45f);
                panel.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
                var r = panel.GetComponent<MeshRenderer>();
                r.sharedMaterial = hexMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            SpellBurst(hero.position, tint, 2.8f);
            // Repulsão imediata de inimigos colados ao erguer a barreira.
            foreach (var foe in foes.ToArray())
            {
                if (foe.hp <= 0 || !foe.body) continue;
                Vector3 away = Flat(foe.body.position - hero.position);
                if (away.magnitude > 3.2f) continue;
                foe.push = (away.sqrMagnitude > .01f ? away.normalized : forward) * (foe.boss ? 2.5f : 10f);
                Damage(foe, SpellPower * .7f);
            }
        }

        // 3. Jardim das Flores: campo mágico de flores por 5 s que cura continuamente e limpa veneno/gelo.
        void CastGrimoireFlowers(Color tint)
        {
            Sfx("hero_heal", 1f, .98f, 1.04f);
            poison = chill = 0f;
            Vector3 center = hero.position;
            float radius = 3.6f;

            var root = new GameObject("VFX_JardimFlores").transform;
            root.SetParent(world, false);
            root.position = center;

            FadeQuad(center + Vector3.up * .08f, RuneTexture(), new Color(.48f, 2.25f, .96f, .92f), radius * 2.15f, 5.1f, .05f);
            FadeQuad(center + Vector3.up * .10f, PocketVfxTex.Ring(), new Color(.85f, 2.65f, 1.25f, .96f), radius * 1.95f, 5.0f, .04f);

            Color[] flowerColors = { Ink("FFB6D9"), Ink("FFE57A"), Ink("9EE8FF"), Ink("FFFFFF"), Ink("C7A6FF") };
            for (int i = 0; i < 18; i++)
            {
                float a = (i / 18f) * Mathf.PI * 2f + UnityEngine.Random.Range(-.15f, .15f);
                float d = UnityEngine.Random.Range(.7f, radius * .92f);
                var stem = Primitive(PrimitiveType.Cylinder, "FlorCabo", center + new Vector3(Mathf.Cos(a) * d, .16f, Mathf.Sin(a) * d),
                    new Vector3(.06f, .16f, .06f), Ink("48A858"), root);
                Primitive(PrimitiveType.Sphere, "FlorPetala", stem.transform.position + Vector3.up * .18f,
                    Vector3.one * UnityEngine.Random.Range(.22f, .34f), flowerColors[i % flowerColors.Length], root);
            }
            var petals = Stream("VFX_JardimPetalas", "star_04", new Color(1f, .88f, .96f), tint, 1.1f, .24f, .6f, -.25f, 45);
            flowerFields.Add(new ActiveFlowerField { root = root, petals = petals, center = center, life = 5f, tick = .1f, radius = radius });
            FadeFlashLight(center + Vector3.up * 1.4f, tint, 7.5f, 3.2f, .55f);
        }

        // 4. Correntes do Selo: correntes arcanas prendem inimigos por 2,8 s e aplicam +25% dano recebido.
        void CastGrimoireChains(Color tint)
        {
            Sfx("status_stun", .95f, .92f, 1.0f);
            Vector3 center = hero.position + forward * 3.0f;
            float radius = 4.4f;
            FadeQuad(center + Vector3.up * .10f, RuneTexture(), tint * 2.4f, radius * 2.0f, 2.8f, .08f);
            FadeQuad(center + Vector3.up * .12f, PocketVfxTex.Ring(), new Color(2.4f, 1.5f, 2.9f, .95f), radius * 1.7f, .55f, 2.4f);

            int bound = 0;
            foreach (var foe in foes.ToArray())
            {
                if (foe.hp <= 0 || !foe.body || Distance(foe.body.position, center) > radius + foe.data.radius) continue;
                bound++;
                float dur = foe.boss ? 1.4f : 2.8f;
                ApplyFoeStun(foe, dur);
                foe.broken = Mathf.Max(foe.broken, 4.5f);
                Damage(foe, SpellPower * .95f);
                if (foe.hp <= 0) continue;

                var root = new GameObject("VFX_CorrentesSelo");
                root.transform.SetParent(world, false);
                var lines = new LineRenderer[3];
                for (int k = 0; k < 3; k++)
                {
                    var lr = new GameObject("Corrente_" + k).AddComponent<LineRenderer>();
                    lr.transform.SetParent(root.transform, false);
                    lr.material = PocketFx.Mat(true, PocketFx.SoftDot(), "grimoire_chain");
                    lr.positionCount = 2;
                    lr.startWidth = .16f; lr.endWidth = .12f;
                    lr.startColor = tint * 2.2f; lr.endColor = new Color(2.6f, 2.1f, 2.9f, 1f);
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lines[k] = lr;
                }
                chainBinds.Add(new ActiveChainBind { foe = foe, lines = lines, root = root, life = dur });
            }
            if (bound == 0) SpellBurst(center, tint, 2.2f);
        }

        // 5. Eco de Luz: clone luminoso por 5 s que atrai inimigos próximos e dispara raios.
        void CastGrimoireEcho(Vector3 dir, Color tint)
        {
            Sfx("scene_bell_A", .88f, 1.15f, 1.25f);
            Vector3 spot = Move(hero.position, dir * 2.6f);
            var root = new GameObject("VFX_EcoDeLuz").transform;
            root.SetParent(world, false);
            root.position = spot;

            Primitive(PrimitiveType.Capsule, "EcoCorpo", spot + Vector3.up * 1.0f, new Vector3(.62f, .88f, .62f), tint, root);
            Primitive(PrimitiveType.Sphere, "EcoCabeca", spot + Vector3.up * 1.92f, Vector3.one * .48f, Color.white, root);
            var ring = AddHeadQuad(root, "EcoRuna", Vector3.up * .12f, Quaternion.identity, Vector3.one * 2.3f, RuneTexture(), true, tint * 2.3f).transform;
            SpellLight(root, spot + Vector3.up * 1.3f, tint, 6.2f, 3.0f);
            var motes = Stream("VFX_EcoMotes", "star_06", Color.white, tint, .75f, .24f, .7f, -.3f, 36);
            lightEchoes.Add(new ActiveLightEcho { root = root, ring = ring, motes = motes, position = spot, life = 5f, shotTick = .45f });
            SpellBurst(spot, tint, 2.0f);
        }

        // 6. Passo de Pluma: vento prateado por 5 s (+35% velocidade, +30% ataque e esquiva 2x mais rápida).
        void CastGrimoireFeather(Color tint)
        {
            Sfx("hero_dodge", 1f, 1.20f, 1.28f);
            grimoireBuffTime = 5f;
            dodgeDelay = 0f;
            SpellBurst(hero.position, tint, 2.5f);
            FadeQuad(hero.position + Vector3.up * .12f, RuneTexture(), tint * 2.3f, 3.0f, .55f, 1.8f);
        }

        void UpdateActiveGrimoires(float dt)
        {
            if (grimoireCd > 0f) grimoireCd = Mathf.Max(0f, grimoireCd - dt);

            if (grimoireBarrierTime > 0f)
            {
                grimoireBarrierTime -= dt;
                if (prismBarrierRoot)
                {
                    prismBarrierRoot.position = hero.position;
                    prismBarrierRoot.Rotate(0f, 48f * dt, 0f, Space.Self);
                }
                if (grimoireBarrierTime <= 0f && prismBarrierRoot)
                {
                    Destroy(prismBarrierRoot.gameObject);
                    prismBarrierRoot = null;
                }
            }

            if (grimoireBuffTime > 0f)
            {
                grimoireBuffTime -= dt;
                buffTrailClock += dt;
                if (buffTrailClock >= .10f)
                {
                    buffTrailClock = 0f;
                    FadeQuad(hero.position + Vector3.up * .12f, PocketVfxTex.Ring(), new Color(.55f, 2.45f, 2.05f, .75f), 1.2f, .26f, 2.2f);
                }
            }

            for (int i = flowerFields.Count - 1; i >= 0; i--)
            {
                var f = flowerFields[i];
                f.life -= dt; f.tick -= dt;
                if (UnityEngine.Random.value < dt * 16f)
                {
                    var p = f.center + Quaternion.Euler(0, UnityEngine.Random.value * 360f, 0) * Vector3.forward * UnityEngine.Random.Range(.3f, f.radius);
                    Puff(f.petals, p + Vector3.up * .35f, Vector3.up * UnityEngine.Random.Range(.6f, 1.5f));
                }
                if (f.tick <= 0f)
                {
                    f.tick = .75f;
                    if (Distance(hero.position, f.center) <= f.radius + .4f)
                    {
                        float heal = MaxNow * .055f + EffAttr(4) * 1.2f;
                        health = Mathf.Min(MaxNow, health + heal);
                        poison = chill = 0f;
                        VfxHealBurst(hero.position);
                    }
                    foreach (var foe in foes.ToArray())
                        if (foe.hp > 0 && foe.body && Distance(foe.body.position, f.center) <= f.radius + foe.data.radius)
                            ApplyFoeSlow(foe, 1.2f);
                }
                if (f.life > 0f) continue;
                if (f.petals) { f.petals.Stop(); Destroy(f.petals.gameObject, 1.2f); }
                if (f.root) Destroy(f.root.gameObject);
                flowerFields.RemoveAt(i);
            }

            for (int i = lightEchoes.Count - 1; i >= 0; i--)
            {
                var e = lightEchoes[i];
                e.life -= dt; e.shotTick -= dt;
                if (e.ring) e.ring.Rotate(0f, 95f * dt, 0f, Space.Self);
                if (UnityEngine.Random.value < dt * 14f)
                    Puff(e.motes, e.position + Vector3.up * UnityEngine.Random.Range(.4f, 1.8f), Vector3.up * .8f + UnityEngine.Random.insideUnitSphere * .4f);
                // Atrai suavemente inimigos próximos para o eco e dispara raios de luz.
                foreach (var foe in foes.ToArray())
                {
                    if (foe.hp <= 0 || !foe.body || foe.boss) continue;
                    var toEcho = Flat(e.position - foe.body.position);
                    if (toEcho.magnitude > 6.5f || toEcho.magnitude < 1.1f) continue;
                    foe.body.position = Move(foe.body.position, toEcho.normalized * dt * 1.4f);
                }
                if (e.shotTick <= 0f)
                {
                    e.shotTick = .95f;
                    var target = foes.Where(f => f.hp > 0 && f.body && Distance(f.body.position, e.position) <= 8f)
                        .OrderBy(f => Distance(f.body.position, e.position)).FirstOrDefault();
                    if (target != null)
                    {
                        Vector3 d = Flat(target.body.position - e.position).normalized;
                        Vector3 mid = Vector3.Lerp(e.position, target.body.position, .5f) + Vector3.up * 1.1f;
                        float dist = Mathf.Max(.8f, Distance(e.position, target.body.position));
                        FadeOrientedQuad("EcoRaio", mid, Quaternion.LookRotation(d), new Vector3(.65f, 1f, dist),
                            SpearLanceTexture(), true, new Color(2.6f, 2.2f, .85f, .96f), .22f, .25f);
                        Damage(target, SpellPower * .85f);
                    }
                }
                if (e.life > 0f) continue;
                SpellBurst(e.position, Ink("FFE07D"), 2.8f);
                foreach (var foe in foes.ToArray())
                    if (foe.hp > 0 && foe.body && Distance(foe.body.position, e.position) <= 3.2f + foe.data.radius)
                        Damage(foe, SpellPower * 1.3f);
                if (e.motes) { e.motes.Stop(); Destroy(e.motes.gameObject, .9f); }
                if (e.root) Destroy(e.root.gameObject);
                lightEchoes.RemoveAt(i);
            }

            for (int i = chainBinds.Count - 1; i >= 0; i--)
            {
                var c = chainBinds[i];
                c.life -= dt;
                if (c.life <= 0f || c.foe == null || c.foe.hp <= 0 || !c.foe.body)
                {
                    if (c.root) Destroy(c.root);
                    chainBinds.RemoveAt(i);
                    continue;
                }
                Vector3 target = c.foe.body.position + Vector3.up * .95f;
                for (int k = 0; k < c.lines.Length; k++)
                {
                    if (!c.lines[k]) continue;
                    float ang = (k * 120f + time * 40f) * Mathf.Deg2Rad;
                    Vector3 anchor = c.foe.body.position + new Vector3(Mathf.Cos(ang) * 1.45f, .06f, Mathf.Sin(ang) * 1.45f);
                    c.lines[k].SetPosition(0, anchor);
                    c.lines[k].SetPosition(1, target);
                }
            }
        }
    }
}
