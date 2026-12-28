using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Efeitos em combate dos 36 poderes, das melhorias e dos bônus de classe.
    public sealed partial class PocketGame
    {
        sealed class TreeZone
        {
            public float life, period, tick;
            public Action pulse, end;
            public Action<float> frame;
            public Transform root;
        }
        sealed class TreeShot
        {
            public Transform body;
            public Vector3 direction;
            public float speed, life, damage;
            public bool pierce, homing;
            public Color color;
            public string kind;
            public float size, age, emit;
            public Transform spin;
            public Action<Opponent> onHit;
            public Action<Vector3> onEnd;
            public readonly HashSet<Opponent> hit = new();
        }
        sealed class TreeBleed { public Opponent foe; public float time, perSecond, tick; public Color color; }

        readonly List<TreeZone> treeZones = new();
        readonly List<TreeShot> treeShots = new();
        readonly List<TreeBleed> treeBleeds = new();
        float guardTime, guardReduce, guardReflect, glacialTime, avatarTime;
        int teimosiaArea = int.MinValue;
        Vector3 avatarScale;

        PocketTree.Bonus treeBonus;
        string[] treeBonusBuild;
        int treeBonusLevel;

        // Passivas dos atributos; recalculadas quando a build ou os atributos mudam.
        PocketTree.Bonus TreeStats
        {
            get
            {
                if (journal == null) return default;
                int key = 17;
                for (int n = 0; n < PocketTree.AttrCount; n++) key = key * 31 + EffAttr(n);
                if (treeBonusBuild != journal.build || treeBonusLevel != key)
                {
                    treeBonusBuild = journal.build; treeBonusLevel = key;
                    treeBonus = PocketTree.Passives(EffAttrs());
                }
                return treeBonus;
            }
        }

        // Escala de cada grimório pelo atributo da sua escola.
        float SchoolMult(PocketTree.School school) => school switch
        {
            PocketTree.School.Physical => Scale(PocketTree.For) / EffMagic(),
            PocketTree.School.Fire => Scale(PocketTree.Fog),
            PocketTree.School.Ice => Scale(PocketTree.Gel),
            PocketTree.School.Shadow => Scale(PocketTree.Som),
            PocketTree.School.Lightning or PocketTree.School.Nature => Scale(PocketTree.Nat),
            _ => 1f
        };

        float TreeDamageMult => avatarTime > 0 ? 1.4f : 1f;
        float TreeMoveMult => avatarTime > 0 ? 1.15f : 1f;

        void ResetTreePowers()
        {
            foreach (var z in treeZones) if (z.root) Destroy(z.root.gameObject);
            foreach (var s in treeShots) if (s.body) Destroy(s.body.gameObject);
            treeZones.Clear(); treeShots.Clear(); treeBleeds.Clear();
            if (avatarTime > 0 && hero) hero.localScale = avatarScale;
            guardTime = guardReduce = guardReflect = glacialTime = avatarTime = 0;
            teimosiaArea = int.MinValue;
        }

        float TreeCooldown(SpellEntry entry) => entry.baseCd * (1f - TreeStats.cooldown);

        static Color Hdr(string hex, float boost = 2.2f) { var c = Ink(hex) * boost; c.a = .95f; return c; }

        List<Opponent> FoesNear(Vector3 centre, float radius) =>
            foes.Where(f => f.hp > 0 && f.body && Distance(f.body.position, centre) <= radius + f.data.radius).ToList();

        Opponent FoeNearest(Vector3 from, float range, ICollection<Opponent> skip = null) =>
            foes.Where(f => f.hp > 0 && f.body && Distance(f.body.position, from) <= range && (skip == null || !skip.Contains(f)))
                .OrderBy(f => Distance(f.body.position, from)).FirstOrDefault();

        void Restore(float fraction)
            => health = Mathf.Min(MaxNow, health + MaxNow * fraction * (1f + TreeStats.healing));

        void TreeHeal(float fraction)
        {
            Restore(fraction);
            VfxHealBurst(hero.position);
            Sfx("hero_heal", .9f, .98f, 1.05f);
        }

        void Shield(float fraction, string style = null)
        {
            if (style != null) shieldStyle = style;
            barrier = Mathf.Max(barrier, MaxNow * fraction);
            VfxShieldAbsorb(hero.position, perfectBlock: false);
        }

        void Bleed(Opponent foe, float seconds, float perSecond, Color color)
        {
            if (foe == null || foe.hp <= 0) return;
            var old = treeBleeds.Find(b => b.foe == foe && b.color == color);
            if (old == null) treeBleeds.Add(old = new TreeBleed { foe = foe, color = color });
            old.time = Mathf.Max(old.time, seconds);
            old.perSecond = Mathf.Max(old.perSecond, perSecond);
        }

        TreeZone Zone(float life, float period, Action pulse, Action<float> frame = null, Action end = null, Transform root = null)
        {
            var zone = new TreeZone { life = life, period = period, pulse = pulse, frame = frame, end = end, root = root };
            treeZones.Add(zone);
            return zone;
        }

        // Executa "times" vezes, uma a cada "period" segundos, a primeira já.
        void Repeat(int times, float period, Action<int> step)
        {
            int n = 0;
            step(n++);
            if (times > 1) Zone(period * (times - 1) + period * .5f, period, () => { if (n < times) step(n++); });
        }

        Transform Marker(string name, Vector3 at, Color colour, float size, bool light = true)
        {
            var root = new GameObject("VFX_" + name).transform;
            root.SetParent(world, false);
            root.position = at;
            if (size > 0) Primitive(PrimitiveType.Sphere, name, at, Vector3.one * size, colour, root);
            if (light) SpellLight(root, at, colour, 4.5f, 2.4f);
            return root;
        }

        TreeShot Bolt(Vector3 direction, float damage, Color color, float size = .34f, float speed = 15f, bool pierce = false, bool homing = false, Vector3? from = null, string kind = null)
        {
            var origin = (from ?? hero.position) + Vector3.up * 1.05f;
            var shot = new TreeShot
            {
                body = Marker("Disparo", origin, color, kind == null ? size : 0, kind == null), kind = kind, size = size, direction = Flat(direction).normalized, speed = speed,
                life = 1.1f, damage = damage, pierce = pierce, homing = homing, color = color
            };
            if (kind != null)
            {
                DressShot(shot);
                // Os mísseis saem em leque: com luz própria em cada um a tela estoura em branco.
                if (kind != "arcane")
                {
                    var glow = color / Mathf.Max(1f, color.maxColorComponent); glow.a = 1f;
                    SpellLight(shot.body, origin, glow, 3.5f, 1.6f);
                }
            }
            treeShots.Add(shot);
            return shot;
        }

        void Ring(Vector3 centre, Texture2D mark, Color color, float radius, float life = .45f, float grow = 1.6f)
        {
            FadeQuad(centre + Vector3.up * .1f, PocketVfxTex.Ring(), color, radius * 1.7f, life, grow);
            FadeQuad(centre + Vector3.up * .08f, mark, color * .8f, radius * 1.5f, life * 1.3f, .2f);
        }

        void Beam(Vector3 from, Vector3 to, Color color, float width, float life = .24f)
        {
            var delta = Flat(to - from);
            if (delta.sqrMagnitude < .01f) return;
            var mid = Vector3.Lerp(from, to, .5f) + Vector3.up * 1.05f;
            var look = Quaternion.LookRotation(delta.normalized);
            FadeOrientedQuad("Raio", mid, look, new Vector3(width, 1f, delta.magnitude), SpearLanceTexture(), true, color, life, .3f);
            FadeOrientedQuad("RaioNucleo", mid + Vector3.up * .03f, look, new Vector3(width * .35f, 1f, delta.magnitude),
                SpearLanceTexture(), true, new Color(2.8f, 2.9f, 3f, 1f), life * .7f, .3f);
        }

        void Chain(Vector3 from, Opponent first, int jumps, float damage, Color color, float stun = 0)
        {
            var done = new HashSet<Opponent>();
            var target = first;
            for (int i = 0; i < jumps && target != null; i++)
            {
                done.Add(target);
                var at = target.body.position;
                Zap(from + Vector3.up, at + Vector3.up, color);
                SpellBurst(at, color, 1.1f);
                PlaySfx("Lote3/raio_impacto", i == 0 ? 0.88f : 0.62f, 0.96f, 1.08f, protectLongTail: true);
                Damage(target, damage);
                var next = FoeNearest(at, 6f, done);
                if (stun > 0) ApplyFoeStun(target, target.boss ? stun * .4f : stun);
                from = at; target = next;
            }
        }

        void Spin(float radius, float damage, Color color)
        {
            VfxWeaponArc(Kind, radius, 360f, true);
            Ring(hero.position, SlashTex(), color, radius, .3f, 2.2f);
            foreach (var foe in FoesNear(hero.position, radius)) Damage(foe, damage);
            shake = Mathf.Max(shake, .18f);
        }

        void Pull(Vector3 centre, float radius, float strength)
        {
            foreach (var foe in FoesNear(centre, radius))
            {
                if (foe.boss) continue;
                var toward = Flat(centre - foe.body.position);
                if (toward.magnitude > 1.2f) foe.push = toward.normalized * strength;
            }
        }

        void Meteor(Vector3 at, float radius, float damage)
        {
            Schedule(at, forward, radius, 0, .65f, damage, true, false);
            var rock = MeteorRock(at + new Vector3(2.5f, 9f, 1f), radius * .5f);
            var from = rock.position;
            float t = 0, puff = 0;
            Zone(.65f, 0, null, dt =>
            {
                t += dt; puff -= dt;
                if (!rock) return;
                rock.position = Vector3.Lerp(from, at + Vector3.up * .3f, t / .65f);
                rock.GetChild(0).Rotate(300f * dt, 100f * dt, 0);
                if (puff > 0) return;
                puff = .035f;
                MeteorFire(rock.position, radius * .5f, (from - at).normalized, 2);
            }, () =>
            {
                FireBurst(at + Vector3.up * .5f, radius * .9f);
                Debris(at + Vector3.up * .4f, RockMesh(true, 5), 6, 4f, radius * .14f);
                shake = Mathf.Max(shake, .25f);
            }, rock);
        }

        // Golpe em leque à frente do herói.
        List<Opponent> Cone(float radius, float degrees, float damage, Color color, bool crit = false, Texture2D mark = null)
        {
            VfxWeaponArc(Kind, radius, degrees, true);
            Ring(hero.position + forward * radius * .5f, mark ? mark : SlashTex(), color, radius * .6f, .35f);
            var hit = FoesNear(hero.position, radius)
                .Where(f => Vector3.Angle(forward, Flat(f.body.position - hero.position)) <= degrees * .5f + 12f).ToList();
            foreach (var foe in hit) Damage(foe, damage, false, crit);
            shake = Mathf.Max(shake, .18f);
            return hit;
        }

        void Blast(Vector3 at, float radius, float damage, Color color, Action<Opponent> each = null, Texture2D mark = null)
        {
            SpellBurst(at, color, radius * 1.3f); Ring(at, mark ? mark : ImpactTex(), color * 2.2f, radius, .45f);
            shake = Mathf.Max(shake, .22f);
            foreach (var foe in FoesNear(at, radius)) { Damage(foe, damage); each?.Invoke(foe); }
        }

        void Lightning(Vector3 at, Color color)
        {
            Zap(at + new Vector3(.6f, 6.5f, .2f), at + Vector3.up * .2f, color, .3f, .26f);
            Zap(at + new Vector3(-.45f, 5.2f, -.3f), at + Vector3.up * .35f, color, .14f, .18f);
            Ring(at, ImpactTex(), color * 1.9f, 1.7f, .32f, 2.2f);
            FadeFlashLight(at + Vector3.up * 1.3f, Ink("9EE8FF"), 9.5f, 5.2f, .22f);
            ElectricSparks(at + Vector3.up * .4f, 14, 5.5f);
            SpellBurst(at, color, 1.4f);
        }

        // Avanço em passos curtos: nunca atravessa parede nem cai em buraco.
        void Leap(float distance)
        {
            var at = hero.position;
            for (int i = 0; i < Mathf.CeilToInt(distance / .45f); i++)
            {
                var next = Move(at, forward * .45f);
                if (next == at) break;
                at = next;
            }
            hero.position = at;
        }

        Vector3 AimSpot(float range, float fallback)
        {
            var target = FoeNearest(hero.position, range);
            return target != null ? target.body.position : hero.position + forward * fallback;
        }

        // Totem plantado no chão: queima os inimigos ou cura o herói.
        void Totem(Color color, float life, bool heals, float side = 0, float power = 1f)
        {
            var at = Move(hero.position, Quaternion.Euler(0, side, 0) * forward * 1.6f);
            var root = Marker("Totem", at + Vector3.up * 1.4f, color, .6f);
            Primitive(PrimitiveType.Cube, "Poste", at + Vector3.up * .55f, new Vector3(.28f, 1.1f, .28f), color * .5f, root);
            float radius = heals ? 3.5f : 3.2f;
            Zone(life, .5f, () =>
            {
                FadeQuad(at + Vector3.up * .1f, PocketVfxTex.Ring(), color * 2f, radius * 1.9f, .5f, .3f);
                if (heals) { if (Distance(hero.position, at) <= radius) Restore(.018f * power); return; }
                foreach (var foe in FoesNear(at, radius))
                {
                    Beam(root.position - Vector3.up * 1.4f, foe.body.position, color * 2f, .3f, .15f);
                    Damage(foe, SpellPower * .5f * Scale(PocketTree.Fog), true);
                    ApplyFoeBurn(foe, 1f);
                }
            }, null, null, root);
        }

        // Lobo espiritual: caça o inimigo mais próximo por alguns segundos.
        void SpiritWolf(float life, float side, float bite = .55f)
        {
            var root = new GameObject("VFX_Lobo").transform;
            root.SetParent(world, false);
            root.position = Move(hero.position, Quaternion.Euler(0, side, 0) * forward * 1.3f);
            var model = NativeModel("res://assets/worlds/wolf.glb", root.position, root, .8f, 0);
            if (model) SetupCharacterAnim(model);
            else Primitive(PrimitiveType.Sphere, "Espírito", root.position + Vector3.up * .7f, Vector3.one * .8f, Ink("5FD8FF"), root);
            SpellLight(root, root.position + Vector3.up, Ink("5FD8FF"), 4f, 2.2f);
            SpellBurst(root.position, Ink("5FD8FF"), 2.2f);
            float glow = 0;
            Zone(life, .6f, () =>
            {
                var foe = FoeNearest(root.position, 1.4f);
                if (foe == null) return;
                FadeQuad(foe.body.position + Vector3.up, PocketFx.SoftDot(), Hdr("8FE6FF"), 1.4f, .2f, 1f);
                Damage(foe, SpellPower * bite * Scale(PocketTree.Nat));
            }, dt =>
            {
                if (!root) return;
                var target = FoeNearest(root.position, 10f);
                var goal = target != null ? target.body.position : hero.position;
                var toward = Flat(goal - root.position);
                if (toward.sqrMagnitude > .01f) root.rotation = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(toward.normalized), dt * 12f);
                if (toward.magnitude > (target != null ? 1f : 2f)) root.position = Move(root.position, toward.normalized * (6.5f * dt));
                if ((glow -= dt) > 0) return;
                glow = .08f;
                FadeQuad(root.position + Vector3.up * .6f, PocketFx.SoftDot(), Hdr("5FD8FF", 1.4f), 1.1f, .35f, -.4f);
            }, () => { if (root) SpellBurst(root.position, Ink("5FD8FF"), 1.8f); }, root);
        }

        void CastTreePower(SpellEntry entry, Vector3 move)
        {
            var aim = Aim(move, 10f);
            if (aim.sqrMagnitude > .01f)
            {
                forward = Flat(aim).normalized;
                hero.rotation = Quaternion.LookRotation(forward);
            }
            PlayHero("Use_Item", 1.5f, true);
            int node = int.Parse(entry.id.Substring(2));
            var power = PocketTree.All[node];
            int path = TreeState.path[node];
            var tint = Hdr(entry.tint);
            CastPower(power.id, path, tint);
            var stats = TreeStats;
            if (stats.echo > 0 && power.id != "avatar" && power.id != "servo" && UnityEngine.Random.value < stats.echo)
                Zone(.5f, 0, null, null, () => CastPower(power.id, path, tint));
            if (stats.castBarrier > 0) Shield(stats.castBarrier);
            if (stats.castHeal > 0) Restore(stats.castHeal);
            if (EffAttr(PocketTree.Int) >= PocketTree.FirstPassive) special = Mathf.Min(100, special + 10);
        }

        void CastPower(string power, int path, Color color)
        {
            bool a = path == 1, b = path == 2;
            var centre = hero.position;
            float SpellPower = this.SpellPower * SchoolMult(PocketTree.All[PocketTree.Index(power)].school);
            float sp = SpellPower;
            var blood = Ink("E0525A");
            var ice = Hdr("9ADCFF");
            var flame = Hdr("FF7A2A");
            var arc = Hdr("B9A8FF", 2.4f);
            var bolt = Hdr("8FE6FF");
            var water = Hdr("5FD8FF");
            var shade = Hdr("7A3FD0");
            switch (power)
            {
                // ---------- Sombra ----------
                case "toque":
                {
                    Sfx("hero_charge", .7f, .62f, .7f);
                    for (int i = b ? -1 : 0; i <= (b ? 1 : 0); i++)
                    {
                        var shot = Bolt(Quaternion.Euler(0, i * 18f, 0) * forward, sp * (b ? 1.3f : 2.4f), shade, .6f, 12f, false, true, null, "shadow");
                        shot.onHit = foe =>
                        {
                            Restore(a ? .08f : .04f);
                            if (foe.body) SoulReturn(foe.body.position);
                            if (foe.body) SpellBurst(foe.body.position, Ink("B07CF0"), 1.4f);
                        };
                    }
                    break;
                }
                case "maldicao":
                {
                    Sfx("hero_charge", .9f, .5f, .56f);
                    var near = FoeNearest(centre, 9f);
                    var spot = near != null ? near.body.position : Move(centre, forward * 4f);
                    FadeQuad(spot + Vector3.up * .08f, PocketVfxTex.Ring(), Hdr("B07CF0", 2.2f), 8f, .9f, .25f);
                    FadeQuad(spot + Vector3.up * .12f, PocketFx.SoftDot(), shade, 7f, 1.2f, .2f);
                    SpellBurst(spot, Ink("B07CF0"), 3.4f);
                    foreach (var foe in FoesNear(spot, 3.8f))
                    {
                        foe.curse = 7f;
                        Damage(foe, sp * .8f);
                        if (foe.hp <= 0) continue;
                        if (a) Bleed(foe, 6f, sp * .3f, Ink("B07CF0"));
                        if (b) ApplyFoeSlow(foe, 6f);
                    }
                    break;
                }
                case "passo":
                {
                    Sfx("hero_charge", .8f, 1.6f, 1.75f);
                    SpellBurst(centre, Ink("4A2A6E"), 2.4f);
                    invincible = Mathf.Max(invincible, .7f);
                    var target = FoeNearest(centre, 9f);
                    if (target == null) { Leap(4f); break; }
                    StepBehind(target);
                    Beam(centre, hero.position, shade, .7f, .25f);
                    SpellBurst(hero.position, Ink("B07CF0"), 2f);
                    if (b) Blast(hero.position, 2.8f, sp * .5f, shade, foe => ApplyFoeStun(foe, 1.2f));
                    if (target.hp > 0) Damage(target, sp * (a ? 5f : 3f), false, true);
                    break;
                }
                case "servo":
                    Sfx("hero_charge", 1f, .42f, .48f);
                    SummonShadow(15f, b);
                    if (a) SummonShadow(15f, b);
                    break;
                // ---------- Guerreiro ----------
                case "mortal":
                    Sfx("hero_charge", .85f, .9f, .96f);
                    foreach (var foe in Cone(3f, 100f, sp * 2.6f, color, true)) { Bleed(foe, a ? 8f : 5f, sp * (a ? .7f : .35f), blood); if (b) TreeHeal(.06f); }
                    break;
                case "investida":
                    Sfx("hero_charge", 1f, .97f, 1.03f);
                    action = 4; actionTime = .55f; invincible = .9f; landed = false;
                    dash = forward; PlayHero("Charge", 1.6f, true);
                    if (b) Shield(.2f);
                    Zone(.55f, .08f, () => Ring(hero.position, SlashTex(), color, 1.8f, .3f), null,
                        a ? () => Blast(hero.position, 3.2f, SpellPower * 1.6f, color, mark: CrackTex()) : null);
                    break;
                case "golpeamplo":
                    Sfx("hero_charge", .8f, 1.1f, 1.18f);
                    foreach (var foe in Cone(3.6f, a ? 360f : 210f, sp * 1.8f, color))
                    {
                        if (foe.hp > 0 && !foe.boss) foe.push = Flat(foe.body.position - centre).normalized * 9f;
                        if (b) ApplyFoeStun(foe, foe.boss ? .5f : 1.4f);
                    }
                    break;
                case "laminas":
                    Repeat(b ? 20 : 12, .3f, i =>
                    {
                        if (a) Pull(hero.position, 6f, 4f);
                        Spin(3.2f, SpellPower * .7f, color);
                        Sfx("hero_dodge", .5f, 1.2f, 1.4f);
                    });
                    break;
                case "sede":
                    Sfx("hero_charge", .85f, .8f, .86f);
                    Cone(3f, 130f, sp * (b ? 3.4f : 2f), Hdr("E0525A"));
                    TreeHeal(a ? .3f : .15f);
                    break;
                case "redemoinho":
                    Repeat(7, .35f, i =>
                    {
                        Spin(a ? 4.2f : 2.9f, SpellPower * .65f, color);
                        if (b) foreach (var foe in FoesNear(hero.position, 2.9f)) Bleed(foe, 3f, SpellPower * .3f, blood);
                        Sfx("hero_dodge", .45f, 1.3f, 1.5f);
                    });
                    break;
                case "salto":
                {
                    Sfx("hero_dodge", 1f, .8f, .86f);
                    Leap(5f);
                    invincible = Mathf.Max(invincible, .6f);
                    PlayHero("Charge", 1.6f, true);
                    float wide = a ? 5f : 3.5f;
                    Blast(hero.position, wide, sp * 2.4f, color, foe => ApplyFoeStun(foe, (foe.boss ? .4f : 1.2f) * (a ? 1.6f : 1f)), CrackTex());
                    VfxHammerCrater(hero.position, wide - .5f);
                    if (b)
                    {
                        var spot = hero.position;
                        Zone(.5f, 0, null, null, () => { Blast(spot, 4f, SpellPower * 1.8f, color, mark: CrackTex()); VfxHammerCrater(spot, 3.5f); });
                    }
                    break;
                }
                case "avatar":
                {
                    Sfx("scene_bell_A", .8f, .7f, .76f);
                    if (avatarTime <= 0) avatarScale = hero.localScale;
                    avatarTime = a ? 18f : 12f;
                    hero.localScale = avatarScale * 1.35f;
                    Shield(a ? .4f : .25f);
                    if (b) foreach (var foe in FoesNear(centre, 4.5f)) ApplyFoeStun(foe, foe.boss ? .8f : 2.2f);
                    VfxSpecialBurst(centre, Ink("FFE57A"), Ink("C79C6E"), 3f);
                    Zone(avatarTime, .6f, () => Ring(hero.position, ThornTex(), Hdr("FFB347", 1.8f), 1.6f, .55f, .7f));
                    break;
                }
                case "pancada":
                    Sfx("hero_shield", .95f, .96f, 1.02f);
                    foreach (var foe in Cone(3f, 120f, sp * 1.3f, Hdr("FFE57A"))) ApplyFoeStun(foe, (foe.boss ? 1f : 2.2f) * (a ? 1.7f : 1f));
                    if (b) Shield(.2f);
                    break;
                case "trovoada":
                    Sfx("hero_charge", 1f, .7f, .76f);
                    VfxHammerCrater(centre, a ? 5f : 3.5f);
                    Blast(centre, a ? 6f : 4.2f, sp * 1.4f, Ink("CFE6FF"), foe => ApplyFoeSlow(foe, 3.5f), CrackTex());
                    if (b) Zone(1f, 0, null, null, () => Blast(centre, 4.2f, SpellPower * 1.2f, Ink("CFE6FF"), foe => ApplyFoeSlow(foe, 3.5f), CrackTex()));
                    break;
                case "refletir":
                    Sfx("hero_shield", 1f, 1.1f, 1.16f);
                    guardTime = b ? 8f : 5f; guardReduce = .3f; guardReflect = a ? 1.6f : .8f;
                    shieldStyle = "mirror"; shieldHit = .25f;
                    break;
                case "muralha":
                    Sfx("hero_shield", 1f, .8f, .86f);
                    guardTime = a ? 9f : 6f; guardReduce = .6f; guardReflect = b ? .8f : 0f;
                    CastGrimoireBarrier(Ink("C79C6E"));
                    Shield(.35f);
                    break;

                // ---------- Mago ----------
                case "bola":
                case "pirobola":
                {
                    bool big = power == "pirobola";
                    PlaySfx("Lote3/fogo_lancamento", big ? 1.0f : 0.88f, big ? .90f : .98f, big ? .96f : 1.04f, protectLongTail: true);
                    float radius = big ? 3.4f : 2.4f, damage = sp * (big ? 3.6f : 1.8f), size = big ? 1.05f : .55f;
                    int balls = !big && b ? 3 : 1;
                    if (big && a) { radius = 5f; size = 1.3f; }
                    if (!big && a) { radius = 3.2f; damage *= 1.6f; size = .85f; }
                    if (balls == 3) damage *= .65f;
                    for (int i = 0; i < balls; i++)
                    {
                        var ball = Bolt(Quaternion.Euler(0, (i - (balls - 1) * .5f) * 24f, 0) * forward, 0, flame, size, big ? 8f : 11f, false, false, null, "fire");
                        ball.life = big ? 1.6f : 1.1f;
                        ball.onEnd = at =>
                        {
                            PlaySfx("Lote3/fogo_explosao", big ? 1.0f : 0.82f, big ? .92f : 1.0f, big ? .98f : 1.08f, protectLongTail: true);
                            Blast(at, radius, damage, Ink("FF7A2A"), foe => ApplyFoeBurn(foe, 3f), FlameTex());
                            FireBurst(at + Vector3.up * .7f, radius * .75f);
                            Debris(at + Vector3.up * .6f, RockMesh(true, 5), big ? 9 : 5, radius * 1.3f, size * .25f);
                            if (big && b)
                                for (int k = 0; k < 6; k++)
                                    FirePatch(k == 0 ? at : at + Quaternion.Euler(0, k * 72f, 0) * Vector3.forward * 1.8f, SpellPower * .45f);
                        };
                    }
                    break;
                }
                case "coluna":
                {
                    PlaySfx("Lote3/fogo_lancamento", 0.92f, 1.02f, 1.08f, protectLongTail: true);
                    var at = AimSpot(10f, 4f);
                    float wide = b ? 3.8f : 2.6f;
                    void Erupt()
                    {
                        PlaySfx("Lote3/fogo_explosao", 0.95f, .94f, 1.02f, protectLongTail: true);
                        FlamePillar(at, wide);
                        Blast(at, wide, SpellPower * 2.4f, Ink("FF7A2A"), foe => ApplyFoeBurn(foe, 4f), FlameTex());
                        for (int i = 0; i < 5; i++)
                            FirePatch(i == 0 ? at : at + Quaternion.Euler(0, i * 90f, 0) * Vector3.forward * wide * .46f, SpellPower * .3f);
                    }
                    Ring(at, FlameTex(), flame, wide, .5f, -.4f);
                    Zone(.45f, 0, null, null, Erupt);
                    if (a) Zone(1.2f, 0, null, null, Erupt);
                    break;
                }
                case "meteoro":
                {
                    PlaySfx("Lote3/fogo_meteoro", 1.0f, .96f, 1.02f, protectLongTail: true);
                    var target = FoeNearest(centre, 11f);
                    var way = target != null ? Flat(target.body.position - centre).normalized : forward;
                    float gap = target != null ? Distance(target.body.position, centre) : 6f;
                    // Cai antes do alvo, para rolar por cima dele.
                    var at = centre + way * Mathf.Clamp(gap - 2.6f, 1.8f, 7f);
                    float size = a ? 2.5f : 1.9f;
                    RollingMeteor(at, way, size, 1f, sp * (a ? 6f : 4f), sp * (a ? 6f : 4f));
                    if (b) Zone(1.6f, 0, null, null, () => Repeat(3, .35f, i => Meteor(at + Quaternion.Euler(0, (i - 1) * 55f, 0) * way * 3.6f, 2.4f, SpellPower * 1.8f)));
                    break;
                }
                case "nova":
                {
                    PlaySfx("Lote3/gelo_impacto", 0.98f, .96f, 1.03f, protectLongTail: true);
                    Ring(centre, FrostTex(), ice, 4f, .6f, 2f); FrostNova(centre, 4f);
                    var frozen = FoesNear(centre, 4f);
                    foreach (var foe in frozen) { IceTomb(foe, a ? 4.3f : 2.5f); Damage(foe, sp * .9f); ApplyFoeStun(foe, (foe.boss ? 1.2f : 2.6f) * (a ? 1.7f : 1f)); ApplyFoeSlow(foe, 4f); }
                    Zone(a ? 4.4f : 2.6f, 0, null, null, () =>
                    {
                        foreach (var foe in frozen.Where(f => f.hp > 0 && f.body))
                        {
                            var at = foe.body.position;
                            IceBurst(at + Vector3.up * .9f, 1.4f);
                            foreach (var other in FoesNear(at, 2f)) Damage(other, SpellPower * (b ? 3f : 1f));
                        }
                    });
                    break;
                }
                case "lanca":
                {
                    PlaySfx("Lote3/gelo_disparo", 0.94f, .96f, 1.06f, protectLongTail: true);
                    int count = a ? 3 : 1;
                    for (int i = 0; i < count; i++)
                    {
                        var way = Quaternion.Euler(0, (i - (count - 1) * .5f) * 20f, 0) * forward;
                        var lance = Bolt(way, sp * 2f, ice, .42f, 16f, true, false, null, "ice");
                        lance.onHit = foe =>
                        {
                            PlaySfx("Lote3/gelo_impacto", 0.62f, 1.06f, 1.16f, protectLongTail: true);
                            if (foe.stun > 0 || foe.slow > 0) Damage(foe, SpellPower * 1.6f, false, true);
                            ApplyFoeSlow(foe, 2.5f);
                            if (b) ApplyFoeStun(foe, foe.boss ? .5f : 1.6f);
                        };
                    }
                    break;
                }
                case "barreira":
                    PlaySfx("Lote3/gelo_disparo", 0.85f, .86f, .94f, protectLongTail: true);
                    CastGrimoireBarrier(Ink("9ADCFF"));
                    Shield(a ? .6f : .35f, "ice");
                    glacialTime = 6f;
                    Zone(6f, .4f, () =>
                    {
                        if (b) Ring(hero.position, FrostTex(), ice, 3.2f, .45f, .2f);
                        foreach (var foe in FoesNear(hero.position, b ? 3.4f : 1.7f)) ApplyFoeStun(foe, foe.boss ? .4f : 1.4f);
                    });
                    break;
                case "nevasca":
                {
                    PlaySfx("Lote3/gelo_nevasca", 1.0f, .96f, 1.02f, protectLongTail: true);
                    var at = AimSpot(10f, 4f);
                    float wide = a ? 6f : 4f;
                    Blizzard(at, wide, 6f, b);
                    Zone(6f, .4f, () =>
                    {
                        Ring(at, FrostTex(), ice, wide, .6f, .2f);
                        foreach (var foe in FoesNear(at, wide)) { Damage(foe, SpellPower * (b ? .8f : .4f), true); ApplyFoeSlow(foe, 1.5f); }
                    });
                    break;
                }
                case "misseis":
                    Repeat(a ? 9 : 5, .1f, i =>
                    {
                        var missile = Bolt(Quaternion.Euler(0, (i - (a ? 4 : 2)) * (a ? 16f : 22f), 0) * forward, SpellPower * (b ? 1.05f : .6f), arc, .26f, 13f, false, true, null, "arcane");
                        missile.life = 1.4f;
                        Sfx("hero_dodge", .5f, 1.45f, 1.6f);
                    });
                    break;
                case "lampejo":
                {
                    Sfx("hero_dodge", 1f, .9f, .96f);
                    var from = hero.position;
                    Leap(5.5f);
                    invincible = Mathf.Max(invincible, .6f);
                    Zap(from + Vector3.up, hero.position + Vector3.up, arc, .35f, .3f);
                    Shockwave(from, new Color(1.3f, .8f, 2.8f, 1f), 3f);
                    Zone(.35f, 0, null, null, () => Blast(from, 3f, SpellPower * 1.5f, Ink("8C5BFF"), mark: SwirlTex()));
                    if (a) Blast(hero.position, 3f, SpellPower * 1.5f, Ink("8C5BFF"), mark: SwirlTex());
                    if (b) Shield(.25f);
                    break;
                }
                case "explosao":
                    Sfx("hero_charge", 1f, 1.25f, 1.32f);
                    void Wave(float damage)
                    {
                        Shockwave(centre, new Color(1.3f, .8f, 2.8f, 1f), 4.2f);
                        Blast(centre, 4f, damage, Ink("8C7BFF"),
                            foe => { if (foe.hp > 0 && !foe.boss) foe.push = Flat(foe.body.position - centre).normalized * 12f; }, SwirlTex());
                    }
                    if (a)
                    {
                        Pull(centre, 7f, 14f);
                        Ring(centre, SwirlTex(), arc, 6f, .4f, -.6f);
                        Zone(.4f, 0, null, null, () => Wave(SpellPower * 2.2f));
                    }
                    else Wave(sp * 2.2f);
                    if (b) Zone(.7f, 0, null, null, () => Wave(SpellPower * 1.6f));
                    break;
                case "orbe":
                {
                    Sfx("scene_bell_A", .85f, .75f, .8f);
                    var orb = Bolt(forward, 0, arc, a ? 1.9f : 1.3f, 4f, true, false, null, "orb");
                    orb.life = 2.8f;
                    if (b) orb.onEnd = at => Blast(at, 4f, SpellPower * 2.5f, Ink("8C7BFF"), mark: SwirlTex());
                    Zone(2.8f, .25f, () =>
                    {
                        if (!orb.body) return;
                        var at = orb.body.position - Vector3.up * 1.05f;
                        Ring(at, SwirlTex(), arc, 2.2f, .3f, .4f);
                        Pull(at, a ? 4.5f : 3f, a ? 6f : 3f);
                        foreach (var foe in FoesNear(at, a ? 3.2f : 2.2f)) Damage(foe, SpellPower * .55f);
                    });
                    break;
                }

                // ---------- Xamã ----------
                case "raio":
                {
                    PlaySfx("Lote3/raio_disparo", 0.96f, .96f, 1.04f, protectLongTail: true);
                    var target = FoeNearest(centre, 10f);
                    if (target == null) { Zap(centre + Vector3.up, centre + forward * 7f + Vector3.up, bolt); break; }
                    Zap(centre + Vector3.up, target.body.position + Vector3.up, bolt);
                    Lightning(target.body.position, bolt);
                    Damage(target, sp * (a ? 3.7f : 2.3f));
                    if (b)
                    {
                        var done = new HashSet<Opponent> { target };
                        for (int i = 0; i < 2; i++)
                        {
                            var other = FoeNearest(target.body.position, 6f, done);
                            if (other == null) break;
                            done.Add(other);
                            Zap(target.body.position + Vector3.up, other.body.position + Vector3.up, bolt);
                            Damage(other, sp * 1.4f);
                        }
                    }
                    break;
                }
                case "cadeia":
                {
                    PlaySfx("Lote3/raio_disparo", 0.96f, .94f, 1.02f, protectLongTail: true);
                    var first = FoeNearest(centre, 10f);
                    if (first == null) { Zap(centre + Vector3.up, centre + forward * 6f + Vector3.up, bolt); break; }
                    Chain(centre, first, a ? 10 : 6, sp * 1.35f, bolt, b ? 1.4f : 0);
                    break;
                }
                case "totemfogo":
                    Sfx("scene_bell_A", .8f, .8f, .86f);
                    if (a) { Totem(Ink("FF8A2A"), 10f, false, -60f); Totem(Ink("FF8A2A"), 10f, false, 60f); }
                    else Totem(Ink("FF8A2A"), b ? 18f : 10f, false);
                    break;
                case "tempestade":
                    PlaySfx("Lote3/raio_descarga", 1.0f, .96f, 1.02f, protectLongTail: true);
                    shake = Mathf.Max(shake, .3f);
                    Zone(5f, a ? .12f : .22f, () =>
                    {
                        var near = FoesNear(hero.position, 10f);
                        if (near.Count == 0)
                        {
                            Lightning(hero.position + Quaternion.Euler(0, UnityEngine.Random.value * 360f, 0) * Vector3.forward * UnityEngine.Random.Range(2f, 5f), bolt);
                            return;
                        }
                        var foe = near[UnityEngine.Random.Range(0, near.Count)];
                        Lightning(foe.body.position, bolt);
                        Damage(foe, SpellPower * .9f);
                        if (b) Restore(.012f);
                        ApplyFoeStun(foe, .4f);
                        PlaySfx("Lote3/raio_impacto", .48f, .96f, 1.12f, protectLongTail: true);
                    });
                    break;
                case "golpetempestade":
                    Repeat(a ? 3 : 2, .18f, i =>
                    {
                        PlaySfx(i == (a ? 2 : 1) ? "Lote3/raio_descarga" : "Lote3/raio_disparo", i == (a ? 2 : 1) ? .88f : .72f, .96f, 1.06f, protectLongTail: true);
                        foreach (var foe in Cone(3f, 140f, SpellPower * 1.2f, bolt))
                            if (i == (a ? 2 : 1) && foe.body)
                            {
                                Lightning(foe.body.position, bolt); Damage(foe, SpellPower * .8f);
                                if (b) Chain(hero.position, foe, 4, SpellPower * .6f, bolt);
                            }
                    });
                    break;
                case "lobo":
                    Sfx("hero_dodge", 1f, .6f, .66f);
                    SpiritWolf(a ? 16f : 10f, 90f, a ? .9f : .55f);
                    if (b) { Ring(centre, ImpactTex(), bolt, 4f, .5f, 2f); foreach (var foe in FoesNear(centre, 4f)) ApplyFoeStun(foe, foe.boss ? .6f : 2f); }
                    break;
                case "ferais":
                    Sfx("hero_charge", 1f, .6f, .66f);
                    SpiritWolf(12f, 90f);
                    SpiritWolf(12f, -90f);
                    if (a) SpiritWolf(12f, 180f);
                    if (b) Zone(12f, 1f, () => Restore(.012f));
                    break;
                case "choque":
                    PlaySfx("Lote3/gelo_impacto", 0.94f, .98f, 1.06f, protectLongTail: true);
                    FrostWave(centre, forward, b ? 220f : 100f, 4.5f);
                    foreach (var foe in Cone(4.5f, b ? 220f : 100f, sp * 1.6f, ice, mark: FrostTex())) { ApplyFoeStun(foe, (foe.boss ? .6f : 1.8f) * (a ? 1.8f : 1f)); ApplyFoeSlow(foe, 3f); }
                    break;
                case "onda":
                    TreeHeal(a ? .4f : .25f);
                    if (b) Blast(centre, 3.8f, sp * 1.2f, Ink("5FD8FF"),
                        foe => { if (foe.hp > 0 && !foe.boss) foe.push = Flat(foe.body.position - centre).normalized * 11f; }, SwirlTex());
                    Ring(centre, SwirlTex(), water, 2.2f, .6f, 1.2f);
                    break;
                case "totemcura":
                    Sfx("hero_heal", 1f, .92f, 1f);
                    Totem(Ink("5FE0A0"), 10f, true, 0, a ? 2f : 1f);
                    if (b) Shield(.25f);
                    break;
                case "escudoterra":
                    Sfx("hero_shield", .95f, .75f, .82f);
                    CastGrimoireBarrier(Ink("8FCB4A"));
                    Shield(a ? .5f : .25f);
                    if (b) foreach (var foe in FoesNear(centre, 4f)) ApplyFoeStun(foe, foe.boss ? .7f : 2.4f);
                    shieldStyle = "earth"; shieldHit = .25f;
                    Debris(centre + Vector3.up * .2f, RockMesh(false, 4), 10, 3.5f, .34f);
                    Zone(10f, 1f, () => Restore(.02f));
                    break;
                case "curacadeia":
                {
                    Sfx("hero_heal", 1f, .85f, .92f);
                    TreeHeal(a ? .45f : .30f);
                    poison = chill = 0;
                    var done = new HashSet<Opponent>();
                    var from = centre;
                    for (int i = 0; i < (b ? 8 : 4); i++)
                    {
                        var next = FoeNearest(from, i == 0 ? 10f : 6f, done);
                        if (next == null) break;
                        done.Add(next);
                        var at = next.body.position;
                        Beam(from, at, water, .8f, .4f);
                        SpellBurst(at, Ink("5FD8FF"), 1.6f);
                        Damage(next, SpellPower * (b ? 2.8f : 1.4f));
                        from = at;
                    }
                    break;
                }
                default:
                    Debug.LogWarning("Poder sem efeito: " + power);
                    break;
            }
        }

        void UpdateTreePowers(float dt)
        {
            guardTime = Mathf.Max(0, guardTime - dt); glacialTime = Mathf.Max(0, glacialTime - dt);
            if (avatarTime > 0 && (avatarTime -= dt) <= 0 && hero) hero.localScale = avatarScale;
            var regen = TreeStats.regen;
            if (regen > 0 && health > 0) Restore(regen * dt);

            for (int i = treeZones.Count - 1; i >= 0; i--)
            {
                if (i >= treeZones.Count) continue;
                var z = treeZones[i];
                z.life -= dt;
                z.frame?.Invoke(dt);
                if (z.pulse != null && z.life > 0)
                {
                    z.tick -= dt;
                    if (z.tick <= 0) { z.tick += z.period; z.pulse(); }
                }
                if (z.life > 0) continue;
                treeZones.Remove(z);
                z.end?.Invoke();
                if (z.root) Destroy(z.root.gameObject);
            }

            for (int i = treeShots.Count - 1; i >= 0; i--)
            {
                if (i >= treeShots.Count) continue;
                var s = treeShots[i];
                if (!s.body) { treeShots.RemoveAt(i); continue; }
                s.life -= dt;
                if (s.homing)
                {
                    var target = FoeNearest(s.body.position, 7f, s.hit);
                    if (target != null) s.direction = Vector3.RotateTowards(s.direction, Flat(target.body.position - s.body.position).normalized, dt * 8f, 0);
                }
                var next = s.body.position + s.direction * (s.speed * dt);
                bool wall = ConstructionBlocks(s.body.position, next, .15f);
                s.body.position = next;
                ShotTrail(s, dt);
                bool stop = wall || s.life <= 0;
                foreach (var foe in FoesNear(next, .35f))
                {
                    if (!s.hit.Add(foe)) continue;
                    if (s.damage > 0) Damage(foe, s.damage);
                    s.onHit?.Invoke(foe);
                    if (!s.pierce) { stop = true; break; }
                }
                if (!stop) continue;
                treeShots.Remove(s);
                if (s.kind == "ice") IceBurst(s.body.position, .8f);
                else if (s.kind == "shadow") { for (int k = 0; k < 12; k++) Puff(PShade, s.body.position + Jitter(.5f), Jitter(2f)); Shockwave(s.body.position - Vector3.up, new Color(1.4f, .2f, 2.4f, 1f), .9f, .3f); }
                s.onEnd?.Invoke(s.body.position - Vector3.up * 1.05f);
                Destroy(s.body.gameObject);
            }

            for (int i = treeBleeds.Count - 1; i >= 0; i--)
            {
                if (i >= treeBleeds.Count) continue;
                var b = treeBleeds[i];
                b.time -= dt; b.tick -= dt;
                if (b.foe.hp <= 0 || !b.foe.body || b.time <= 0) { treeBleeds.RemoveAt(i); continue; }
                if (b.tick > 0) continue;
                b.tick = .5f;
                FadeQuad(b.foe.body.position + Vector3.up, PocketFx.SoftDot(), b.color * 2f, .5f, .35f, .4f);
                DotDamage(b.foe, b.perSecond * .5f);
            }
        }

        // Aplica a build ao golpe recebido; devolve true quando ele é desviado.
        bool TreeReceive(ref float amount, Opponent foe)
        {
            var stats = TreeStats;
            float evade = stats.evade;
            if (evade > 0 && UnityEngine.Random.value < evade)
            {
                PopNumber(hero.position + Vector3.up * 1.9f, 0, Ink("9FF0D0"), .12f, " esquivou");
                invincible = .25f;
                return true;
            }
            amount *= 1f - stats.armor;
            if (stats.reflect > 0 && foe != null && foe.hp > 0) Damage(foe, amount * stats.reflect);
            if (guardTime > 0)
            {
                if (guardReflect > 0 && foe != null && foe.hp > 0) Damage(foe, amount * guardReflect);
                amount *= 1f - guardReduce;
            }
            if (glacialTime > 0 && foe != null) ApplyFoeStun(foe, foe.boss ? .4f : 1.4f);
            return false;
        }

        // Bônus que disparam no ataque básico.
        void TreeStrike(Opponent foe)
        {
            if (foe.hp <= 0) return;
            var stats = TreeStats;
            bool Roll(float chance) => chance > 0 && UnityEngine.Random.value < chance;
            if (Roll(stats.burnHit)) ApplyFoeBurn(foe, 3f);
            if (Roll(stats.slowHit)) ApplyFoeSlow(foe, 2f);
            if (Roll(stats.freezeHit))
            {
                ApplyFoeStun(foe, foe.boss ? .4f : 1.2f);
                if (foe.body) SpellBurst(foe.body.position, Ink("9ADCFF"), 1.3f);
            }
            if (Roll(stats.stunHit)) ApplyFoeStun(foe, foe.boss ? .4f : 1f);
            if (Roll(stats.bleedHit)) Bleed(foe, 4f, SpellPower * .25f, Ink("E0525A"));
            if (Roll(stats.chainHit)) Chain(hero.position, foe, 3, SpellPower * .7f, Hdr("8FE6FF"));
        }

        // Passivas que aumentam o dano conforme o estado do inimigo.
        float TreeVersus(Opponent foe)
        {
            var stats = TreeStats;
            float mult = 1f;
            if (foe.burn > 0) mult += stats.vsBurn;
            if (foe.slow > 0) mult += stats.vsSlow;
            if (foe.stun > 0) mult += stats.vsStun;
            if (foe.hp < foe.max * .3f) mult += stats.execute;
            return mult;
        }

        void TreeKill(Opponent foe)
        {
            PassiveKill(foe);
            GainMana(ManaKillGain);
            float heal = TreeStats.killHeal;
            if (heal > 0 && health > 0) Restore(heal);
        }

        // Bônus de quatro poderes de Guerreiro: evita a morte uma vez por sala.
        void TreeSecondWind()
        {
            if (health > 0 || teimosiaArea == fighting || !TreeStats.secondWind) return;
            teimosiaArea = fighting;
            health = MaxNow * .3f;
            VfxHealBurst(hero.position);
            Sfx("hero_heal", .9f, .98f, 1.05f);
            invincible = Mathf.Max(invincible, 1.2f);
            Say("Ainda de pé!", 1.4f);
        }
    }
}
