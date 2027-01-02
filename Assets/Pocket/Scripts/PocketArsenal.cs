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
            new() { name = "Cajado", speed = .7f, damage = 1.15f, reach = 7f, dot = .15f, ranged = true, text = "Raio que salta nos inimigos vizinhos. O 3º é mais forte." },
            new() { name = "Varinha", speed = 1.3f, damage = .65f, reach = 7f, dot = .15f, oneHand = true, ranged = true, text = "Disparos rápidos que carregam o especial mais depressa." },
            new() { name = "Punhos", speed = 1.6f, damage = .6f, reach = 1.8f, dot = .3f, text = "Muito rápidos. O 3º golpe cura um pouco." },
        };

        sealed class Ware
        {
            public string id, name, model, tint, text;
            public int price, tier, kind; // kind: 0-9 arma, ShieldTab escudo
            public int[] attr;            // na ordem de PocketTree.AttrNames
        }

        const int ShieldTab = 10;
        static List<Ware> wares;
        static List<Ware> Wares => wares ??= BuildWares();

        static List<Ware> BuildWares()
        {
            var list = new List<Ware>();
            void Add(int kind, string name, string model, string tint, int price, string text, params (int i, int v)[] bonus)
            {
                var attr = new int[PocketTree.AttrCount];
                foreach (var (i, v) in bonus) attr[i] = v;
                list.Add(new Ware
                {
                    id = kind + ":" + name, name = name, model = model, tint = tint, price = price, kind = kind,
                    tier = list.Count(w => w.kind == kind), text = text, attr = attr
                });
            }
            Add(0, "Espada de Aço", "sword_B", "C9D6E8", 80, "Corte equilibrado.", (PocketTree.For, 2), (PocketTree.Vel, 2));
            Add(0, "Espada Dourada", "sword_E", "FFD45E", 200, "Lâmina nobre.", (PocketTree.For, 4), (PocketTree.Vel, 3));
            Add(0, "Lâmina Gélida", "sword_C", "8FD8FF", 350, "Fio coberto de geada.", (PocketTree.For, 5), (PocketTree.Gel, 5));
            Add(1, "Machado de Lenha", "axe_A", "FFFFFF", 100, null, (PocketTree.For, 4));
            Add(1, "Machado de Osso", "axe_B", "D8C3A5", 220, null, (PocketTree.For, 4), (PocketTree.Som, 3));
            Add(1, "Machado de Brasa", "axe_C", "FF9A5C", 350, null, (PocketTree.For, 5), (PocketTree.Fog, 5));
            Add(2, "Martelo de Ferro", "hammer_A", "FFFFFF", 100, null, (PocketTree.For, 2), (PocketTree.Vid, 2));
            Add(2, "Martelo de Sino", "hammer_B", "C9D6E8", 220, null, (PocketTree.For, 4), (PocketTree.Vid, 3));
            Add(2, "Martelo Solar", "hammer_C", "FFB070", 360, null, (PocketTree.For, 5), (PocketTree.Fog, 5));
            Add(3, "Adagas Gêmeas", "dagger_A", "FFFFFF", 90, null, (PocketTree.Vel, 4));
            Add(3, "Adagas de Prata", "dagger_B", "DCE6F2", 200, null, (PocketTree.Vel, 4), (PocketTree.For, 3));
            Add(3, "Presas de Víbora", "dagger_A", "8FD18A", 340, null, (PocketTree.Vel, 5), (PocketTree.Som, 5));
            Add(4, "Lança de Vigia", "spear_A", "FFFFFF", 90, null, (PocketTree.For, 2), (PocketTree.Vel, 2));
            Add(4, "Lança Gélida", "spear_A", "A7DCFF", 200, null, (PocketTree.For, 3), (PocketTree.Gel, 4));
            Add(4, "Lança do Sol", "spear_A", "FFD45E", 340, null, (PocketTree.For, 5), (PocketTree.Nat, 5));
            Add(5, "Alabarda", "halberd", "FFFFFF", 100, null, (PocketTree.For, 2), (PocketTree.Vid, 2));
            Add(5, "Alabarda Rubra", "halberd", "FF9A5C", 220, null, (PocketTree.For, 4), (PocketTree.Fog, 3));
            Add(5, "Alabarda Arcana", "halberd", "C79BEA", 350, null, (PocketTree.For, 5), (PocketTree.Int, 5));
            Add(6, "Arco Curto", "bow_A_withString", "FFFFFF", 90, null, (PocketTree.Vel, 4));
            Add(6, "Arco Longo", "bow_B_withString", "FFFFFF", 200, null, (PocketTree.Vel, 4), (PocketTree.Nat, 3));
            Add(6, "Arco Dourado", "bow_A_withString", "FFD45E", 340, null, (PocketTree.Vel, 6), (PocketTree.Nat, 4));
            Add(7, "Cajado de Aprendiz", "staff_A", "FFFFFF", 100, null, (PocketTree.Int, 4));
            Add(7, "Cajado do Bosque", "staff_B", "FFFFFF", 220, null, (PocketTree.Int, 3), (PocketTree.Nat, 4));
            Add(7, "Cajado Astral", "staff_A", "9FE8E0", 340, null, (PocketTree.Int, 6), (PocketTree.Gel, 4));
            Add(8, "Varinha Simples", "wand_A", "FFFFFF", 90, null, (PocketTree.Int, 2), (PocketTree.Vel, 2));
            Add(8, "Varinha Gélida", "wand_A", "8FD8FF", 200, null, (PocketTree.Int, 3), (PocketTree.Gel, 4));
            Add(8, "Varinha Fênix", "wand_A", "FFB070", 340, null, (PocketTree.Int, 5), (PocketTree.Fog, 5));
            Add(9, "Soqueiras", "fistweapon_A", "FFFFFF", 80, null, (PocketTree.Vel, 2), (PocketTree.Vid, 2));
            Add(9, "Garras de Ferro", "fistweapon_B", "FFFFFF", 200, null, (PocketTree.Vel, 3), (PocketTree.Vid, 4));
            Add(9, "Punhos do Sol", "fistweapon_B", "FFD45E", 340, null, (PocketTree.Vel, 5), (PocketTree.Nat, 5));
            Add(ShieldTab, "Broquel", "shield_A", "FFFFFF", 80, "5% menos dano. Guarda dá 8 de barreira.", (PocketTree.Vid, 4));
            Add(ShieldTab, "Escudo de Torre", "shield_B", "FFFFFF", 200, "8% menos dano. Guarda dá 14 de barreira e atordoa mais.", (PocketTree.Vid, 7));
            Add(ShieldTab, "Égide Espelhada", "shield_C", "FFFFFF", 340, "10% menos dano. Guarda dá 20 de barreira e devolve golpe.", (PocketTree.Vid, 7), (PocketTree.Int, 3));
            return list;
        }

        static Ware FindWare(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var w in Wares) if (w.id == id) return w; // lido a cada quadro: sem lambda
            return null;
        }

        // Escolhas da partida (salvas em BonusFields).
        string runArm, runShield, runGrimoire; // runGrimoire: só para saves de run antigos

        ArmKind Kind => FindWare(runArm) is { } w ? (ArmKind)w.kind : ArmKind.Sword;
        ArmType Arm => ArmTypes[(int)Kind];
        float ArmBonus => FindWare(runArm) is { } w ? 1 + w.tier * .05f : 1;
        Ware RunShield => AllowsShield(runArm) ? FindWare(runShield) : null;
        bool OwnsWare(Ware w) => journal.armory != null && journal.armory.Contains(w.id);

        // ---------- Atributos efetivos (base + arma + escudo se 1 mão) ----------
        int EquipAttr(int index, bool hub = false)
        {
            var arm = FindWare(hub ? journal?.arm : runArm);
            var sh = AllowsShield(hub ? journal?.arm : runArm) ? FindWare(hub ? journal?.shield : runShield) : null;
            return (arm?.attr[index] ?? 0) + (sh?.attr[index] ?? 0);
        }
        int EffAttr(int index, bool hub = false) => (journal != null ? journal.attributes[index] : 0) + EquipAttr(index, hub);
        int[] EffAttrs(bool hub = false)
        {
            var a = new int[PocketTree.AttrCount];
            for (int i = 0; i < a.Length; i++) a[i] = EffAttr(i, hub);
            return a;
        }
        // Multiplicador de um atributo: 2% por ponto nos de dano.
        float Scale(int attr, bool hub = false, float per = .02f) => 1f + EffAttr(attr, hub) * per;
        float EffCooldownMult(bool hub = false) => 1f; // a recarga vem das passivas e das melhorias
        float EffMaxHealth(bool hub = false) => (journal?.MaxHealth ?? 100f) * (Scale(PocketTree.Vid, hub, .03f) + TreeStats.health) + ComputeArmorBonuses().hp;
        float EffDamage(bool hub = false)
        {
            if (journal == null) return 12f;
            return journal.Damage * (1f + TreeStats.damage + ComputeArmorBonuses().damage) * (hub ? 1f : TreeDamageMult);
        }
        float EffMagic(bool hub = false) => Scale(PocketTree.Int, hub) * (1f + TreeStats.magic + ComputeArmorBonuses().magic);
        float EffMove => Mathf.Clamp(5.2f * Scale(PocketTree.Vel, false, .01f) * (grimoireBuffTime > 0 ? 1.35f : 1f), 5.2f, 8.8f) * TreeMoveMult * (1f + TreeStats.move + ComputeArmorBonuses().move);
        float EffRate => Mathf.Min(1.75f, Scale(PocketTree.Vel, false, .01f)) * (1f + TreeStats.rate);
        float EffArmor => ComputeArmorBonuses().armor;
        float EffCrit(bool hub = false) => Mathf.Min(.65f, (journal?.Crit ?? .05f) + TreeStats.crit + ComputeArmorBonuses().crit);

        static string WareStatsSummary(Ware w)
        {
            if (w == null) return "Segue o visual da peça equipada.";
            var parts = new List<string>();
            if (w.kind < ShieldTab && w.tier > 0) parts.Add($"+{w.tier * 5}% Dano");
            for (int i = 0; i < w.attr.Length; i++)
                if (w.attr[i] > 0) parts.Add($"+{w.attr[i]} {PocketTree.AttrNames[i]}");
            string stats = parts.Count > 0 ? string.Join(" · ", parts) : "Dano base do tipo";
            return string.IsNullOrEmpty(w.text) ? stats : $"{stats}\n{w.text}";
        }

        string EquippedWare(Ware w) => w.kind == ShieldTab ? journal.shield : journal.arm;

        void EquipWare(Ware w)
        {
            string value = w == null ? "" : w.id;
            if (w == null) return;
            if (w.kind == ShieldTab) journal.shield = EquippedWare(w) == value ? "" : value;
            else journal.arm = value;
            journal.Write();
            RefreshHeroWeapons();
        }

        // TESTE: loja de equipamentos de graça. Voltar para false antes do lançamento.
        static readonly bool FreeArsenalTest = true;
        int WarePrice(Ware w) => FreeArsenalTest ? 0 : w.price;

        bool BuyWare(Ware w)
        {
            if (w == null || OwnsWare(w) || journal.gold < WarePrice(w)) return false;
            journal.gold -= WarePrice(w);
            journal.armory = (journal.armory ?? Array.Empty<string>()).Append(w.id).ToArray();
            EquipWare(w);
            return true;
        }

        // ---------- ritmo do ataque básico ----------
        // Segurar o botão dá 1, 2, 3 e um respiro; armas pesadas preparam e respiram mais.
        const float ComboLink = .08f;
        float AttackHaste => EffRate * (radiant > 0 ? 1.30f : 1) * (grimoireBuffTime > 0 ? 1.30f : 1);

        static float ComboRest(ArmKind kind) => kind is ArmKind.Daggers or ArmKind.Fists or ArmKind.Wand ? .45f
            : kind is ArmKind.Hammer or ArmKind.Axe or ArmKind.Halberd ? .55f : .50f;

        (float hit, float length) AttackBeat(ArmKind kind, int step)
        {
            if (kind == ArmKind.Hammer) return step == 2 ? (.50f, .95f) : (.36f, .70f);
            if (kind == ArmKind.Halberd) return step == 0 ? (.26f, .54f) : step == 1 ? (.34f, .66f) : (.36f, .80f);
            if (kind == ArmKind.Spear) return step == 0 ? (.24f, .50f) : step == 1 ? (.30f, .60f) : (.34f, .72f);
            float speed = ArmTypes[(int)kind].speed;
            return ((kind == ArmKind.Bow ? .22f : step == 2 ? .34f : .18f) / speed, (step == 2 ? .62f : .40f) / speed);
        }

        // O respiro não pode enfraquecer o herói: o golpe compensa o tempo parado.
        float RhythmBonus(ArmKind kind)
        {
            float before = (.40f + .40f + .62f) / ArmTypes[(int)kind].speed;
            float now = 2 * ComboLink + ComboRest(kind);
            for (int i = 0; i < 3; i++) now += AttackBeat(kind, i).length;
            return now / before;
        }

        // ---------- golpes ----------
        void HeroHit()
        {
            HitMissionProp();
            var type = Arm;
            var kind = Kind;
            int weapon = journal.weapon;
            bool third = combo == 2;
            float baseStat = EffDamage() * (kind is ArmKind.Staff or ArmKind.Wand ? EffMagic() : Scale(PocketTree.For));
            float strength = baseStat * (1f + TreeStats.attack) * (third ? 1.8f : 1) * (blessings.Contains("furia") ? FuryPool : 1) * type.damage * ArmBonus;
            strength *= 1 + steelStacks * .10f;
            strength *= RhythmBonus(kind);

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
            bool thrust = kind == ArmKind.Spear && combo != 1 || kind == ArmKind.Halberd && combo == 0;
            if (thrust) { degrees = 50f; dot = Mathf.Max(dot, .65f); reach = type.reach + (third ? .5f : .3f); }
            if (kind == ArmKind.Spear && combo == 1) { degrees = 150f; dot = .05f; }
            if (third && kind == ArmKind.Axe) { dot = -1.1f; reach = 2.9f; degrees = 360f; }
            if (third && kind == ArmKind.Halberd) { dot = -.3f; reach = 3.6f; degrees = 220f; }
            if (spell == SpellBlade) BladeSwing(reach, degrees);
            else if (kind == ArmKind.Daggers) VfxDaggerCrossSlash(reach, third);
            else if (kind == ArmKind.Fists) VfxFistBlast(reach, third);
            else if (thrust) VfxSpearThrust(reach, third);
            else if (kind == ArmKind.Halberd && combo == 1 || kind == ArmKind.Hammer && combo != 1) VfxOverheadSlash(kind, reach, third);
            else VfxWeaponArc(kind, reach, degrees, third);

            var hit = new List<Opponent>();
            Opponent first = null;
            HitBossConstructs(hero.position, reach, forward, dot, strength);
            foreach (var foe in foes.ToArray())
            {
                Vector3 delta = Flat(foe.body.position - hero.position);
                if (foe.hp <= 0 || delta.magnitude > reach || ConstructionBlocks(hero.position, foe.body.position) || (delta.sqrMagnitude > .25f && Vector3.Dot(delta.normalized, forward) < dot)) continue;
                hit.Add(foe);
                first ??= foe;
                StrikeFoe(foe, strength, third, delta.sqrMagnitude > .01f ? delta.normalized : forward, kind);
                if (spell != SpellBlade) VfxMeleeHitAccent(foe.body.position, kind, third);
            }

            if (third && kind == ArmKind.Hammer)
            {
                var center = hero.position + forward * 1.6f;
                VfxHammerCrater(center, 2.7f);
                shake = Mathf.Max(shake, .32f);
                foreach (var foe in foes.ToArray())
                {
                    if (foe.hp <= 0 || hit.Contains(foe) || Distance(foe.body.position, center) > 2.6f) continue;
                    Damage(foe, strength * .5f);
                    if (foe.hp > 0) ApplyFoeStun(foe, .8f);
                }
            }
            if (third && kind == ArmKind.Daggers && first != null && first.body && first.hp > 0) StepBehind(first);
            if (third && kind == ArmKind.Fists && hit.Count > 0)
            {
                health = Mathf.Min(MaxNow, health + 2);
                VfxHealBurst(hero.position);
            }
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
            VfxDaggerShadowDash(from, at, foe.body.position);
            hero.position = at;
            forward = -through;
            hero.rotation = Quaternion.LookRotation(forward);
        }

        // Efeitos de um acerto, iguais para lâmina e projétil.
        void StrikeFoe(Opponent foe, float strength, bool third, Vector3 direction, ArmKind kind)
        {
            int weapon = journal.weapon;
            bool crit = UnityEngine.Random.value < Mathf.Min(.65f, EffCrit() + MissionCrit(foe)) + (weapon == 5 && Vector3.Dot(foe.body.forward, direction) > .6f ? .25f : 0);
            crit |= shadowCrit > 0;
            float damage = strength * (crit ? 1.5f + TreeStats.critDamage : 1);
            Vector3 hitAt = foe.body ? foe.body.position : hero.position + direction * 1.5f;
            Damage(foe, damage, false, crit);
            PassiveStrike(foe, damage);
            if (spell == SpellBlade && kind != ArmKind.Bow) VfxFireBladeHit(hitAt, third || crit);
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

        // ---------- VFX AAA de golpes corpo a corpo (3 valores: gêmeo escuro + corpo saturado + fio branco) ----------
        static Texture2D shotRibbonTex, spearLanceTex;

        static Texture2D ShotRibbonTexture()
        {
            if (shotRibbonTex) return shotRibbonTex;
            const int w = 256, h = 64;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = Mathf.Abs((y / (float)(h - 1)) * 2f - 1f); // 0 centro, 1 borda
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1); // 0 cabeça, 1 cauda
                    float headFade = Mathf.Clamp01(u / .06f);
                    float tailFade = Mathf.Pow(Mathf.Clamp01(1f - u), .85f);
                    float wave = .12f * Mathf.Sin(u * 28f + v * 4f) + .07f * Mathf.Cos(u * 53f - y * .25f);
                    float core = Mathf.Exp(-Mathf.Pow(v / Mathf.Max(.18f, .42f * tailFade + wave * .2f), 2f));
                    float wisps = Mathf.Clamp01(1f - v * 1.05f) * (.55f + .45f * Mathf.Sin(u * 36f + v * 7f)) * .45f;
                    float a = Mathf.Clamp01((core * 1.05f + wisps) * headFade * tailFade);
                    float hot = Mathf.Lerp(.88f, 1.32f, core * (1f - u * .6f));
                    px[y * w + x] = new Color(hot, hot, hot, a);
                }
            }
            shotRibbonTex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "PocketShotRibbon" };
            shotRibbonTex.SetPixels(px); shotRibbonTex.Apply();
            return shotRibbonTex;
        }

        static Texture2D SpearLanceTexture()
        {
            if (spearLanceTex) return spearLanceTex;
            const int w = 128, h = 256;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 base, 1 ponta da lança/projétil (+Z em FlatQuad)
                float profile = v < .72f ? Mathf.Lerp(.18f, .92f, Mathf.Pow(v / .72f, .65f)) : Mathf.Lerp(.92f, 0f, (v - .72f) / .28f);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                    float norm = profile > .001f ? u / profile : 2f;
                    float body = Mathf.Clamp01(1f - norm) * Mathf.Clamp01(v * 6f);
                    float spine = Mathf.Exp(-Mathf.Pow(u / Mathf.Max(.05f, profile * .26f), 2f)) * Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI);
                    float fins = Mathf.Exp(-Mathf.Pow((norm - .82f) / .16f, 2f)) * Mathf.Clamp01(1f - Mathf.Abs(v - .58f) * 2.4f) * .75f;
                    float a = Mathf.Clamp01(body * .68f + spine * 1.1f + fins);
                    float hot = Mathf.Lerp(.85f, 1.38f, spine);
                    px[y * w + x] = new Color(hot, hot, hot, a);
                }
            }
            spearLanceTex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "PocketSpearLance" };
            spearLanceTex.SetPixels(px); spearLanceTex.Apply();
            return spearLanceTex;
        }

        Fading FadeOrientedQuad(string name, Vector3 pos, Quaternion rot, Vector3 scale, Texture2D tex, bool additive, Color colour, float life, float grow)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(world, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            var mat = new Material(PocketFx.Mat(additive, tex, name + (additive ? "_add" : "_mix")));
            mat.SetColor("_BaseColor", colour);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var f = new Fading { body = go, material = mat, color = colour, life = life, grow = grow };
            fades.Add(f);
            return f;
        }

        (Color dark, Color main, Color edge, Color spark) MeleePalette(ArmKind kind) => kind switch
        {
            ArmKind.Axe => (new Color(.16f, .03f, .01f, .86f), new Color(2.35f, .62f, .12f, .96f), new Color(2.85f, 1.85f, .45f, .98f), new Color(1f, .64f, .18f)),
            ArmKind.Hammer => (new Color(.16f, .08f, .01f, .86f), new Color(2.45f, 1.35f, .22f, .96f), new Color(2.95f, 2.35f, .85f, .98f), new Color(1f, .82f, .32f)),
            ArmKind.Halberd => (new Color(.11f, .02f, .18f, .86f), new Color(1.85f, .52f, 2.65f, .96f), new Color(2.65f, 1.75f, 2.95f, .98f), new Color(.82f, .52f, 1f)),
            _ => (new Color(.02f, .08f, .18f, .84f), new Color(.42f, 1.58f, 2.75f, .96f), new Color(2.25f, 2.75f, 3.05f, .98f), new Color(.55f, .88f, 1f))
        };

        void VfxWeaponArc(ArmKind kind, float reach, float degrees, bool third)
        {
            if (!world || !hero) return;
            Vector3 dir = forward.sqrMagnitude > .001f ? Flat(forward).normalized : Vector3.forward;
            Quaternion look = Quaternion.LookRotation(dir);
            var (dark, main, edge, sparkCol) = MeleePalette(kind);
            float bank = combo == 1 ? -10f : 10f;
            float wide = Mathf.Max(155f, degrees * 1.12f);
            float r = reach * (third ? 1.20f : 1.14f);

            FadeArc(hero.position + Vector3.up * .88f, look * Quaternion.Euler(-4f, 0, bank * .5f),
                r, .26f, 1.24f, Mathf.Min(360f, wide + 12f), FireSlashTexture(), false, dark, .36f, .45f);
            FadeArc(hero.position + Vector3.up * .08f, look,
                r, .42f, 1.16f, wide, FireSlashTexture(), true, new Color(main.r * .55f, main.g * .55f, main.b * .55f, .55f), .38f, .38f);
            FadeArc(hero.position + Vector3.up * 1.00f, look * Quaternion.Euler(-6f, 0, bank),
                r, .30f, 1.18f, wide, FireSlashTexture(), true, main, .30f, .78f);
            FadeArc(hero.position + Vector3.up * 1.05f, look * Quaternion.Euler(-6f, 0, bank),
                r, .86f, 1.18f, wide * .95f, PocketVfxTex.SlashArc(), true, edge, .18f, .88f);

            if (third && kind == ArmKind.Axe)
                FadeQuad(hero.position + Vector3.up * .12f, PocketVfxTex.Ring(), main, reach * 1.75f, .38f, 2.2f);

            var sparks = OneShotFx("VFX_ArcoArmaFaiscas", hero.position + Vector3.up, true, EmberStreakTexture(), .65f);
            if (sparks)
            {
                var sm = sparks.main; sm.maxParticles = 24; sm.gravityModifier = .65f;
                var sc = sparks.colorOverLifetime; sc.enabled = true;
                sc.color = PocketFx.Fade(Color.white, sparkCol, 1f, .04f, .48f);
                var ssz = sparks.sizeOverLifetime; ssz.enabled = true;
                ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
                var sr = sparks.GetComponent<ParticleSystemRenderer>();
                sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 2.6f; sr.velocityScale = .13f;
                int count = third ? 20 : 14;
                for (int i = 0; i < count; i++)
                {
                    var ray = Quaternion.Euler(0, UnityEngine.Random.Range(-wide * .5f, wide * .5f), 0) * dir;
                    Vector3 tangent = Vector3.Cross(Vector3.up, ray) * (combo == 1 ? -1f : 1f);
                    Vector3 vel = third && kind == ArmKind.Halberd
                        ? -ray * UnityEngine.Random.Range(3.2f, 6.2f) + tangent * 2.2f
                        : tangent * UnityEngine.Random.Range(3.2f, 6.5f) + ray * UnityEngine.Random.Range(1.2f, 2.8f);
                    sm.startLifetime = UnityEngine.Random.Range(.22f, .42f);
                    sm.startSize = UnityEngine.Random.Range(.14f, .26f);
                    Puff(sparks, hero.position + Vector3.up * .98f + ray * (r * UnityEngine.Random.Range(.82f, 1.14f)),
                        vel + Vector3.up * UnityEngine.Random.Range(-.1f, 1.2f));
                }
            }
            FadeFlashLight(hero.position + dir * (reach * .6f) + Vector3.up * 1.2f, sparkCol, reach * 2.3f, third ? 3.8f : 2.8f, .18f);
        }

        // Adagas: corte cruzado duplo em X com gêmeo escuro, lâminas esmeralda-prata e riscas velozes.
        void VfxDaggerCrossSlash(float reach, bool third)
        {
            if (!world || !hero) return;
            Vector3 dir = forward.sqrMagnitude > .001f ? Flat(forward).normalized : Vector3.forward;
            Quaternion look = Quaternion.LookRotation(dir);
            float r = Mathf.Max(2.45f, reach * 1.24f);
            Color dark = new Color(.03f, .14f, .11f, .88f);
            Color main = third ? new Color(.55f, 2.65f, 1.65f, .98f) : new Color(.45f, 2.35f, 1.85f, .96f);
            Color edge = new Color(2.35f, 2.95f, 2.65f, 1f);
            Vector3 origin = hero.position + dir * .35f;

            foreach (float tilt in new[] { 24f, -24f })
            {
                Quaternion rot = look * Quaternion.Euler(tilt * .35f, tilt * .45f, tilt);
                FadeArc(origin + Vector3.up * .92f, rot, r, .22f, 1.24f, 152f, FireSlashTexture(), false, dark, .32f, .52f);
                FadeArc(origin + Vector3.up * .98f, rot, r, .28f, 1.18f, 146f, FireSlashTexture(), true, main, .26f, .92f);
                FadeArc(origin + Vector3.up * 1.02f, rot, r, .84f, 1.18f, 140f, PocketVfxTex.SlashArc(), true, edge, .16f, 1.05f);
            }
            // Estocada frontal em cruz para leitura imediata de longe na câmera do celular.
            FadeOrientedQuad("AdagaPontaSombra", origin + dir * (r * .62f) + Vector3.up * .94f, look,
                new Vector3(1.55f, 1f, r * 1.08f), SpearLanceTexture(), false, dark, .28f, .65f);
            FadeOrientedQuad("AdagaPontaLuz", origin + dir * (r * .66f) + Vector3.up * .98f, look,
                new Vector3(1.25f, 1f, r * 1.12f), SpearLanceTexture(), true, main, .22f, .95f);

            var sparks = OneShotFx("VFX_AdagasFaiscas", origin + Vector3.up, true, EmberStreakTexture(), .55f);
            if (sparks)
            {
                var sm = sparks.main; sm.maxParticles = 22; sm.gravityModifier = .3f;
                var sc = sparks.colorOverLifetime; sc.enabled = true;
                sc.color = PocketFx.Fade(Color.white, new Color(.35f, 1f, .72f), 1f, .03f, .45f);
                var ssz = sparks.sizeOverLifetime; ssz.enabled = true;
                ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
                var sr = sparks.GetComponent<ParticleSystemRenderer>();
                sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 3.1f; sr.velocityScale = .16f;
                for (int i = 0; i < (third ? 20 : 14); i++)
                {
                    var spread = Quaternion.Euler(0, UnityEngine.Random.Range(-48f, 48f), 0) * dir;
                    sm.startLifetime = UnityEngine.Random.Range(.18f, .34f);
                    sm.startSize = UnityEngine.Random.Range(.13f, .25f);
                    Puff(sparks, origin + Vector3.up * UnityEngine.Random.Range(.75f, 1.2f) + spread * .6f,
                        spread * UnityEngine.Random.Range(5.5f, 9.8f) + Vector3.up * UnityEngine.Random.Range(-.2f, .9f));
                }
            }
            FadeFlashLight(origin + dir * 1.1f + Vector3.up * 1.15f, new Color(.4f, 1f, .75f), 4.8f, third ? 4.0f : 3.0f, .18f);
        }

        void VfxDaggerShadowDash(Vector3 from, Vector3 to, Vector3 foePos)
        {
            if (!world) return;
            Vector3 span = Flat(to - from);
            float len = Mathf.Max(1.2f, span.magnitude);
            Quaternion look = Quaternion.LookRotation(span.sqrMagnitude > .001f ? span.normalized : forward);
            Vector3 mid = Vector3.Lerp(from, to, .5f);
            FadeOrientedQuad("PassoSombraBase", mid + Vector3.up * .88f, look, new Vector3(1.65f, 1f, len + 1.1f),
                SpearLanceTexture(), false, new Color(.06f, .02f, .14f, .88f), .42f, .25f);
            FadeOrientedQuad("PassoSombraFeixe", mid + Vector3.up * .96f, look, new Vector3(1.18f, 1f, len + 1.2f),
                SpearLanceTexture(), true, new Color(.75f, 2.55f, 1.85f, .96f), .34f, .35f);
            FadeQuad(from + Vector3.up * .12f, PocketVfxTex.Ring(), new Color(.55f, 2.25f, 1.65f, .95f), 1.75f, .36f, 3.2f);
            FadeQuad(to + Vector3.up * .12f, PocketVfxTex.Ring(), new Color(.65f, 2.55f, 1.85f, 1f), 1.95f, .38f, 3.6f);
            FadeQuad(foePos + Vector3.up * 1.05f, VfxPackTex("slash_02"), new Color(1.1f, 2.85f, 2.05f, 1f), 2.35f, .26f, 1.8f, false);
        }

        // Punhos: rajada dupla de ondas de impacto de chi dourado-âmbar à frente do herói.
        void VfxFistBlast(float reach, bool third)
        {
            if (!world || !hero) return;
            Vector3 dir = forward.sqrMagnitude > .001f ? Flat(forward).normalized : Vector3.forward;
            Quaternion look = Quaternion.LookRotation(dir);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float r = Mathf.Max(2.35f, reach * 1.25f);
            Color dark = new Color(.16f, .06f, .01f, .86f);
            Color gold = third ? new Color(2.65f, 1.95f, .42f, .98f) : new Color(2.45f, 1.45f, .24f, .96f);

            foreach (float s in new[] { -.34f, .34f })
            {
                Vector3 fist = hero.position + side * s + dir * .45f + Vector3.up * .98f;
                FadeOrientedQuad("SocoSombra", fist + dir * (r * .44f) - Vector3.up * .05f, look,
                    new Vector3(1.45f, 1f, r * .98f), SpearLanceTexture(), false, dark, .28f, .65f);
                FadeOrientedQuad("SocoCone", fist + dir * (r * .48f), look,
                    new Vector3(1.18f, 1f, r * 1.04f), SpearLanceTexture(), true, gold, .24f, 1.05f);
            }
            // Ondas sônicas verticais atravessadas pelo soco.
            Quaternion ringRot = look * Quaternion.Euler(90f, 0, 0);
            FadeOrientedQuad("SocoOnda1", hero.position + dir * 1.05f + Vector3.up * 1.0f, ringRot,
                new Vector3(1.45f, 1f, 1.45f), PocketVfxTex.Ring(), true, new Color(2.75f, 2.25f, .75f, .96f), .24f, 2.8f);
            FadeOrientedQuad("SocoOnda2", hero.position + dir * 1.75f + Vector3.up * 1.0f, ringRot,
                new Vector3(1.85f, 1f, 1.85f), PocketVfxTex.Ring(), true, gold, .28f, 3.2f);
            FadeQuad(hero.position + dir * 1.25f + Vector3.up * .10f, PocketVfxTex.Ring(), gold, 1.85f, .30f, 3.4f);

            var sparks = OneShotFx("VFX_PunhosFaiscas", hero.position + Vector3.up, true, EmberStreakTexture(), .55f);
            if (sparks)
            {
                var sm = sparks.main; sm.maxParticles = 20; sm.gravityModifier = .4f;
                var sc = sparks.colorOverLifetime; sc.enabled = true;
                sc.color = PocketFx.Fade(Color.white, new Color(1f, .74f, .18f), 1f, .03f, .45f);
                var ssz = sparks.sizeOverLifetime; ssz.enabled = true;
                ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
                var sr = sparks.GetComponent<ParticleSystemRenderer>();
                sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 2.8f; sr.velocityScale = .14f;
                for (int i = 0; i < (third ? 18 : 12); i++)
                {
                    var spread = Quaternion.Euler(0, UnityEngine.Random.Range(-36f, 36f), 0) * dir;
                    sm.startLifetime = UnityEngine.Random.Range(.18f, .34f);
                    sm.startSize = UnityEngine.Random.Range(.14f, .26f);
                    Puff(sparks, hero.position + Vector3.up * 1.0f + dir * .65f,
                        spread * UnityEngine.Random.Range(5.2f, 9.4f) + Vector3.up * UnityEngine.Random.Range(-.2f, 1.0f));
                }
            }
            FadeFlashLight(hero.position + dir * 1.3f + Vector3.up * 1.15f, new Color(1f, .78f, .25f), 4.6f, 3.4f, .18f);
        }

        // Lança: estocada perfurante longa com lança de energia, gêmeo escuro e anéis de vento sônico.
        // Golpe de cima para baixo: meia-lua em pé e o impacto no chão à frente.
        void VfxOverheadSlash(ArmKind kind, float reach, bool third)
        {
            if (!world || !hero) return;
            var dir = forward.sqrMagnitude > .001f ? Flat(forward).normalized : Vector3.forward;
            var look = Quaternion.LookRotation(dir);
            var (dark, main, edge, spark) = MeleePalette(kind);
            var chest = hero.position + Vector3.up * .95f;
            float r = reach * (third ? .95f : .82f);
            FadeArc(chest, look * Quaternion.Euler(0, 0, 82f), r, .35f, 1.16f, 170f, FireSlashTexture(), false, dark, .30f, .45f);
            FadeArc(chest, look * Quaternion.Euler(0, 0, 90f), r, .42f, 1.14f, 160f, FireSlashTexture(), true, main, .28f, .7f);
            FadeArc(chest, look * Quaternion.Euler(0, 0, 90f), r, .84f, 1.14f, 150f, PocketVfxTex.SlashArc(), true, edge, .18f, .8f);
            var ground = hero.position + dir * (reach * .62f);
            FadeOrientedQuad("ImpactoChao", ground + Vector3.up * .08f, look, new Vector3(2.1f, 1f, 2.1f), VfxPackTex("scorch_01"), false, new Color(.12f, .07f, .02f, .7f), .6f, .25f);
            FadeQuad(ground + Vector3.up * .11f, PocketVfxTex.Ring(), main, kind == ArmKind.Hammer ? 2.4f : 1.7f, .28f, 2.4f);
            VfxDodgeDust(ground, dir);
            FadeFlashLight(ground + Vector3.up, spark, 3.6f, 2.6f, .16f);
        }

        void VfxSpearThrust(float reach, bool third)
        {
            if (!world || !hero) return;
            Vector3 dir = forward.sqrMagnitude > .001f ? Flat(forward).normalized : Vector3.forward;
            Quaternion look = Quaternion.LookRotation(dir);
            float len = reach * (third ? 1.22f : 1.14f);
            Color dark = new Color(.02f, .08f, .16f, .88f);
            Color body = third ? new Color(2.55f, 1.95f, .48f, .98f) : new Color(.48f, 1.85f, 2.85f, .96f);
            Color core = new Color(2.75f, 2.85f, 3.05f, 1f);
            Vector3 mid = hero.position + dir * (len * .54f);

            FadeOrientedQuad("LancaSombra", mid + Vector3.up * .92f, look, new Vector3(1.85f, 1f, len), SpearLanceTexture(), false, dark, .34f, .32f);
            FadeOrientedQuad("LancaChao", mid + Vector3.up * .09f, look, new Vector3(1.45f, 1f, len * .95f), SpearLanceTexture(), true,
                new Color(body.r * .5f, body.g * .5f, body.b * .5f, .55f), .36f, .28f);
            FadeOrientedQuad("LancaCorpo", mid + Vector3.up * 1.00f, look, new Vector3(1.42f, 1f, len * 1.04f), SpearLanceTexture(), true, body, .28f, .45f);
            FadeOrientedQuad("LancaNucleo", mid + dir * .22f + Vector3.up * 1.04f, look, new Vector3(.64f, 1f, len * 1.08f), SpearLanceTexture(), true, core, .18f, .52f);

            Quaternion ringRot = look * Quaternion.Euler(90f, 0, 0);
            FadeOrientedQuad("LancaAnel1", hero.position + dir * 1.25f + Vector3.up * 1.0f, ringRot,
                new Vector3(1.55f, 1f, 1.55f), PocketVfxTex.Ring(), true, core, .24f, 2.6f);
            FadeOrientedQuad("LancaAnel2", hero.position + dir * (len * .62f) + Vector3.up * 1.0f, ringRot,
                new Vector3(1.95f, 1f, 1.95f), PocketVfxTex.Ring(), true, body, .28f, 3.0f);

            var sparks = OneShotFx("VFX_LancaFaiscas", hero.position + Vector3.up, true, EmberStreakTexture(), .6f);
            if (sparks)
            {
                var sm = sparks.main; sm.maxParticles = 22; sm.gravityModifier = .25f;
                var sc = sparks.colorOverLifetime; sc.enabled = true;
                sc.color = PocketFx.Fade(Color.white, third ? new Color(1f, .82f, .3f) : new Color(.45f, .88f, 1f), 1f, .03f, .48f);
                var ssz = sparks.sizeOverLifetime; ssz.enabled = true;
                ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
                var sr = sparks.GetComponent<ParticleSystemRenderer>();
                sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 3.4f; sr.velocityScale = .16f;
                for (int i = 0; i < 18; i++)
                {
                    var cone = Quaternion.Euler(0, UnityEngine.Random.Range(-16f, 16f), 0) * dir;
                    sm.startLifetime = UnityEngine.Random.Range(.18f, .36f);
                    sm.startSize = UnityEngine.Random.Range(.13f, .24f);
                    Puff(sparks, hero.position + Vector3.up * 1.0f + dir * UnityEngine.Random.Range(.8f, len * .85f),
                        cone * UnityEngine.Random.Range(6.5f, 12.5f) + Vector3.up * UnityEngine.Random.Range(-.2f, .7f));
                }
            }
            FadeFlashLight(mid + Vector3.up * 1.2f, third ? new Color(1f, .82f, .3f) : new Color(.45f, .88f, 1f), len * 1.4f, 3.6f, .18f);
        }

        void VfxMeleeHitAccent(Vector3 foePos, ArmKind kind, bool heavy)
        {
            if (!world) return;
            float s = heavy ? 1.25f : 1f;
            Color accent = kind == ArmKind.Daggers ? new Color(.55f, 2.55f, 1.75f, 1f)
                : kind == ArmKind.Fists ? new Color(2.65f, 1.85f, .38f, 1f)
                : kind == ArmKind.Halberd ? new Color(2.05f, .75f, 2.75f, 1f)
                : kind == ArmKind.Axe || kind == ArmKind.Hammer ? new Color(2.55f, 1.35f, .28f, 1f)
                : new Color(.85f, 2.15f, 2.95f, 1f);
            FadeQuad(foePos + Vector3.up * .11f, PocketVfxTex.Ring(), accent, 1.55f * s, .28f, 3.8f);
            string slashTex = kind == ArmKind.Daggers ? "slash_02" : kind == ArmKind.Fists ? "muzzle_03" : "star_06";
            FadeQuad(foePos + Vector3.up * 1.0f, VfxPackTex(slashTex), accent, 1.75f * s, .18f, 2.4f, false);
        }

        void VfxHammerCrater(Vector3 center, float radius)
        {
            if (!world) return;
            Vector3 floor = center + Vector3.up * .10f;
            FadeOrientedQuad("CrateraSombra", floor, Quaternion.identity, new Vector3(radius * 1.85f, 1f, radius * 1.85f),
                VfxPackTex("scorch_01"), false, new Color(.14f, .06f, .01f, .82f), .75f, .25f);
            SpellBurst(center, new Color(1f, .75f, .32f), radius);
            FadeQuad(floor + Vector3.up * .03f, VfxPackTex("circle_01"), new Color(2.65f, 1.85f, .45f, .95f), radius * 1.15f, .34f, 4.2f);
        }

        // ---------- projéteis (3 valores: gêmeo escuro + núcleo/aura brilhante + rastro duplo preservado + clarão + explosão) ----------
        enum ShotLook { Arrow, Orb, Spark, Arcane, Knife }

        sealed class Shot
        {
            public Transform body, head, spinRing;
            public TrailRenderer coreTrail, wideTrail, darkTrail;
            public ParticleSystem sparks, flames;
            public Vector3 direction;
            public float speed, life, damage, blast, charge, ringClock;
            public bool pierce, third;
            public ShotLook look;
            public ArmKind kind;
            public ArrowEnchant arrowEnchant;
            public readonly HashSet<Opponent> hit = new();
        }

        readonly List<Shot> shots = new();

        void FireWeapon(ArmKind kind, float strength, bool third)
        {
            if (kind == ArmKind.Bow) Fire(forward, strength, 19f, .44f, ShotLook.Arrow, pierce: third, third: third, kind: kind);
            else if (kind == ArmKind.Staff) StaffBolt(strength, third);
            else Fire(forward, strength, 17f, .44f, ShotLook.Spark, third: third, charge: .6f, kind: kind);
        }

        // Cajado: um raio instantâneo, a evolução da faísca da varinha. Atinge o primeiro alvo da linha e salta nos vizinhos.
        void StaffBolt(float strength, bool third)
        {
            if (!world || !hero) return;
            var dir = Flat(forward).normalized;
            var origin = hero.position;
            var end = origin + dir * 7.8f;
            Opponent target = null;
            for (float d = .5f; d <= 7.8f && target == null; d += .25f)
            {
                var at = origin + dir * d;
                if (ConstructionBlocks(origin, at)) { end = at; break; }
                foreach (var foe in foes)
                    if (foe.hp > 0 && foe.body && Distance(foe.body.position, at) <= foe.data.radius + .45f) { target = foe; end = foe.body.position; break; }
            }
            float blast = third ? 2.5f : 1.6f;
            var from = origin + Vector3.up * 1.45f + dir * .6f;
            var tip = new Vector3(end.x, (target != null ? end.y : origin.y) + 1.0f, end.z);
            PocketBolt.Cast(world, from, tip, third ? .34f : .24f, third ? 2 : 1);
            FadeQuad(tip, VfxPackTex("star_06"), new Color(1.5f, 2.0f, 3.0f, 1f), third ? 1.5f : 1.05f, .14f, 2.0f, false);
            FadeQuad(new Vector3(tip.x, origin.y + .1f, tip.z), PocketVfxTex.Ring(), new Color(.45f, .8f, 1.8f, .8f), blast * .9f, .22f, 2.0f);
            FadeFlashLight(tip, new Color(.55f, .75f, 1f), 4f, third ? 3f : 2.2f, .14f);
            var ground = new Vector3(tip.x, origin.y, tip.z);
            foreach (var foe in foes.ToArray())
            {
                if (foe.hp <= 0 || !foe.body || Distance(foe.body.position, ground) > blast + foe.data.radius) continue;
                if (foe != target) PocketBolt.Cast(world, tip, foe.body.position + Vector3.up, .10f, 0);
                var away = Flat(foe.body.position - ground);
                StrikeFoe(foe, strength, third, away.sqrMagnitude > .01f ? away.normalized : dir, ArmKind.Staff);
            }
        }

        static Color ShotColour(ShotLook look) => look switch
        {
            ShotLook.Arrow => new Color(1f, .74f, .16f),
            ShotLook.Orb => new Color(.18f, .78f, 1f),
            ShotLook.Spark => new Color(1f, .26f, .84f),
            ShotLook.Knife => new Color(.38f, .96f, .66f),
            _ => new Color(.58f, .36f, 1f)
        };

        static Color ShotAccent(ShotLook look) => look switch
        {
            ShotLook.Arrow => new Color(1f, .38f, .05f),
            ShotLook.Orb => new Color(.12f, .34f, 1f),
            ShotLook.Spark => new Color(.52f, .16f, 1f),
            ShotLook.Knife => new Color(.12f, .62f, .48f),
            _ => new Color(.34f, .14f, .92f)
        };

        static Color ShotDark(ShotLook look) => look switch
        {
            ShotLook.Arrow => new Color(.18f, .07f, .01f, .86f),
            ShotLook.Orb => new Color(.02f, .08f, .22f, .88f),
            ShotLook.Spark => new Color(.16f, .02f, .20f, .88f),
            ShotLook.Knife => new Color(.02f, .14f, .10f, .85f),
            _ => new Color(.09f, .03f, .18f, .86f)
        };

        static TrailRenderer MakeShotTrail(Transform parent, string name, bool additive, Texture2D tex, float time, float width, Color start, Color end, Vector3 localOffset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            var tr = go.AddComponent<TrailRenderer>();
            tr.material = PocketFx.Mat(additive, tex, name);
            tr.textureMode = LineTextureMode.Stretch;
            tr.time = time;
            tr.minVertexDistance = .06f;
            tr.numCapVertices = 3;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, width * .85f), new Keyframe(.18f, width), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(start.r, start.g, start.b), 0f), new GradientColorKey(new Color(end.r, end.g, end.b), .65f), new GradientColorKey(new Color(end.r * .5f, end.g * .5f, end.b * .5f), 1f) },
                new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(start.a * .82f, .38f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tr;
        }

        static GameObject AddHeadQuad(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 scale, Texture2D tex, bool additive, Color hdrColor)
        {
            var q = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            q.transform.SetParent(parent, false);
            q.transform.SetLocalPositionAndRotation(localPos, localRot);
            q.transform.localScale = scale;
            q.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            var mat = new Material(PocketFx.Mat(additive, tex, "head_" + name));
            mat.SetColor("_BaseColor", hdrColor);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q;
        }

        void VfxShotMuzzle(Vector3 pos, Vector3 dir, ShotLook look, bool third, ArrowEnchant arrowEnchant = ArrowEnchant.None)
        {
            if (!world) return;
            Color primary = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).primary : ShotColour(look);
            Color accent = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).accent : ShotAccent(look);
            Color dark = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).dark : ShotDark(look);
            float s = third ? 1.32f : 1f;
            Quaternion rot = Quaternion.LookRotation(dir);
            Quaternion ringRot = rot * Quaternion.Euler(90f, 0, 0);

            if (look == ShotLook.Arrow)
            {
                // Estalo limpo da corda do arco + anel de vento fino + faíscas na cor do encantamento (nunca orbe).
                FadeOrientedQuad("ArcoEstaloAnel", pos + dir * .12f, ringRot, new Vector3(.95f * s, 1f, .95f * s),
                    PocketVfxTex.Ring(), true, Color.Lerp(primary, Color.white, .45f) * 2.1f, .18f, 2.2f);
                var bowSparks = OneShotFx("VFX_ArcoDisparo", pos, true, EmberStreakTexture(), .42f);
                if (bowSparks)
                {
                    var bm = bowSparks.main; bm.maxParticles = 12; bm.gravityModifier = .25f;
                    var bc = bowSparks.colorOverLifetime; bc.enabled = true;
                    bc.color = PocketFx.Fade(Color.white, accent, 1f, .03f, .45f);
                    var bsz = bowSparks.sizeOverLifetime; bsz.enabled = true;
                    bsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
                    var br = bowSparks.GetComponent<ParticleSystemRenderer>();
                    br.renderMode = ParticleSystemRenderMode.Stretch; br.lengthScale = 2.4f; br.velocityScale = .12f;
                    for (int i = 0; i < (arrowEnchant != ArrowEnchant.None ? 10 : 6); i++)
                    {
                        var cone = Quaternion.Euler(UnityEngine.Random.Range(-14f, 14f), UnityEngine.Random.Range(-22f, 22f), 0) * dir;
                        bm.startLifetime = UnityEngine.Random.Range(.12f, .24f);
                        bm.startSize = UnityEngine.Random.Range(.10f, .18f) * s;
                        Puff(bowSparks, pos, cone * UnityEngine.Random.Range(4.0f, 7.6f));
                    }
                }
                if (arrowEnchant != ArrowEnchant.None)
                    FadeFlashLight(pos + Vector3.up * .2f, primary, 3.6f * s, 2.4f, .14f);
                return;
            }

            // 1. Gêmeo escuro + cone direcional de disparo + anel vertical de boca.
            FadeOrientedQuad("DisparoSombra", pos + dir * .45f - Vector3.up * .04f, rot, new Vector3(1.55f * s, 1f, 2.05f * s),
                SpearLanceTexture(), false, dark, .26f, .85f);
            FadeOrientedQuad("DisparoCone", pos + dir * .55f, rot, new Vector3(1.25f * s, 1f, 2.15f * s),
                SpearLanceTexture(), true, primary * 2.55f, .22f, 1.45f);
            FadeOrientedQuad("DisparoAnel", pos + dir * .15f, ringRot, new Vector3(1.45f * s, 1f, 1.45f * s),
                PocketVfxTex.Ring(), true, Color.Lerp(primary, Color.white, .35f) * 2.4f, .26f, 2.8f);

            // 2. Assinatura visual própria por arma no momento do disparo.
            Vector3 feet = new Vector3(pos.x, hero ? hero.position.y + .09f : pos.y - 1f, pos.z);
            if (look == ShotLook.Orb)
            {
                FadeQuad(feet, PocketFx.SoftDot(), primary * 2.35f, 2.35f * s, .34f, 1.35f);
                FadeQuad(pos, VfxPackTex("flare_01"), Color.Lerp(primary, Color.white, .45f) * 2.5f, 2.15f * s, .24f, 2.4f, false);
            }
            else
            {
                FadeQuad(pos, VfxPackTex("magic_05"), primary * 2.55f, 1.95f * s, .24f, 2.5f, false);
                FadeQuad(pos, VfxPackTex("star_06"), Color.Lerp(primary, Color.white, .6f) * 2.6f, 1.45f * s, .18f, 2.2f, false);
            }

            // 3. Fagulhas rápidas de saída + luz curta de disparo.
            var burst = OneShotFx("VFX_BocaDisparo", pos, true, EmberStreakTexture(), .48f);
            if (burst)
            {
                var bm = burst.main; bm.maxParticles = 14; bm.gravityModifier = .2f;
                var bc = burst.colorOverLifetime; bc.enabled = true;
                bc.color = PocketFx.Fade(Color.white, accent, 1f, .03f, .45f);
                var bsz = burst.sizeOverLifetime; bsz.enabled = true;
                bsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
                var br = burst.GetComponent<ParticleSystemRenderer>();
                br.renderMode = ParticleSystemRenderMode.Stretch; br.lengthScale = 2.6f; br.velocityScale = .14f;
                for (int i = 0; i < (third ? 12 : 8); i++)
                {
                    var cone = Quaternion.Euler(UnityEngine.Random.Range(-18f, 18f), UnityEngine.Random.Range(-28f, 28f), 0) * dir;
                    bm.startLifetime = UnityEngine.Random.Range(.14f, .28f);
                    bm.startSize = UnityEngine.Random.Range(.12f, .22f) * s;
                    Puff(burst, pos, cone * UnityEngine.Random.Range(4.5f, 8.8f));
                }
            }
            FadeFlashLight(pos + Vector3.up * .25f, primary, 5.2f * s, third ? 4.2f : 3.2f, .20f);
        }

        void VfxShotImpact(Vector3 hitPos, Vector3 dir, ShotLook look, bool third, float blast, ArrowEnchant arrowEnchant = ArrowEnchant.None)
        {
            if (!world) return;
            Color primary = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).primary : ShotColour(look);
            Color accent = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).accent : ShotAccent(look);
            Color dark = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).dark : ShotDark(look);
            float baseY = hero ? hero.position.y : hitPos.y - 1.05f;
            if (board != null) baseY = board.Height(hitPos.x, hitPos.z);
            Vector3 floor = new Vector3(hitPos.x, baseY + .10f, hitPos.z);
            Vector3 chest = new Vector3(hitPos.x, baseY + 1.02f, hitPos.z);
            Quaternion rot = Quaternion.LookRotation(dir.sqrMagnitude > .001f ? dir : Vector3.forward);

            if (blast > 0)
            {
                // Explosão em área do Cajado (cratera escura + runa nítida + ondas concêntricas + colunas ascendentes, sem estourar o centro para branco).
                float r = blast * (third ? 1.15f : 1.05f);
                FadeOrientedQuad("OrbeCrateraSombra", floor, Quaternion.identity, new Vector3(r * 2.10f, 1f, r * 2.10f),
                    VfxPackTex("scorch_01"), false, new Color(.02f, .06f, .18f, .92f), .62f, .32f);
                FadeQuad(floor + Vector3.up * .02f, ImpactTex(), new Color(.22f, 1.45f, 2.35f, .96f), r * 1.78f, .48f, 1.35f);
                FadeQuad(floor + Vector3.up * .04f, PocketVfxTex.Ring(), new Color(.45f, 1.85f, 2.75f, 1f), r * 1.35f, .42f, 4.8f);
                FadeQuad(floor + Vector3.up * .05f, VfxPackTex("circle_01"), accent * 1.75f, r * .92f, .30f, 3.6f);
                FadeQuad(chest, VfxPackTex("star_06"), new Color(.75f, 2.05f, 2.85f, .92f), r * 1.15f, .18f, 2.4f, false);

                var plumes = OneShotFx("VFX_OrbeColunas", floor, true, VfxPackTex("flame_02"), .72f);
                if (plumes)
                {
                    var pm = plumes.main; pm.maxParticles = 16; pm.gravityModifier = -.55f;
                    var pc = plumes.colorOverLifetime; pc.enabled = true;
                    pc.color = PocketFx.Fade(new Color(.25f, .88f, 1f), accent, .92f, .05f, .45f);
                    var psz = plumes.sizeOverLifetime; psz.enabled = true;
                    psz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .45f), new Keyframe(.26f, 1.15f), new Keyframe(1, .10f)));
                    int count = third ? 14 : 10;
                    for (int i = 0; i < count; i++)
                    {
                        float a = (i / (float)count) * 360f + UnityEngine.Random.Range(-12f, 12f);
                        var away = Quaternion.Euler(0, a, 0) * Vector3.forward;
                        pm.startLifetime = UnityEngine.Random.Range(.28f, .50f);
                        pm.startSize = UnityEngine.Random.Range(.68f, 1.18f) * (third ? 1.15f : 1f);
                        pm.startRotation = UnityEngine.Random.Range(-.28f, .28f);
                        Puff(plumes, floor + away * (r * .42f) + Vector3.up * .35f,
                            away * UnityEngine.Random.Range(1.4f, 3.0f) + Vector3.up * UnityEngine.Random.Range(1.8f, 3.8f));
                    }
                }
                var sparks = OneShotFx("VFX_OrbeFaiscas", chest, true, EmberStreakTexture(), .70f);
                if (sparks)
                {
                    var sm = sparks.main; sm.maxParticles = 24; sm.gravityModifier = .45f;
                    var sc = sparks.colorOverLifetime; sc.enabled = true;
                    sc.color = PocketFx.Fade(new Color(.75f, .96f, 1f), primary, 1f, .04f, .50f);
                    var ssz = sparks.sizeOverLifetime; ssz.enabled = true;
                    ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
                    var sr = sparks.GetComponent<ParticleSystemRenderer>();
                    sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 2.6f; sr.velocityScale = .14f;
                    for (int i = 0; i < 20; i++)
                    {
                        var away = UnityEngine.Random.onUnitSphere; away.y = Mathf.Abs(away.y) * .8f + .2f;
                        sm.startLifetime = UnityEngine.Random.Range(.24f, .48f);
                        sm.startSize = UnityEngine.Random.Range(.14f, .26f);
                        Puff(sparks, chest, away.normalized * UnityEngine.Random.Range(3.8f, 8.2f));
                    }
                }
                FadeFlashLight(chest + Vector3.up * .5f, primary, r * 2.5f, 4.2f, .22f);
                return;
            }

            float s = third ? 1.32f : 1.05f;
            // 1. Gêmeo escuro de impacto + anel de choque no piso + estrela/clarão frontal.
            FadeOrientedQuad("ImpactoTiroSombra", floor, Quaternion.identity, new Vector3(1.95f * s, 1f, 1.95f * s),
                VfxPackTex("scorch_02"), false, dark, .42f, .45f);
            FadeQuad(floor + Vector3.up * .03f, PocketVfxTex.Ring(), primary * 2.65f, 1.65f * s, .34f, 4.4f);

            if (look == ShotLook.Arrow || look == ShotLook.Knife)
            {
                // Estalo perfurante de impacto da flecha; se encantada com Brasa, adiciona labareda de queimadura.
                FadeOrientedQuad("ImpactoFlechaAnel", chest, rot * Quaternion.Euler(90f, 0, 0), new Vector3(1.15f * s, 1f, 1.15f * s),
                    PocketVfxTex.Ring(), true, Color.Lerp(primary, Color.white, .45f) * 2.4f, .22f, 2.8f);
                FadeQuad(chest, VfxPackTex("star_08"), primary * 2.6f, 1.45f * s, .16f, 2.2f, false);
                if (look == ShotLook.Arrow && arrowEnchant == ArrowEnchant.Fire)
                    VfxFireBladeHit(new Vector3(hitPos.x, baseY, hitPos.z), third);
            }
            else
            {
                // Estouro arcano da Varinha / Pena Arcana.
                FadeQuad(floor + Vector3.up * .04f, VfxPackTex("magic_05"), Color.Lerp(primary, Color.white, .3f) * 2.5f, 1.55f * s, .28f, 2.8f);
                FadeQuad(chest, VfxPackTex("flare_01"), primary * 2.75f, 2.25f * s, .20f, 3.0f, false);
                FadeQuad(chest, VfxPackTex("star_06"), Color.Lerp(primary, Color.white, .65f) * 2.85f, 1.65f * s, .16f, 2.4f, false);
            }

            var shards = OneShotFx("VFX_ImpactoTiroFaiscas", chest, true, EmberStreakTexture(), .62f);
            if (shards)
            {
                var sm = shards.main; sm.maxParticles = 22; sm.gravityModifier = look == ShotLook.Arrow ? .9f : .35f;
                var sc = shards.colorOverLifetime; sc.enabled = true;
                sc.color = PocketFx.Fade(Color.white, primary, 1f, .04f, .50f);
                var ssz = shards.sizeOverLifetime; ssz.enabled = true;
                ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
                var sr = shards.GetComponent<ParticleSystemRenderer>();
                sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 2.7f; sr.velocityScale = .14f;
                int count = third ? 18 : 14;
                for (int i = 0; i < count; i++)
                {
                    Vector3 away = look == ShotLook.Arrow
                        ? (Quaternion.Euler(UnityEngine.Random.Range(-28f, 28f), UnityEngine.Random.Range(-42f, 42f), 0) * dir)
                        : UnityEngine.Random.onUnitSphere;
                    away.y = Mathf.Abs(away.y) * .75f + .18f;
                    sm.startLifetime = UnityEngine.Random.Range(.20f, .42f);
                    sm.startSize = UnityEngine.Random.Range(.14f, .26f) * s;
                    Puff(shards, chest, away.normalized * UnityEngine.Random.Range(4.4f, 8.8f) * s);
                }
            }
            FadeFlashLight(chest + Vector3.up * .3f, primary, 5.4f * s, third ? 4.4f : 3.4f, .20f);
        }

        void RetireShot(Shot s)
        {
            if (s.sparks) { s.sparks.Stop(); Destroy(s.sparks.gameObject, .65f); }
            if (s.flames) { s.flames.Stop(); Destroy(s.flames.gameObject, .65f); }
            if (!s.body) return;
            if (s.head)
            {
                foreach (var r in s.head.GetComponentsInChildren<MeshRenderer>())
                    if (r.sharedMaterial && r.sharedMaterial.name.StartsWith("head_")) Destroy(r.sharedMaterial);
                s.head.gameObject.SetActive(false);
            }
            float linger = 0f;
            foreach (var tr in new[] { s.coreTrail, s.wideTrail, s.darkTrail })
            {
                if (!tr) continue;
                tr.emitting = false;
                tr.autodestruct = false;
                linger = Mathf.Max(linger, tr.time);
            }
            Destroy(s.body.gameObject, linger + .06f);
        }

        void Fire(Vector3 direction, float damage, float speed, float life, ShotLook look, bool pierce = false, bool third = false,
            float blast = 0, float charge = 0, ArmKind? kind = null)
        {
            if (!world || !hero) return;
            direction = Flat(direction).normalized;
            var go = new GameObject("Projetil");
            go.transform.SetParent(world, false);
            go.transform.position = hero.position + Vector3.up * 1.12f + direction * .72f;
            go.transform.rotation = Quaternion.LookRotation(direction);
            ArrowEnchant arrowEnchant = look == ShotLook.Arrow ? CurrentArrowEnchant() : ArrowEnchant.None;
            Color primary = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).primary : ShotColour(look);
            Color accent = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).accent : ShotAccent(look);
            Color dark = look == ShotLook.Arrow ? ArrowEnchantColors(arrowEnchant).dark : ShotDark(look);
            float mult = third ? 1.28f : 1f;

            // Rastro triplo: para flecha é fino e aerodinâmico (nunca uma orbe); na flecha em chamas o fogo é bem evidente.
            bool fireArrow = look == ShotLook.Arrow && arrowEnchant == ArrowEnchant.Fire;
            float wideW = look == ShotLook.Arrow
                ? (fireArrow ? .54f : arrowEnchant != ArrowEnchant.None ? .36f : .24f) * mult
                : (look == ShotLook.Orb ? 1.05f : look == ShotLook.Arcane ? .78f : look == ShotLook.Spark ? .68f : .42f) * mult;
            float trailTime = look == ShotLook.Orb ? .34f : fireArrow ? .32f : look == ShotLook.Arrow ? .22f : .26f;
            var darkTrail = MakeShotTrail(go.transform, "RastroSombra", false, ShotRibbonTexture(), trailTime * .94f, wideW * (fireArrow ? 1.32f : 1.22f),
                new Color(dark.r, dark.g, dark.b, fireArrow ? .78f : .65f), new Color(dark.r, dark.g, dark.b, 0f), new Vector3(0, -.03f, 0));
            var wideTrail = MakeShotTrail(go.transform, "RastroEnergia", true, ShotRibbonTexture(), trailTime, wideW,
                new Color(primary.r * (fireArrow ? 2.15f : 1.55f), primary.g * (fireArrow ? 2.05f : 1.55f), primary.b * (fireArrow ? 1.85f : 1.55f), .96f),
                new Color(accent.r * (fireArrow ? 1.55f : 1.25f), accent.g * (fireArrow ? 1.35f : 1.25f), accent.b * 1.25f, 0f), Vector3.zero);
            var coreTrail = MakeShotTrail(go.transform, "RastroNucleo", true, PocketFx.SoftDot(), trailTime * (fireArrow ? .82f : .75f), wideW * (fireArrow ? .44f : .34f),
                Color.Lerp(primary, Color.white, fireArrow ? .82f : .75f) * (fireArrow ? 2.55f : 2.0f), new Color(primary.r, primary.g, primary.b, 0f), new Vector3(0, .02f, 0));

            var head = new GameObject("Cabeca").transform;
            head.SetParent(go.transform, false);
            Transform spinRing = null;
            ParticleSystem flames = null;

            if (look == ShotLook.Arrow)
            {
                // Flecha 3D real orientada ao longo do voo (+Z), sem orbe nem quad gigante cobrindo a flecha.
                BuildArrow3D(head, 2.05f * mult, arrowEnchant);
                if (fireArrow)
                    flames = Tongues("VFX_FlechaChamas", .34f, .78f * mult, 72);
            }
            else if (look == ShotLook.Knife)
            {
                var asset = Resources.Load<GameObject>("Pocket/Models/weapons/dagger_B");
                if (asset)
                {
                    var model = Instantiate(asset, head, false);
                    model.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    model.transform.localScale *= 1.15f * mult;
                    var texture = Resources.Load<Texture2D>("Pocket/Models/weapons/weapons_bits_texture");
                    foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => WeaponMaterial("shot", texture, Color.white, null)).ToArray();
                }
                AddHeadQuad(head, "PontaSombra", new Vector3(0, -.03f, .15f), Quaternion.identity,
                    new Vector3(.95f * mult, 1f, 1.55f * mult), SpearLanceTexture(), false, dark);
                AddHeadQuad(head, "PontaEnergia", new Vector3(0, .01f, .18f), Quaternion.identity,
                    new Vector3(.75f * mult, 1f, 1.65f * mult), SpearLanceTexture(), true, primary * 2.35f);
            }
            else
            {
                // Disparo arcano da Varinha / Pena Arcana: gêmeo escuro + lança de plasma + símbolo mágico girando + núcleo estrela.
                AddHeadQuad(head, "BoltSombra", new Vector3(0, -.03f, .05f), Quaternion.identity,
                    new Vector3(1.38f * mult, 1f, 1.75f * mult), VfxPackTex("light_02"), false, dark);
                AddHeadQuad(head, "BoltLanca", new Vector3(0, .01f, .12f), Quaternion.identity,
                    new Vector3(1.08f * mult, 1f, 1.85f * mult), SpearLanceTexture(), true, primary * 2.5f);
                spinRing = AddHeadQuad(head, "BoltSelo", new Vector3(0, .02f, 0), Quaternion.identity,
                    Vector3.one * (1.28f * mult), VfxPackTex("magic_05"), true, Color.Lerp(primary, Color.white, .25f) * 2.35f).transform;
                var core = PocketFx.Make("NucleoEstrela", head, go.transform.position, true, VfxPackTex("star_08"));
                var main = core.main; main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startSpeed = 0; main.startLifetime = 9f; main.startSize = .92f * mult;
                main.startColor = new Color(2.7f, 2.35f, 2.95f, 1f); main.maxParticles = 1;
                var emission = core.emission; emission.enabled = false;
                core.Play();
                core.Emit(1);
            }

            shots.Add(new Shot
            {
                body = go.transform, head = head, spinRing = spinRing,
                coreTrail = coreTrail, wideTrail = wideTrail, darkTrail = darkTrail,
                direction = direction, speed = speed, life = life, damage = damage, pierce = pierce, third = third,
                blast = blast, charge = charge, look = look, kind = kind ?? Kind, arrowEnchant = arrowEnchant, flames = flames,
                sparks = Stream("VFX_TiroFaiscas", "star_04", Color.Lerp(primary, Color.white, .6f), accent, .32f, (look == ShotLook.Arrow ? .18f : .28f) * mult, .55f, .08f, 28)
            });
            VfxShotMuzzle(go.transform.position, direction, look, third, arrowEnchant);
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
                bool hitWall = ConstructionBlocks(from - Vector3.up * 1.12f, to - Vector3.up * 1.12f);
                bool gone = s.life <= 0 || hitWall;
                bool hitAny = false;
                s.body.position = to;
                if (s.spinRing) s.spinRing.Rotate(0f, 340f * dt, 0f, Space.Self);
                s.ringClock += dt * s.speed;
                if (s.ringClock >= 2.1f && s.look != ShotLook.Arrow)
                {
                    s.ringClock = 0f;
                    FadeOrientedQuad("AnelVentoTiro", to, Quaternion.LookRotation(s.direction) * Quaternion.Euler(90f, 0, 0),
                        Vector3.one * (s.third ? 1.25f : .95f), PocketVfxTex.Ring(), true, ShotColour(s.look) * 2.0f, .20f, 2.4f);
                }
                bool fireArrowShot = s.look == ShotLook.Arrow && s.arrowEnchant == ArrowEnchant.Fire;
                int sparkCount = fireArrowShot ? 3 : s.look == ShotLook.Arrow ? 1 : 2;
                for (int p = 0; p < sparkCount; p++)
                    Puff(s.sparks, Vector3.Lerp(from, to, sparkCount > 1 ? p / (float)(sparkCount - 1) : .5f),
                        -s.direction * (fireArrowShot ? 1.8f : 1.2f) + UnityEngine.Random.insideUnitSphere * .55f);
                if (s.flames)
                {
                    int steps = fireArrowShot ? 4 : 2;
                    for (int p = 0; p < steps; p++)
                    {
                        float t = steps > 1 ? p / (float)(steps - 1) : 1f;
                        Vector3 atFlame = Vector3.Lerp(from, to, t) + s.direction * .22f + UnityEngine.Random.insideUnitSphere * .07f;
                        Puff(s.flames, atFlame, -s.direction * 2.1f + Vector3.up * .55f, 1);
                    }
                }
                if (!gone)
                {
                    HitBossConstructsPoint(to, 1.05f, s.damage);
                    foreach (var foe in foes.ToArray())
                    {
                        if (foe.hp <= 0 || !foe.body || s.hit.Contains(foe) || Distance(foe.body.position, to) > foe.data.radius + .45f) continue;
                        s.hit.Add(foe);
                        hitAny = true;
                        if (s.blast > 0) { gone = true; break; }
                        StrikeFoe(foe, s.damage, s.third, s.direction, s.kind);
                        if (s.charge > 0) special = Mathf.Min(100, special + s.damage * .27f * s.charge);
                        VfxShotImpact(foe.body.position + Vector3.up * 1.0f, s.direction, s.look, s.third, 0, s.arrowEnchant);
                        if (s.look == ShotLook.Arrow)
                            StickArrow(foe.body.position + Vector3.up * 1.02f, s.direction, foe, s.arrowEnchant, s.third);
                        if (!s.pierce) { gone = true; break; }
                    }
                }
                if (!gone) continue;
                if (s.blast > 0)
                {
                    var ground = new Vector3(to.x, hero ? hero.position.y : to.y, to.z);
                    if (board != null) ground.y = board.Height(to.x, to.z);
                    VfxShotImpact(to, s.direction, s.look, s.third, s.blast, s.arrowEnchant);
                    foreach (var foe in foes.ToArray())
                        if (foe.hp > 0 && foe.body && Distance(foe.body.position, ground) <= s.blast + foe.data.radius)
                            StrikeFoe(foe, s.damage, s.third, Flat(foe.body.position - ground).normalized, s.kind);
                }
                else if (hitWall && !hitAny)
                {
                    VfxShotImpact(to, s.direction, s.look, false, 0, s.arrowEnchant);
                    if (s.look == ShotLook.Arrow) StickArrow(to, s.direction, null, s.arrowEnchant, s.third);
                }
                RetireShot(s);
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
            ResetStuckArrows();
            ResetActiveGrimoires();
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
            UpdateStuckArrows(dt);
            UpdateActiveGrimoires(dt);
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

        // Esquiva no último instante (mantido como gancho de feedback).
        void PerfectDodge() { }
    }
}
