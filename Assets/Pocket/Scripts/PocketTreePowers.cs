using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Efeitos em combate dos 21 poderes e das 15 fusões da árvore de build.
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
            public Action<Opponent> onHit;
            public Action<Vector3> onEnd;
            public readonly HashSet<Opponent> hit = new();
        }
        sealed class TreeBleed { public Opponent foe; public float time, perSecond, tick; public bool heals; public Color color; }

        readonly List<TreeZone> treeZones = new();
        readonly List<TreeShot> treeShots = new();
        readonly List<TreeBleed> treeBleeds = new();
        float guardTime, guardReflect, evadeTime, evadeChance, fireArmTime, profaneTime, slowSelfTime, glacialTime;
        int teimosiaArea = int.MinValue;

        float TreeDamageMult => profaneTime > 0 ? 1.4f : fireArmTime > 0 ? 1.2f : 1f;
        float TreeMoveMult => slowSelfTime > 0 ? .55f : 1f;

        void ResetTreePowers()
        {
            foreach (var z in treeZones) if (z.root) Destroy(z.root.gameObject);
            foreach (var s in treeShots) if (s.body) Destroy(s.body.gameObject);
            treeZones.Clear(); treeShots.Clear(); treeBleeds.Clear();
            guardTime = guardReflect = evadeTime = evadeChance = fireArmTime = profaneTime = slowSelfTime = glacialTime = 0;
            teimosiaArea = int.MinValue;
        }

        float TreeCooldown(SpellEntry entry)
        {
            // Bomba de Fumaça no nível 3 recarrega muito mais rápido.
            if (entry.id == "t:17" && TreeState.level[17] >= 3) return entry.baseCd * .45f;
            return entry.baseCd;
        }

        static Color Hdr(string hex, float boost = 2.2f) { var c = Ink(hex) * boost; c.a = .95f; return c; }

        List<Opponent> FoesNear(Vector3 centre, float radius) =>
            foes.Where(f => f.hp > 0 && f.body && Distance(f.body.position, centre) <= radius + f.data.radius).ToList();

        Opponent FoeNearest(Vector3 from, float range, ICollection<Opponent> skip = null) =>
            foes.Where(f => f.hp > 0 && f.body && Distance(f.body.position, from) <= range && (skip == null || !skip.Contains(f)))
                .OrderBy(f => Distance(f.body.position, from)).FirstOrDefault();

        void TreeHeal(float fraction)
        {
            health = Mathf.Min(MaxNow, health + MaxNow * fraction);
            VfxHealBurst(hero.position);
            Sfx("hero_heal", .9f, .98f, 1.05f);
        }

        void Bleed(Opponent foe, float seconds, float perSecond, Color color, bool heals = false)
        {
            if (foe == null || foe.hp <= 0) return;
            var old = treeBleeds.Find(b => b.foe == foe && b.color == color);
            if (old == null) treeBleeds.Add(old = new TreeBleed { foe = foe, color = color });
            old.time = Mathf.Max(old.time, seconds);
            old.perSecond = Mathf.Max(old.perSecond, perSecond);
            old.heals |= heals;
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

        TreeShot Bolt(Vector3 direction, float damage, Color color, float size = .34f, float speed = 15f, bool pierce = false, bool homing = false, Vector3? from = null)
        {
            var origin = (from ?? hero.position) + Vector3.up * 1.05f;
            var shot = new TreeShot
            {
                body = Marker("Disparo", origin, color, size), direction = Flat(direction).normalized, speed = speed,
                life = 1.1f, damage = damage, pierce = pierce, homing = homing, color = color
            };
            treeShots.Add(shot);
            return shot;
        }

        void Ring(Vector3 centre, Color color, float radius, float life = .45f, float grow = 1.6f)
        {
            FadeQuad(centre + Vector3.up * .1f, PocketVfxTex.Ring(), color, radius * 1.7f, life, grow);
            FadeQuad(centre + Vector3.up * .08f, RuneTexture(), color * .8f, radius * 1.5f, life * 1.3f, .2f);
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

        void Chain(Vector3 from, Opponent first, int jumps, float damage, Color color, bool stunLast)
        {
            var done = new HashSet<Opponent>();
            var target = first;
            for (int i = 0; i < jumps && target != null; i++)
            {
                done.Add(target);
                var at = target.body.position;
                Beam(from, at, color, .7f);
                SpellBurst(at, color, 1.1f);
                Damage(target, damage);
                var next = FoeNearest(at, 6f, done);
                if (stunLast && (i == jumps - 1 || next == null)) ApplyFoeStun(target, 1.2f);
                from = at; target = next;
            }
        }

        void Spin(float radius, float damage, Color color)
        {
            VfxWeaponArc(Kind, radius, 360f, true);
            Ring(hero.position, color, radius, .3f, 2.2f);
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
            var rock = Marker("Meteoro", at + new Vector3(2.5f, 9f, 1f), Ink("FF7A2A"), radius * .55f);
            var from = rock.position;
            float t = 0;
            Zone(.65f, 0, null, dt =>
            {
                t += dt;
                if (rock) rock.position = Vector3.Lerp(from, at + Vector3.up * .3f, t / .65f);
            }, () => { SpellBurst(at, Ink("FF7A2A"), radius * 1.8f); shake = Mathf.Max(shake, .25f); }, rock);
        }

        // Totem flutuante (Orbe de Fogo e Totem da Névoa).
        void Totem(Color color, float life, bool follows, bool grows, bool mist)
        {
            var at = Move(hero.position, forward * 2.2f);
            var root = Marker("Totem", at + Vector3.up * 1.4f, color, .6f);
            float radius = 3f;
            int alive = foes.Count(f => f.hp > 0);
            Zone(life, .5f, () =>
            {
                int now = foes.Count(f => f.hp > 0);
                if (grows && now < alive) { radius = Mathf.Min(5f, radius + .35f * (alive - now)); if (root) root.localScale *= 1.06f; }
                alive = now;
                var centre = root.position - Vector3.up * 1.4f;
                FadeQuad(centre + Vector3.up * .1f, PocketVfxTex.Ring(), color * 2f, radius * 1.9f, .5f, .3f);
                foreach (var foe in FoesNear(centre, radius))
                {
                    Damage(foe, SpellPower * .45f, true);
                    ApplyFoeBurn(foe, 1f);
                    if (mist) ApplyFoeSlow(foe, 1f);
                }
                if (mist && Distance(hero.position, centre) <= radius) { evadeTime = .7f; evadeChance = .5f; }
            }, dt =>
            {
                if (!follows || !root) return;
                var target = FoeNearest(root.position, 9f);
                if (target != null) root.position = Vector3.MoveTowards(root.position, target.body.position + Vector3.up * 1.4f, dt * 2.4f);
            }, null, root);
        }

        void Cloud(Vector3 at, float radius, float life, Color color, Action<Opponent> each, Action inside = null, Action end = null)
        {
            Ring(at, color * 2f, radius, .7f, .4f);
            Zone(life, .5f, () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var p = at + Quaternion.Euler(0, UnityEngine.Random.value * 360f, 0) * Vector3.forward * UnityEngine.Random.Range(0f, radius * .8f);
                    var puff = color; puff.a = .5f;
                    FadeQuad(p + Vector3.up * UnityEngine.Random.Range(.2f, 1f), PocketFx.SoftDot(), puff, radius * .9f, .9f, .5f);
                }
                foreach (var foe in FoesNear(at, radius)) each(foe);
                if (inside != null && Distance(hero.position, at) <= radius) inside();
            }, null, end);
        }

        void Barrage(float life, bool follows, bool pulls, Color color, Action<Opponent> extra)
        {
            var centre = hero.position;
            float angle = 0;
            Zone(life, .12f, () =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var shot = Bolt(Quaternion.Euler(0, angle + i * 180f, 0) * Vector3.forward, SpellPower * .5f, color, .24f, 13f, true, false, centre);
                    shot.life = .55f; shot.onHit = extra;
                }
                angle += 34f;
                if (pulls) Pull(centre, 7f, 2.6f);
            }, dt => { if (follows) centre = hero.position; });
            if (!follows) slowSelfTime = Mathf.Max(slowSelfTime, life);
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
            Color color = Hdr(entry.tint);
            int n = int.Parse(entry.id.Substring(2));
            if (entry.id.StartsWith("f:")) CastFusion(n, color);
            else CastPower(n, TreeState.level[n], color);
            if (EffAttr(4) >= 5) special = Mathf.Min(100, special + 10);
        }

        void CastPower(int power, int level, Color color)
        {
            var centre = hero.position;
            float sp = SpellPower;
            switch (PocketTree.All[power].id)
            {
                case "ap": // Corte Giratório
                    Sfx("hero_charge", .8f, 1.2f, 1.3f);
                    if (level >= 3) Pull(centre, 6f, 9f);
                    Spin(2.9f, sp * 1.7f, color);
                    if (level >= 2) Zone(.32f, 0, null, null, () => Spin(2.9f, SpellPower, color));
                    break;
                case "es": // Muralha
                    Sfx("hero_shield", .95f, .96f, 1.02f);
                    guardTime = 5f; guardReflect = level >= 2 ? .5f : 0f;
                    if (level < 3) slowSelfTime = 5f;
                    CastGrimoireBarrier(Ink("E8743B"));
                    barrier = Mathf.Max(barrier, 10f); grimoireBarrierTime = 5f;
                    break;
                case "vg": // Segundo Fôlego
                    TreeHeal(health < MaxNow * .5f ? .30f : .20f);
                    if (level >= 2) Zone(8f, 1f, () => health = Mathf.Min(MaxNow, health + MaxNow * .025f));
                    break;
                case "pr": // Martelo da Justiça
                {
                    Sfx("hero_charge", .85f, .9f, .96f);
                    float stun = level >= 3 ? 2.4f : 1.3f;
                    var hammer = Bolt(forward, sp * 1.6f, color, .55f, 14f);
                    hammer.onHit = foe =>
                    {
                        ApplyFoeStun(foe, foe.boss ? stun * .5f : stun);
                        if (level < 2) return;
                        var next = FoeNearest(foe.body.position, 7f, new[] { foe });
                        if (next == null) return;
                        Beam(foe.body.position, next.body.position, color, .5f);
                        Damage(next, SpellPower * 1.2f); ApplyFoeStun(next, stun * .7f);
                    };
                    break;
                }
                case "cb": // Golpe Sagrado
                {
                    Sfx("scene_bell_A", .7f, 1.2f, 1.3f);
                    float arc = level >= 2 ? 160f : 60f;
                    VfxWeaponArc(Kind, 2.8f, arc, true);
                    Ring(centre + forward * 1.4f, color, 1.6f, .35f);
                    foreach (var foe in FoesNear(centre, 2.8f))
                        if (Vector3.Angle(forward, Flat(foe.body.position - centre)) <= arc * .5f + 12f) Damage(foe, sp * 1.9f, false, true);
                    TreeHeal(level >= 3 ? .14f : .06f);
                    break;
                }
                case "sc": // Toque Curativo
                {
                    bool twice = level >= 2 && UnityEngine.Random.value < .35f;
                    TreeHeal(twice ? .36f : .18f);
                    if (twice) Say("Cura em dobro!", 1.2f);
                    if (level >= 3) { barrier = Mathf.Max(barrier, MaxNow * .1f); VfxShieldAbsorb(centre, perfectBlock: false); }
                    break;
                }
                case "ar": // Míssil Arcano
                    Sfx("hero_dodge", .75f, 1.4f, 1.55f);
                    for (int i = 0; i < (level >= 2 ? 3 : 1); i++)
                        Bolt(Quaternion.Euler(0, level >= 2 ? (i - 1) * 14f : 0, 0) * forward, sp * .85f, color, .28f, 17f, false, level >= 3);
                    break;
                case "fg": // Bola de Fogo
                {
                    Sfx("hero_charge", .85f, 1.05f, 1.12f);
                    float radius = level >= 3 ? 4f : 2.2f;
                    void Fireball(float yaw, float damage)
                    {
                        var ball = Bolt(Quaternion.Euler(0, yaw, 0) * forward, 0, Hdr("FF7A2A"), .55f, 12f);
                        ball.onEnd = at =>
                        {
                            SpellBurst(at, Ink("FF7A2A"), radius * 1.3f); Ring(at, Hdr("FF7A2A"), radius, .4f);
                            shake = Mathf.Max(shake, .2f);
                            foreach (var foe in FoesNear(at, radius)) { Damage(foe, damage); ApplyFoeBurn(foe, 3f); }
                        };
                    }
                    if (level >= 2) { Fireball(-13f, sp * 1.15f); Fireball(13f, sp * 1.15f); }
                    else Fireball(0, sp * 1.8f);
                    break;
                }
                case "ge": // Nova Congelante
                {
                    Sfx("status_stun", .9f, 1.15f, 1.22f);
                    float freeze = level >= 2 ? 3f : 1.8f;
                    var ice = Hdr("9ADCFF");
                    Ring(centre, ice, 4f, .6f, 2f); SpellBurst(centre, Ink("9ADCFF"), 4.5f);
                    var frozen = FoesNear(centre, 4f);
                    foreach (var foe in frozen) { Damage(foe, sp * .8f); ApplyFoeStun(foe, foe.boss ? freeze * .4f : freeze); ApplyFoeSlow(foe, freeze + 1.5f); }
                    if (level >= 3)
                        Zone(freeze, 0, null, null, () =>
                        {
                            foreach (var foe in frozen.Where(f => f.hp > 0 && f.body))
                            {
                                var at = foe.body.position;
                                SpellBurst(at, Ink("CFEFFF"), 2f);
                                foreach (var other in FoesNear(at, 2f)) Damage(other, SpellPower);
                            }
                        });
                    break;
                }
                case "rs": // Chuva Restauradora
                {
                    Sfx("hero_heal", 1f, .92f, 1f);
                    var at = centre;
                    var rain = Hdr("5FD8FF");
                    Zone(6f, .75f, () =>
                    {
                        Ring(at, rain, 3.4f, .7f, .2f);
                        for (int i = 0; i < 10; i++)
                        {
                            var p = at + Quaternion.Euler(0, UnityEngine.Random.value * 360f, 0) * Vector3.forward * UnityEngine.Random.Range(0, 3.2f);
                            FadeQuad(p + Vector3.up * UnityEngine.Random.Range(.3f, 2.4f), PocketFx.SoftDot(), rain, .28f, .5f, -.6f);
                        }
                        if (Distance(hero.position, at) > 3.6f) return;
                        health = Mathf.Min(MaxNow, health + MaxNow * .04f);
                        if (level >= 2) poison = chill = 0;
                    }, dt => { if (level >= 3) at = hero.position; });
                    break;
                }
                case "el": // Raio Encadeado
                {
                    Sfx("hero_charge", .9f, 1.35f, 1.45f);
                    var first = FoeNearest(centre, 10f);
                    if (first == null) { Beam(centre, centre + forward * 6f, Hdr("8FE6FF"), .6f); break; }
                    Chain(centre, first, level >= 2 ? 6 : 3, sp * 1.25f, Hdr("8FE6FF"), level >= 3);
                    break;
                }
                case "or": // Orbe de Fogo
                    Sfx("scene_bell_A", .8f, .8f, .86f);
                    Totem(Ink("FF8A2A"), 10f, level >= 2, level >= 3, false);
                    break;
                case "pc": // Tiro Perfurante
                {
                    Sfx("hero_dodge", .9f, 1.25f, 1.35f);
                    var bolt = Bolt(forward, sp * 1.8f, color, .3f, 24f, true);
                    Beam(centre, centre + forward * 10f, color, .5f);
                    bolt.onHit = foe =>
                    {
                        if (level >= 2) Bleed(foe, 4f, SpellPower * .3f, Ink("E0525A"));
                        if (level >= 3) foe.broken = Mathf.Max(foe.broken, 4f);
                    };
                    break;
                }
                case "cd": // Rajada
                    if (level < 3) slowSelfTime = Mathf.Max(slowSelfTime, level >= 2 ? .8f : .5f);
                    Repeat(level >= 2 ? 7 : 4, .11f, i =>
                    {
                        var target = FoeNearest(hero.position, 9f);
                        var dir = target != null ? Flat(target.body.position - hero.position) : forward;
                        Bolt(Quaternion.Euler(0, UnityEngine.Random.Range(-4f, 4f), 0) * dir, SpellPower * .55f, color, .22f, 20f);
                        Sfx("hero_dodge", .45f, 1.5f, 1.7f);
                    });
                    break;
                case "fu": // Furacão
                    Sfx("hero_charge", .9f, 1.1f, 1.2f);
                    Barrage(2.6f, level >= 3, level >= 2, color, null);
                    break;
                case "sg": // Dança de Lâminas
                    Repeat(level >= 2 ? 6 : 4, .14f, i =>
                    {
                        VfxWeaponArc(Kind, 2.4f, 200f, i % 2 == 0);
                        Sfx("hero_dodge", .55f, 1.3f, 1.5f);
                        foreach (var foe in FoesNear(hero.position, 2.5f))
                        {
                            Damage(foe, SpellPower * .5f);
                            Bleed(foe, 4f, SpellPower * .28f, Ink("E0525A"), level >= 3);
                        }
                    });
                    break;
                case "vn": // Frasco Tóxico
                {
                    Sfx("status_stun", .7f, .75f, .82f);
                    var at = Move(centre, forward * 3.2f);
                    Cloud(at, 3f, 6f, Ink("8FCB4A"), foe =>
                    {
                        Bleed(foe, 2f, SpellPower * .35f, Ink("8FCB4A"));
                        ApplyFoeSlow(foe, 1f);
                        if (level >= 2 && !foe.boss) ApplyFoeStun(foe, .28f);
                        if (level >= 3) foe.broken = Mathf.Max(foe.broken, 2f);
                    });
                    break;
                }
                case "so": // Bomba de Fumaça
                    Sfx("hero_dodge", 1f, .7f, .76f);
                    invincible = Mathf.Max(invincible, .8f);
                    evadeTime = 4f; evadeChance = .5f;
                    Cloud(centre, 3f, 4f, new Color(.35f, .32f, .45f, 1f), foe => { if (level >= 2) ApplyFoeStun(foe, foe.boss ? .25f : .6f); });
                    break;
                case "mn": // Raio Negro
                {
                    Sfx("hero_charge", 1f, .72f, .78f);
                    var done = new List<Opponent>();
                    for (int i = 0; i < (level >= 3 ? 2 : 1); i++)
                    {
                        var target = FoeNearest(centre, 10f, done);
                        if (target == null) break;
                        done.Add(target);
                        Beam(centre, target.body.position, Hdr("B03AFF"), 1f, .35f);
                        SpellBurst(target.body.position, Ink("D1459A"), 1.6f);
                        Damage(target, sp * 2.6f, false, true);
                        if (level >= 2) TreeHeal(.06f);
                    }
                    if (done.Count == 0) Beam(centre, centre + forward * 7f, Hdr("B03AFF"), .9f);
                    break;
                }
                case "md": // Terror
                {
                    Sfx("status_stun", 1f, .65f, .72f);
                    var first = FoeNearest(centre, 9f);
                    var at = first != null ? first.body.position : centre + forward * 3f;
                    Ring(at, Hdr("D1459A"), level >= 2 ? 3.5f : 1.4f, .6f);
                    float stun = level >= 3 ? 3.4f : 2f;
                    var group = level >= 2 ? FoesNear(at, 3.5f) : first != null ? new List<Opponent> { first } : new List<Opponent>();
                    foreach (var foe in group) { ApplyFoeStun(foe, foe.boss ? stun * .4f : stun); SpellBurst(foe.body.position, Ink("8A2A70"), 1.2f); }
                    break;
                }
                case "mt": // Chuva de Meteoros
                {
                    Sfx("hero_charge", 1f, .6f, .66f);
                    var target = FoeNearest(centre, 11f);
                    var at = target != null ? target.body.position : centre + forward * 5f;
                    float period = level >= 2 ? .28f : .5f;
                    Zone(5f, period, () =>
                    {
                        if (level >= 3) { var t = FoeNearest(at, 9f); if (t != null) at = t.body.position; }
                        var p = at + Quaternion.Euler(0, UnityEngine.Random.value * 360f, 0) * Vector3.forward * UnityEngine.Random.Range(0, 2.8f);
                        Meteor(p, 1.5f, SpellPower * .9f);
                    });
                    break;
                }
            }
        }

        void CastFusion(int index, Color color)
        {
            var centre = hero.position;
            float sp = SpellPower;
            var fusion = PocketTree.Fusions[index];
            Say(fusion.name + "!", 1.4f);
            VfxSpecialBurst(centre, Ink("E6BD62"), Ink(PocketTree.Fathers[PocketTree.All[fusion.a].father].color), 2.6f);
            switch (PocketTree.All[fusion.a].id + "+" + PocketTree.All[fusion.b].id)
            {
                case "ap+fg": // Fúria em Chamas
                    fireArmTime = 9f;
                    Zone(9f, .5f, () =>
                    {
                        Ring(hero.position, Hdr("FF6A1E"), 2.4f, .5f, .8f);
                        foreach (var foe in FoesNear(hero.position, 2.6f)) { Damage(foe, SpellPower * .45f, true); ApplyFoeBurn(foe, 2f); }
                    });
                    break;
                case "es+ge": // Muralha Glacial
                    guardTime = 6f; guardReflect = .3f; glacialTime = 6f;
                    CastGrimoireBarrier(Ink("9ADCFF"));
                    barrier = Mathf.Max(barrier, MaxNow * .25f);
                    Zone(6f, .4f, () =>
                    {
                        foreach (var foe in FoesNear(hero.position, 1.7f)) ApplyFoeStun(foe, foe.boss ? .4f : 1.4f);
                    });
                    break;
                case "es+pr": // Falange Sagrada
                {
                    Sfx("hero_charge", 1f, .97f, 1.03f);
                    action = 4; actionTime = .55f; invincible = .9f; landed = false;
                    dash = forward; PlayHero("Charge", 1.6f, true);
                    barrier = Mathf.Max(barrier, MaxNow * .2f);
                    var done = new HashSet<Opponent>();
                    Zone(.65f, .06f, () =>
                    {
                        Ring(hero.position, Hdr("FFE57A"), 1.8f, .3f);
                        foreach (var foe in FoesNear(hero.position, 2f))
                            if (done.Add(foe)) { Damage(foe, SpellPower * 2f); ApplyFoeStun(foe, foe.boss ? .8f : 2f); }
                    });
                    break;
                }
                case "cb+mn": // Lâmina Profana
                    profaneTime = 9f;
                    Zone(9f, .25f, () =>
                    {
                        var side = hero.position + Vector3.up * 1.1f + UnityEngine.Random.insideUnitSphere * .7f;
                        FadeQuad(side, PocketFx.SoftDot(), UnityEngine.Random.value < .5f ? Hdr("FFE57A") : Hdr("9A2AE0"), .55f, .45f, -.3f);
                        foreach (var foe in FoesNear(hero.position, 3f)) foe.broken = Mathf.Max(foe.broken, 1f);
                    });
                    break;
                case "sc+rs": // Maré da Alvorada
                {
                    Sfx("hero_heal", 1f, .85f, .92f);
                    var done = new HashSet<Opponent>();
                    float radius = .5f;
                    Zone(.8f, .1f, () =>
                    {
                        radius += .9f;
                        Ring(centre, Hdr("7FE0FF"), radius, .35f, .4f);
                        foreach (var foe in FoesNear(centre, radius)) if (done.Add(foe)) Damage(foe, SpellPower * 2.2f);
                    });
                    TreeHeal(.35f); poison = chill = 0;
                    break;
                }
                case "vg+rs": // Coração da Montanha
                {
                    var scale = hero.localScale;
                    hero.localScale = scale * 1.35f;
                    barrier = Mathf.Max(barrier, MaxNow * .3f);
                    var last = hero.position;
                    Zone(10f, .5f, () =>
                    {
                        bool still = Distance(hero.position, last) < .2f;
                        last = hero.position;
                        health = Mathf.Min(MaxNow, health + MaxNow * (still ? .04f : .01f));
                        Ring(hero.position, Hdr("8FCB4A", 1.6f), still ? 1.8f : 1.1f, .5f, .6f);
                    }, null, () => { if (hero) hero.localScale = scale; });
                    break;
                }
                case "ar+pc": // Flecha Arcana
                {
                    Sfx("hero_charge", 1f, 1.25f, 1.32f);
                    var arrow = Bolt(forward, sp * 3f, Hdr("B9A8FF", 2.6f), .5f, 22f, true);
                    arrow.life = .6f;
                    Beam(centre, centre + forward * 12f, Hdr("8C7BFF"), 1f, .4f);
                    arrow.onEnd = at =>
                    {
                        SpellBurst(at, Ink("8C7BFF"), 3.6f); Ring(at, Hdr("8C7BFF"), 3f);
                        foreach (var foe in FoesNear(at, 3f)) Damage(foe, SpellPower * 1.8f);
                    };
                    break;
                }
                case "fg+mt": // Fim dos Tempos
                {
                    var target = FoeNearest(centre, 11f);
                    var at = target != null ? target.body.position : centre + forward * 5f;
                    Schedule(at, forward, 4.5f, 0, 1.3f, sp * 6f, true, false);
                    var rock = Marker("RochaNegra", at + new Vector3(4f, 14f, 2f), new Color(.08f, .03f, .1f), 2.6f, false);
                    SpellLight(rock, rock.position, Ink("B03AFF"), 9f, 5f);
                    var from = rock.position;
                    float t = 0, puff = 0;
                    Zone(1.3f, 0, null, dt =>
                    {
                        t += dt; puff -= dt;
                        if (!rock) return;
                        rock.position = Vector3.Lerp(from, at + Vector3.up, t / 1.3f);
                        if (puff > 0) return;
                        puff = .05f;
                        FadeQuad(rock.position, PocketFx.SoftDot(), Hdr("7A1FA0"), 3.2f, .5f, -.4f);
                    }, () =>
                    {
                        SpellBurst(at, Ink("B03AFF"), 8f); Ring(at, Hdr("B03AFF"), 5f, .8f, 1.8f);
                        FadeFlashLight(at + Vector3.up * 2f, Ink("B03AFF"), 14f, 7f, .6f);
                        shake = Mathf.Max(shake, .6f);
                        foreach (var foe in FoesNear(at, 4.5f)) ApplyFoeBurn(foe, 4f);
                    }, rock);
                    break;
                }
                case "ge+fu": // Furacão de Gelo
                    Barrage(3.4f, true, true, Hdr("9ADCFF"), foe => ApplyFoeSlow(foe, 2f));
                    break;
                case "el+cd": // Rajada Trovejante
                    Repeat(4, .14f, i =>
                    {
                        var first = FoeNearest(hero.position, 10f);
                        Sfx("hero_charge", .5f, 1.5f, 1.65f);
                        if (first != null) Chain(hero.position, first, 4, SpellPower * .8f, Hdr("8FE6FF"), false);
                        else Bolt(forward, SpellPower, Hdr("8FE6FF"));
                    });
                    break;
                case "or+so": // Totem da Névoa
                    Totem(Ink("8A78C8"), 9f, true, false, true);
                    Cloud(Move(centre, forward * 2.2f), 3.2f, 9f, new Color(.42f, .38f, .6f, 1f), foe => ApplyFoeSlow(foe, 1f));
                    break;
                case "sg+ap": // Carnificina
                    Repeat(3, .28f, i =>
                    {
                        Spin(3.3f, SpellPower * 1.25f, Hdr("E0525A"));
                        foreach (var foe in FoesNear(hero.position, 3.3f)) Bleed(foe, 5f, SpellPower * .45f, Ink("E0525A"));
                    });
                    break;
                case "vn+fg": // Pira Tóxica
                {
                    var at = Move(centre, forward * 3.2f);
                    Cloud(at, 3.2f, 2.5f, Ink("8FCB4A"), foe => { Bleed(foe, 2f, SpellPower * .4f, Ink("8FCB4A")); ApplyFoeSlow(foe, 1f); }, null, () =>
                    {
                        SpellBurst(at, Ink("FF7A2A"), 6f); Ring(at, Hdr("FF7A2A"), 4f, .6f);
                        shake = Mathf.Max(shake, .35f);
                        foreach (var foe in FoesNear(at, 4f)) { Damage(foe, SpellPower * 3f); ApplyFoeBurn(foe, 4f); }
                    });
                    break;
                }
                case "so+ar": // Passo Fantasma
                {
                    Sfx("hero_dodge", 1f, .9f, .96f);
                    var from = hero.position;
                    hero.position = Move(hero.position, forward * 5f);
                    invincible = Mathf.Max(invincible, .6f);
                    Beam(from, hero.position, Hdr("6A3FD0"), 1.1f, .35f);
                    var shade = Marker("Sombra", from + Vector3.up, Ink("3A2160"), .9f);
                    Zone(.8f, 0, null, null, () =>
                    {
                        SpellBurst(from, Ink("8C5BFF"), 4f); Ring(from, Hdr("8C5BFF"), 3f);
                        foreach (var foe in FoesNear(from, 3f)) Damage(foe, SpellPower * 2.6f);
                    }, shade);
                    break;
                }
                case "md+pr": // Sentença do Carrasco
                {
                    var target = foes.Where(f => f.hp > 0 && f.body && Distance(f.body.position, centre) <= 11f)
                        .OrderByDescending(f => f.hp).FirstOrDefault();
                    if (target == null) break;
                    target.mark = 6f; ApplyFoeStun(target, target.boss ? 1f : 1.6f);
                    Ring(target.body.position, Hdr("E0525A"), 2f, .9f, -.3f);
                    Zone(.9f, 0, null, null, () =>
                    {
                        if (target.hp <= 0 || !target.body) return;
                        var at = target.body.position;
                        FadeOrientedQuad("Martelo", at + Vector3.up * 2.2f, Quaternion.Euler(90f, 0, 0), new Vector3(1.4f, 1f, 4.5f),
                            SpearLanceTexture(), true, Hdr("FFE57A", 2.8f), .35f, .2f);
                        SpellBurst(at, Ink("FFD464"), 3.4f); shake = Mathf.Max(shake, .45f);
                        // Abaixo de 30% de vida (fora chefes) o martelo executa.
                        Damage(target, !target.boss && target.hp < target.max * .3f ? target.hp * 2f : SpellPower * 5f, false, true);
                    });
                    break;
                }
            }
        }

        void UpdateTreePowers(float dt)
        {
            guardTime = Mathf.Max(0, guardTime - dt); evadeTime = Mathf.Max(0, evadeTime - dt);
            fireArmTime = Mathf.Max(0, fireArmTime - dt); profaneTime = Mathf.Max(0, profaneTime - dt);
            slowSelfTime = Mathf.Max(0, slowSelfTime - dt); glacialTime = Mathf.Max(0, glacialTime - dt);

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
                FadeQuad(next, PocketFx.SoftDot(), s.color, .55f, .16f, -.5f);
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
                if (b.heals) health = Mathf.Min(MaxNow, health + b.perSecond * .2f);
                DotDamage(b.foe, b.perSecond * .5f);
            }
        }

        // Aplica a build ao golpe recebido; devolve true quando ele é desviado.
        bool TreeReceive(ref float amount, Opponent foe)
        {
            float evade = (evadeTime > 0 ? evadeChance : 0) + PassiveEvade;
            if (evade > 0 && UnityEngine.Random.value < evade)
            {
                PopNumber(hero.position + Vector3.up * 1.9f, 0, Ink("9FF0D0"), .12f, " esquivou");
                invincible = .25f;
                return true;
            }
            amount *= PassiveArmor;
            if (guardTime > 0)
            {
                if (guardReflect > 0 && foe != null && foe.hp > 0) Damage(foe, amount * guardReflect);
                amount *= .6f;
            }
            if (glacialTime > 0 && foe != null) ApplyFoeStun(foe, foe.boss ? .4f : 1.4f);
            PassiveStruck(foe);
            return false;
        }

        // Teimosia (Segundo Fôlego nível 3): evita a morte uma vez por sala.
        void TreeSecondWind()
        {
            if (health > 0 || teimosiaArea == fighting) return;
            var state = TreeState;
            if (state.level[PocketTree.Index("vg")] < 3) return;
            teimosiaArea = fighting;
            health = 1;
            TreeHeal(.3f);
            invincible = Mathf.Max(invincible, 1.2f);
            Say("Teimosia!", 1.4f);
        }
    }
}
