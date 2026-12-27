using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Arsenal: tipos de arma, loja toda aberta, escudos, grimórios permanentes,
    // projéteis e zonas no chão. Base: MAGIAS_ARMAS_BUILDS.md.
    public sealed partial class PocketGame
    {
        enum ArmKind { Sword, Axe, Hammer, Daggers, Spear, Halberd, Bow, Staff, Wand, Fists }

        sealed class ArmType
        {
            public string name, text;
            public float speed, damage, reach, dot;
            public bool oneHand, ranged;
        }

        // Dano já desconta o alcance: armas à distância batem um pouco menos.
        static readonly ArmType[] ArmTypes =
        {
            new() { name = "Espada", speed = 1f, damage = 1f, reach = 2.5f, dot = .15f, oneHand = true, text = "Equilibrada. O 3º golpe atordoa de leve." },
            new() { name = "Machado", speed = .8f, damage = 1.25f, reach = 2.7f, dot = 0f, oneHand = true, text = "Pesado. O 3º golpe gira e acerta em volta." },
            new() { name = "Martelo", speed = .7f, damage = 1.4f, reach = 2.7f, dot = .2f, text = "Muito pesado. O 3º golpe atordoa e solta onda de choque." },
            new() { name = "Adagas", speed = 1.5f, damage = .65f, reach = 1.9f, dot = .3f, text = "Rápidas e curtas. O 3º golpe atravessa para as costas do alvo." },
            new() { name = "Lança", speed = .9f, damage = 1.05f, reach = 3.8f, dot = .75f, text = "Alcance longo e estreito. O 3º golpe empurra longe." },
            new() { name = "Alabarda", speed = .75f, damage = 1.25f, reach = 3.2f, dot = -.1f, text = "Arco largo. O 3º golpe puxa os inimigos para perto." },
            new() { name = "Arco", speed = .9f, damage = .95f, reach = 7.5f, dot = .15f, ranged = true, text = "Flechas à distância. A 3ª atravessa todos." },
            new() { name = "Cajado", speed = .7f, damage = 1.15f, reach = 7f, dot = .15f, ranged = true, text = "Orbes que explodem em área. A 3ª explosão é maior." },
            new() { name = "Varinha", speed = 1.3f, damage = .65f, reach = 7f, dot = .15f, oneHand = true, ranged = true, text = "Disparos rápidos que carregam o especial mais depressa." },
            new() { name = "Punhos", speed = 1.6f, damage = .6f, reach = 1.8f, dot = .3f, text = "Muito rápidos. O 3º golpe cura um pouco." },
        };

        sealed class Ware
        {
            public string id, name, model, tint, text;
            public int price, tier, kind; // kind: 0-9 arma, ShieldTab escudo, GrimoireTab grimório
        }

        const int ShieldTab = 10, GrimoireTab = 11;
        static List<Ware> wares;
        static List<Ware> Wares => wares ??= BuildWares();

        static List<Ware> BuildWares()
        {
            var list = new List<Ware>();
            void Add(int kind, string name, string model, string tint, int price, string text = null) =>
                list.Add(new Ware { id = kind + ":" + name, name = name, model = model, tint = tint, price = price, kind = kind, tier = list.Count(w => w.kind == kind), text = text });
            Add(0, "Espada de Aço", "sword_B", "C9D6E8", 80);
            Add(0, "Espada Dourada", "sword_E", "FFD45E", 200);
            Add(0, "Lâmina Gélida", "sword_C", "8FD8FF", 350);
            Add(1, "Machado de Lenha", "axe_A", "FFFFFF", 100);
            Add(1, "Machado de Osso", "axe_B", "D8C3A5", 220);
            Add(1, "Machado de Brasa", "axe_C", "FF9A5C", 350);
            Add(2, "Martelo de Ferro", "hammer_A", "FFFFFF", 100);
            Add(2, "Martelo de Sino", "hammer_B", "C9D6E8", 220);
            Add(2, "Martelo Solar", "hammer_C", "FFB070", 360);
            Add(3, "Adagas Gêmeas", "dagger_A", "FFFFFF", 90);
            Add(3, "Adagas de Prata", "dagger_B", "DCE6F2", 200);
            Add(3, "Presas de Víbora", "dagger_A", "8FD18A", 340);
            Add(4, "Lança de Vigia", "spear_A", "FFFFFF", 90);
            Add(4, "Lança Gélida", "spear_A", "A7DCFF", 200);
            Add(4, "Lança do Sol", "spear_A", "FFD45E", 340);
            Add(5, "Alabarda", "halberd", "FFFFFF", 100);
            Add(5, "Alabarda Rubra", "halberd", "FF9A5C", 220);
            Add(5, "Alabarda Arcana", "halberd", "C79BEA", 350);
            Add(6, "Arco Curto", "bow_A_withString", "FFFFFF", 90);
            Add(6, "Arco Longo", "bow_B_withString", "FFFFFF", 200);
            Add(6, "Arco Dourado", "bow_A_withString", "FFD45E", 340);
            Add(7, "Cajado de Aprendiz", "staff_A", "FFFFFF", 100);
            Add(7, "Cajado do Bosque", "staff_B", "FFFFFF", 220);
            Add(7, "Cajado Astral", "staff_A", "9FE8E0", 340);
            Add(8, "Varinha Simples", "wand_A", "FFFFFF", 90);
            Add(8, "Varinha Gélida", "wand_A", "8FD8FF", 200);
            Add(8, "Varinha Fênix", "wand_A", "FFB070", 340);
            Add(9, "Soqueiras", "fistweapon_A", "FFFFFF", 80);
            Add(9, "Garras de Ferro", "fistweapon_B", "FFFFFF", 200);
            Add(9, "Punhos do Sol", "fistweapon_B", "FFD45E", 340);
            Add(ShieldTab, "Broquel", "shield_A", "FFFFFF", 80, "5% menos dano. Guarda perfeita dá 8 de barreira.");
            Add(ShieldTab, "Escudo de Torre", "shield_B", "FFFFFF", 200, "8% menos dano. Guarda dá 14 de barreira e atordoa mais.");
            Add(ShieldTab, "Égide Espelhada", "shield_C", "FFFFFF", 340, "10% menos dano. Guarda dá 20 de barreira e devolve o golpe.");
            Add(GrimoireTab, "Grimório das Brasas", null, "FF7A38", 250, "Queimaduras duram o dobro.");
            Add(GrimoireTab, "Grimório do Inverno", null, "8FD8FF", 250, "Inimigos lentos recebem 15% mais dano.");
            Add(GrimoireTab, "Grimório do Jardineiro", null, "8FD18A", 250, "Orbes de vida aparecem com mais frequência.");
            Add(GrimoireTab, "Grimório do Vigia", null, "C9D6E8", 250, "Ao entrar em cada sala nova, ganha barreira de 12% da vida.");
            Add(GrimoireTab, "Grimório do Ladrão", null, "C79BEA", 250, "Esquivar no último instante carrega 35 de especial.");
            Add(GrimoireTab, "Grimório da Margem", null, "FFD45E", 250, "A primeira bênção de cada partida vale em dobro.");
            return list;
        }

        static Ware FindWare(string id) => string.IsNullOrEmpty(id) ? null : Wares.Find(w => w.id == id);

        // Escolhas da partida (salvas em BonusFields).
        string runArm, runShield, runGrimoire;

        ArmKind Kind => FindWare(runArm) is { } w ? (ArmKind)w.kind : ArmKind.Sword;
        ArmType Arm => ArmTypes[(int)Kind];
        float ArmBonus => FindWare(runArm) is { } w ? 1 + w.tier * .05f : 1;
        Ware RunShield => AllowsShield(runArm) ? FindWare(runShield) : null;
        bool Grimoire(string name) => runGrimoire == GrimoireTab + ":" + name;
        bool OwnsWare(Ware w) => journal.armory != null && journal.armory.Contains(w.id);

        string EquippedWare(Ware w) => w.kind == ShieldTab ? journal.shield : w.kind == GrimoireTab ? journal.grimoire : journal.arm;

        void EquipWare(Ware w)
        {
            string value = w == null ? "" : w.id;
            if (w == null) return;
            if (w.kind == ShieldTab) journal.shield = EquippedWare(w) == value ? "" : value;
            else if (w.kind == GrimoireTab) journal.grimoire = EquippedWare(w) == value ? "" : value;
            else journal.arm = value;
            journal.Write();
            RefreshHeroWeapons();
        }

        bool BuyWare(Ware w)
        {
            if (w == null || OwnsWare(w) || journal.gold < w.price) return false;
            journal.gold -= w.price;
            journal.armory = (journal.armory ?? Array.Empty<string>()).Append(w.id).ToArray();
            EquipWare(w);
            return true;
        }

        // ---------- golpes ----------
        void HeroHit()
        {
            HitMissionProp();
            var type = Arm;
            var kind = Kind;
            int weapon = journal.weapon;
            bool third = combo == 2;
            float strength = journal.Damage * (third ? 1.8f : 1) * (blessings.Contains("furia") ? FuryPool : 1) * type.damage * ArmBonus;
            strength *= 1 + steelStacks * .10f;

            if (type.ranged) FireWeapon(kind, strength, third);
            else MeleeHit(kind, type, strength, third);

            if (third && weapon == 2)
            {
                // Pena Arcana: o 3º golpe solta um projétil que atravessa.
                bool strong = journal.nodes[4] >= 2;
                Fire(forward, strength * (strong ? .85f : .6f), 15f, strong ? .9f : .7f, ShotLook.Arcane, pierce: true, third: false);
            }
            if (third && weapon == 5)
                for (int i = -1; i <= 1; i++)
                    Fire(Quaternion.Euler(0, i * 16, 0) * forward, strength * .3f, 17f, .4f, ShotLook.Knife);
            if (third && weapon == 1) glacial = !glacial;
            shadowCrit = 0;
            if (third && blessings.Contains("eco")) Schedule(hero.position, forward, 3.2f, 3.2f, .08f, strength * (doubledBlessing == "eco" ? .8f : .4f), true, false);
        }

        void MeleeHit(ArmKind kind, ArmType type, float strength, bool third)
        {
            float reach = type.reach + (third ? .5f : 0);
            float dot = third ? type.dot - .25f : type.dot;
            float degrees = kind == ArmKind.Spear ? 50f : third ? 190f : 130f;
            if (third && kind == ArmKind.Axe) { dot = -1.1f; reach = 2.9f; degrees = 360f; }
            if (third && kind == ArmKind.Halberd) { dot = -.3f; reach = 3.6f; degrees = 220f; }
            if (spell == SpellBlade) BladeSwing(reach, degrees);
            else SpawnSwoosh(hero.position, forward, reach, degrees, new Color(.95f, .97f, 1f, .70f));
            if (kind == ArmKind.Daggers || kind == ArmKind.Fists)
                SpawnSwoosh(hero.position + Vector3.up * .25f, Quaternion.Euler(0, third ? -30 : 30, 0) * forward, reach * .8f, 80f, new Color(.95f, .97f, 1f, .55f));

            var hit = new List<Opponent>();
            Opponent first = null;
            foreach (var foe in foes.ToArray())
            {
                Vector3 delta = Flat(foe.body.position - hero.position);
                if (foe.hp <= 0 || delta.magnitude > reach || ConstructionBlocks(hero.position, foe.body.position) || (delta.sqrMagnitude > .25f && Vector3.Dot(delta.normalized, forward) < dot)) continue;
                hit.Add(foe);
                first ??= foe;
                StrikeFoe(foe, strength, third, delta.sqrMagnitude > .01f ? delta.normalized : forward, kind);
            }

            if (third && kind == ArmKind.Hammer)
            {
                var center = hero.position + forward * 1.6f;
                SpellBurst(center, new Color(1f, .75f, .4f), 2.6f);
                shake = Mathf.Max(shake, .3f);
                foreach (var foe in foes.ToArray())
                {
                    if (foe.hp <= 0 || hit.Contains(foe) || Distance(foe.body.position, center) > 2.6f) continue;
                    Damage(foe, strength * .5f);
                    if (foe.hp > 0) ApplyFoeStun(foe, .8f);
                }
            }
            if (third && kind == ArmKind.Daggers && first != null && first.body && first.hp > 0) StepBehind(first);
            if (third && kind == ArmKind.Fists && hit.Count > 0) health = Mathf.Min(MaxNow, health + 2);
        }

        void StepBehind(Opponent foe)
        {
            var through = Flat(foe.body.position - hero.position).normalized;
            var goal = foe.body.position + through * (foe.data.radius + .9f);
            var at = hero.position;
            var from = at;
            for (int i = 0; i < 10 && Distance(at, goal) > .2f; i++)
            {
                var next = Move(at, Flat(goal - at).normalized * Mathf.Min(.45f, Distance(at, goal)));
                if (next == at) break;
                at = next;
            }
            if (at == from) return;
            hero.position = at;
            forward = -through;
            hero.rotation = Quaternion.LookRotation(forward);
            SpellBurst(from, new Color(.6f, .4f, 1f), 1.2f);
        }

        // Efeitos de um acerto, iguais para lâmina e projétil.
        void StrikeFoe(Opponent foe, float strength, bool third, Vector3 direction, ArmKind kind)
        {
            int weapon = journal.weapon;
            bool crit = UnityEngine.Random.value < Mathf.Min(.6f, journal.Crit + MissionCrit(foe)) + (weapon == 5 && Vector3.Dot(foe.body.forward, direction) > .6f ? .25f : 0);
            crit |= shadowCrit > 0;
            float damage = strength * (crit ? 1.5f + journal.attributes[1] * .06f : 1);
            Vector3 hitAt = foe.body ? foe.body.position : hero.position + direction * 1.5f;
            Damage(foe, damage, false, crit);
            if (spell == SpellBlade) VfxFireBladeHit(hitAt, third || crit);
            float weight = kind == ArmKind.Hammer || kind == ArmKind.Axe ? 1.4f : kind == ArmKind.Daggers || kind == ArmKind.Fists ? .6f : 1f;
            hitStop = Mathf.Max(hitStop, (crit ? .11f : third ? .08f : .045f) * weight);
            shake = Mathf.Max(shake, (crit ? .3f : third ? .2f : .08f) * weight);
            if (foe.hp > 0) foe.push = direction * (third || crit ? 9f : 5f) * weight * (foe.boss ? .12f : foe.elite ? .5f : 1f);
            if (radiant > 0 || (crit && journal.nodes[18] > 0)) health = Mathf.Min(MaxNow, health + (radiant > 0 ? 2 : 2.5f));
            if (foe.hp > 0 && (spell == SpellBlade || blessings.Contains("brasa") || anvilBurn || journal.SetBook == 1)) ApplyFoeBurn(foe, 3);
            if (foe.hp > 0 && weapon == 3) foe.poison = 3;
            if (foe.hp > 0 && weapon == 1 && third)
            {
                if (glacial) ApplyFoeSlow(foe, 2); else ApplyFoeBurn(foe, 3);
            }
            SealHit(third, crit, foe, damage);
            if (!third) return;
            if (weapon == 3 && foe.hp > 0) { ApplyFoeStun(foe, .8f); Roots(foe, .8f, new Color(.36f, .55f, .2f)); }
            if (weapon == 4)
            {
                health = Mathf.Min(MaxNow, health + 3);
                SpellBurst(foe.body.position, new Color(1f, .85f, .35f), 1.4f);
            }
            if (foe.hp <= 0) return;
            if (kind == ArmKind.Sword) ApplyFoeStun(foe, .26f);
            else if (kind == ArmKind.Hammer) ApplyFoeStun(foe, 1f);
            else if (kind == ArmKind.Spear) foe.push = direction * 17f * (foe.boss ? .12f : foe.elite ? .5f : 1f);
            else if (kind == ArmKind.Halberd) foe.push = -direction * 9f * (foe.boss ? .1f : foe.elite ? .5f : 1f);
        }

        // ---------- projéteis ----------
        enum ShotLook { Arrow, Orb, Spark, Arcane, Knife }

        sealed class Shot
        {
            public Transform body;
            public ParticleSystem sparks;
            public Vector3 direction;
            public float speed, life, damage, blast, charge;
            public bool pierce, third;
            public ShotLook look;
            public ArmKind kind;
            public readonly HashSet<Opponent> hit = new();
        }

        readonly List<Shot> shots = new();

        void FireWeapon(ArmKind kind, float strength, bool third)
        {
            if (kind == ArmKind.Bow) Fire(forward, strength, 19f, .42f, ShotLook.Arrow, pierce: third, third: third, kind: kind);
            else if (kind == ArmKind.Staff) Fire(forward, strength, 11f, .65f, ShotLook.Orb, third: third, blast: third ? 2.3f : 1.4f, kind: kind);
            else Fire(forward, strength, 17f, .42f, ShotLook.Spark, third: third, charge: .6f, kind: kind);
        }

        static Color ShotColour(ShotLook look) => look switch
        {
            ShotLook.Arrow => new Color(1f, .93f, .7f),
            ShotLook.Orb => new Color(.45f, .85f, 1f),
            ShotLook.Spark => new Color(1f, .6f, .95f),
            ShotLook.Knife => new Color(.75f, .55f, 1f),
            _ => new Color(.6f, .45f, 1f)
        };

        void Fire(Vector3 direction, float damage, float speed, float life, ShotLook look, bool pierce = false, bool third = false,
            float blast = 0, float charge = 0, ArmKind? kind = null)
        {
            if (!world || !hero) return;
            direction = Flat(direction).normalized;
            var go = new GameObject("Projetil");
            go.transform.SetParent(world, false);
            go.transform.position = hero.position + Vector3.up * 1.15f + direction * .7f;
            go.transform.rotation = Quaternion.LookRotation(direction);
            var colour = ShotColour(look);

            var trail = go.AddComponent<TrailRenderer>();
            trail.material = PocketFx.Mat(true, PocketFx.SoftDot(), "shottrail");
            trail.time = look == ShotLook.Arrow || look == ShotLook.Knife ? .12f : .2f;
            trail.minVertexDistance = .08f; trail.numCapVertices = 3;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, look == ShotLook.Orb ? .6f : look == ShotLook.Arcane ? .5f : .2f), new Keyframe(1, 0));
            trail.startColor = new Color(colour.r, colour.g, colour.b, .95f);
            trail.endColor = new Color(colour.r, colour.g, colour.b, 0);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (look == ShotLook.Arrow || look == ShotLook.Knife)
            {
                var asset = Resources.Load<GameObject>("Pocket/Models/weapons/" + (look == ShotLook.Arrow ? "arrow_A" : "dagger_B"));
                if (asset)
                {
                    var model = Instantiate(asset, go.transform, false);
                    model.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    model.transform.localScale *= look == ShotLook.Arrow ? 1.5f : .9f;
                    var texture = Resources.Load<Texture2D>("Pocket/Models/weapons/weapons_bits_texture");
                    foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => WeaponMaterial("shot", texture, Color.white, null)).ToArray();
                }
            }
            else
            {
                float size = look == ShotLook.Orb ? 1.1f : look == ShotLook.Arcane ? 1f : .6f;
                foreach (var (tex, s, tint) in new[] { ("light_02", size, colour), ("star_06", size * .6f, Color.white) })
                {
                    var core = PocketFx.Make("Nucleo", go.transform, go.transform.position, true, VfxPackTex(tex));
                    var main = core.main; main.simulationSpace = ParticleSystemSimulationSpace.Local;
                    main.startSpeed = 0; main.startLifetime = 9f; main.startSize = s; main.startColor = tint; main.maxParticles = 1;
                    var emission = core.emission; emission.enabled = false;
                    core.Play();
                    core.Emit(1);
                }
            }
            shots.Add(new Shot
            {
                body = go.transform, direction = direction, speed = speed, life = life, damage = damage, pierce = pierce, third = third,
                blast = blast, charge = charge, look = look, kind = kind ?? Kind,
                sparks = Stream("VFX_TiroFaiscas", "star_04", Color.Lerp(colour, Color.white, .5f), colour, .35f, .2f, .4f, .1f, 20)
            });
            FadeQuad(go.transform.position, VfxPackTex("flare_01"), colour * 1.8f, third ? 1.8f : 1.1f, .12f, 2f, false);
        }

        void UpdateShots(float dt)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                if (!s.body) { shots.RemoveAt(i); continue; }
                s.life -= dt;
                var from = s.body.position;
                var to = from + s.direction * s.speed * dt;
                bool gone = s.life <= 0 || ConstructionBlocks(from - Vector3.up * 1.15f, to - Vector3.up * 1.15f);
                s.body.position = to;
                Puff(s.sparks, to, UnityEngine.Random.insideUnitSphere * .6f);
                if (!gone)
                    foreach (var foe in foes.ToArray())
                    {
                        if (foe.hp <= 0 || !foe.body || s.hit.Contains(foe) || Distance(foe.body.position, to) > foe.data.radius + .4f) continue;
                        s.hit.Add(foe);
                        if (s.blast > 0) { gone = true; break; }
                        StrikeFoe(foe, s.damage, s.third, s.direction, s.kind);
                        if (s.charge > 0) special = Mathf.Min(100, special + s.damage * .27f * s.charge);
                        FadeQuad(to, VfxPackTex("star_06"), ShotColour(s.look) * 2f, 1.3f, .15f, 2f, false);
                        if (!s.pierce) { gone = true; break; }
                    }
                if (!gone) continue;
                if (s.blast > 0)
                {
                    var ground = new Vector3(to.x, hero.position.y, to.z);
                    SpellBurst(ground, ShotColour(s.look), s.blast);
                    foreach (var foe in foes.ToArray())
                        if (foe.hp > 0 && foe.body && Distance(foe.body.position, ground) <= s.blast + foe.data.radius)
                            StrikeFoe(foe, s.damage, s.third, Flat(foe.body.position - ground).normalized, s.kind);
                }
                if (s.sparks) Destroy(s.sparks.gameObject, .6f);
                Destroy(s.body.gameObject);
                shots.RemoveAt(i);
            }
        }

        // ---------- zonas no chão (Rastro Volátil, Cataclismo) e raízes ----------
        sealed class GroundZone
        {
            public Vector3 center;
            public float life, radius, tick, damage;
            public bool pull;
            public ParticleSystem fx;
        }
        sealed class RootRig { public GameObject body; public float life; }

        readonly List<GroundZone> groundZones = new();
        readonly List<RootRig> roots = new();

        void ResetArsenal()
        {
            shots.Clear(); groundZones.Clear(); roots.Clear();
        }

        void FirePatch(Vector3 center, float damage)
        {
            if (!world) return;
            groundZones.Add(new GroundZone { center = center, life = 2.5f, radius = 1.1f, damage = damage, fx = Tongues("VFX_RastroVolatil", .5f, 1.1f, 40) });
            FadeQuad(center + Vector3.up * .08f, VfxPackTex("light_02"), new Color(1.6f, .5f, .1f, .9f), 2.6f, 2.5f, 0);
        }

        void Vortex(Vector3 center, float life)
        {
            if (!world) return;
            groundZones.Add(new GroundZone { center = center, life = life, radius = 5f, pull = true, fx = Stream("VFX_Vortice", "star_06", Color.white, new Color(.5f, .3f, 1f), .5f, .35f, 0, 0, 80) });
            FadeQuad(center + Vector3.up * .1f, PocketVfxTex.Ring(), new Color(1.4f, .9f, 3f, 1f), 8f, life, -.7f);
        }

        void Roots(Opponent foe, float seconds, Color colour)
        {
            if (!world || foe == null || !foe.body) return;
            var root = new GameObject("Raizes");
            root.transform.SetParent(world, false);
            root.transform.position = foe.body.position;
            float size = Mathf.Max(.7f, foe.data.radius * 1.6f);
            for (int i = 0; i < 6; i++)
            {
                var out_ = Quaternion.Euler(0, i * 60 + 15, 0) * Vector3.forward;
                var from = foe.body.position + out_ * size;
                var mid = foe.body.position + out_ * size * .75f + Vector3.up * .8f;
                var to = foe.body.position + Quaternion.Euler(0, 45, 0) * out_ * size * .25f + Vector3.up * 1.15f;
                var vine = new GameObject("Raiz").AddComponent<LineRenderer>();
                vine.transform.SetParent(root.transform, false);
                vine.material = PocketFx.Mat(false, PocketFx.SoftDot(), "rootvine");
                vine.positionCount = 3;
                vine.SetPositions(new[] { from, mid, to });
                vine.numCapVertices = 3; vine.numCornerVertices = 3;
                vine.startWidth = .24f; vine.endWidth = .06f;
                vine.startColor = colour * .7f; vine.endColor = colour * 1.3f;
                vine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            roots.Add(new RootRig { body = root, life = seconds });
        }

        void UpdateArsenal(float dt)
        {
            if (!hero || !world) return;
            UpdateShots(dt);
            foreach (var f in foes.ToArray())
            {
                if (f.hp <= 0 || !f.body) continue;
                f.stunGuard -= dt;
                f.broken -= dt;
                if (f.poison <= 0) continue;
                f.poison -= dt;
                if (UnityEngine.Random.value < dt * 6) Mote(f.body.position + Vector3.up * (.6f + UnityEngine.Random.value), Ink("8CE05A"), .5f, .14f);
                DotDamage(f, journal.Damage * .25f * dt);
            }
            for (int i = groundZones.Count - 1; i >= 0; i--)
            {
                var z = groundZones[i];
                z.life -= dt; z.tick -= dt;
                if (z.pull)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        var rim = Quaternion.Euler(0, UnityEngine.Random.value * 360, 0) * Vector3.forward * UnityEngine.Random.Range(2f, 4f);
                        Puff(z.fx, z.center + rim + Vector3.up * .5f, -rim * 1.6f + Vector3.Cross(Vector3.up, rim) * 1.2f);
                    }
                    foreach (var f in foes.ToArray())
                    {
                        if (f.hp <= 0 || !f.body) continue;
                        var gap = Flat(z.center - f.body.position);
                        if (gap.magnitude > z.radius || gap.magnitude < .5f) continue;
                        f.body.position = Move(f.body.position, gap.normalized * dt * (f.boss ? .6f : 4f));
                    }
                }
                else
                {
                    if (UnityEngine.Random.value < dt * 18)
                        Puff(z.fx, z.center + new Vector3(UnityEngine.Random.Range(-.8f, .8f), .35f, UnityEngine.Random.Range(-.8f, .8f)), Vector3.up * .5f);
                    if (z.tick <= 0)
                    {
                        z.tick = .4f;
                        foreach (var f in foes.ToArray())
                        {
                            if (f.hp <= 0 || !f.body || Distance(f.body.position, z.center) > z.radius + f.data.radius) continue;
                            DotDamage(f, z.damage);
                            if (f.hp > 0) ApplyFoeBurn(f, 2);
                        }
                    }
                }
                if (z.life > 0) continue;
                if (z.fx) { z.fx.Stop(); Destroy(z.fx.gameObject, 1f); }
                groundZones.RemoveAt(i);
            }
            for (int i = roots.Count - 1; i >= 0; i--)
            {
                roots[i].life -= dt;
                if (roots[i].life > 0 && roots[i].body) continue;
                if (roots[i].body) Destroy(roots[i].body);
                roots.RemoveAt(i);
            }
        }

        // Grimório do Ladrão: a esquiva começou com o golpe quase caindo em cima.
        void PerfectDodge()
        {
            if (!Grimoire("Grimório do Ladrão") || !strikes.Any(s => !s.player && s.delay < .3f && Hits(s, hero.position))) return;
            special = Mathf.Min(100, special + 35);
            Say("Esquiva no último instante!", 1f);
            SpellBurst(hero.position, new Color(.7f, .45f, 1f), 1.8f);
        }
    }
}
