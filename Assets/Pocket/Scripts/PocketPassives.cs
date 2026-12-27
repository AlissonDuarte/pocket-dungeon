using UnityEngine;

namespace PocketDungeon
{
    // Grimórios: passivas compradas com ouro do jogo, gastas ao entrar numa dungeon.
    public sealed partial class PocketGame
    {
        float passiveClock, allyHp, allyRest, allyClock;
        int passiveHits;
        Transform ally;
        bool allyRigged;
        string allyAnim;

        Ware RunPassive => RunGrimoireWare is { } w && w.kind == GrimoireTab ? w : null;
        string PassiveKey => RunPassive?.grimoireKey ?? "";
        float PassiveEvade => PassiveKey == "vento" ? .15f : 0f;
        float PassiveArmor => PassiveKey == "carvalho" ? .85f : 1f;

        void ResetPassive()
        {
            if (ally) Destroy(ally.gameObject);
            ally = null; passiveClock = allyHp = allyRest = allyClock = 0; passiveHits = 0;
        }

        // Gasta o grimório equipado no momento em que a dungeon começa.
        void SpendGrimoire()
        {
            var ware = FindWare(runGrimoire);
            if (ware == null || ware.kind != GrimoireTab || !OwnsWare(ware)) { runGrimoire = ""; return; }
            journal.armory = System.Array.FindAll(journal.armory, x => MigrateGrimoireId(x) != ware.id);
            journal.grimoire = "";
            journal.Write();
        }

        void PassiveStruck(Opponent foe)
        {
            if (PassiveKey != "geada" || foe == null || foe.hp <= 0) return;
            ApplyFoeSlow(foe, 2f);
            SpellBurst(foe.body.position, Ink("9ADCFF"), .9f);
        }

        // Chamado a cada ataque básico.
        void PassiveAttack()
        {
            if (PassiveKey != "trovao" || ++passiveHits % 4 != 0) return;
            var first = FoeNearest(hero.position, 8f);
            if (first == null) { passiveHits--; return; }
            Sfx("hero_charge", .5f, 1.5f, 1.65f);
            Chain(hero.position, first, 3, SpellPower * .9f, Hdr("8FE6FF"));
        }

        void PassiveStrike(Opponent foe)
        {
            if (foe.hp > 0 && PassiveKey == "brasas") ApplyFoeBurn(foe, 3f);
            TreeStrike(foe);
        }

        void PassiveDamage(float amount)
        {
            float steal = TreeStats.lifesteal + (PassiveKey == "carmesim" ? .05f : 0f);
            if (steal > 0 && health > 0) health = Mathf.Min(MaxNow, health + amount * steal);
        }

        void UpdatePassive(float dt)
        {
            switch (PassiveKey)
            {
                case "aurora":
                    passiveClock += dt;
                    if (passiveClock < 10f || health >= MaxNow || health <= 0) return;
                    passiveClock = 0;
                    TreeHeal(.08f);
                    break;
                case "pacto":
                    UpdateAlly(dt);
                    break;
            }
        }

        void AllyPlay(string clip, float speed)
        {
            if (!allyRigged || allyAnim == clip) return;
            allyAnim = clip;
            PlayChar(ally.GetChild(0), clip, speed, true);
        }

        void UpdateAlly(float dt)
        {
            if (!hero || !world) return;
            if (!ally)
            {
                allyRest -= dt;
                if (allyRest > 0 || atlas.enemies.Length == 0) return;
                var data = System.Array.Find(atlas.enemies, x => x.model.Contains("skeletons/")) ?? atlas.enemies[0];
                ally = new GameObject("Aliado do Pacto").transform;
                ally.SetParent(world, false);
                ally.position = Move(hero.position, -forward * 1.2f);
                var model = NativeModel(data.model, ally.position, ally, (data.scale > 0 ? data.scale : 1) * .85f, 0);
                if (model) allyRigged = SetupCharacterAnim(model);
                else { Primitive(PrimitiveType.Sphere, "Espírito", ally.position + Vector3.up * .8f, Vector3.one * .9f, Ink("7FD6A0"), ally); allyRigged = false; }
                allyHp = MaxNow * .6f; allyAnim = null; allyClock = .6f;
                SpellBurst(ally.position, Ink("7FD6A0"), 2.4f);
                return;
            }

            // Inimigos encostados desgastam o aliado.
            allyHp -= FoesNear(ally.position, 1.3f).Count * MaxNow * .05f * dt;
            if (allyHp <= 0)
            {
                SpellBurst(ally.position, Ink("7FD6A0"), 2f);
                Destroy(ally.gameObject); ally = null; allyRest = 20f;
                return;
            }

            if (Distance(ally.position, hero.position) > 9f) ally.position = Move(hero.position, -forward);
            var target = FoeNearest(ally.position, 7f);
            var goal = target != null ? target.body.position : hero.position;
            var toward = Flat(goal - ally.position);
            float reach = target != null ? 1.1f + target.data.radius : 2f;
            if (toward.sqrMagnitude > .01f) ally.rotation = Quaternion.Slerp(ally.rotation, Quaternion.LookRotation(toward.normalized), dt * 10f);

            allyClock -= dt;
            if (toward.magnitude > reach)
            {
                ally.position = Move(ally.position, toward.normalized * (4.6f * dt));
                if (allyClock <= .6f) AllyPlay("Walking_A", 1.3f);
                return;
            }
            if (target == null) { if (allyClock <= .6f) AllyPlay("Idle_A", 1f); return; }
            if (allyClock > 0) return;
            allyClock = 1.2f;
            allyAnim = null; AllyPlay("1H_Melee_Attack_Chop", 1.6f);
            FadeQuad(target.body.position + Vector3.up, PocketFx.SoftDot(), Hdr("7FD6A0"), 1.3f, .2f, 1f);
            Damage(target, EffDamage() * .6f);
        }

        void BuildPassiveChip(float safeR, float safeB)
        {
            var ware = RunPassive;
            if (ware == null) return;
            var art = SpellIconSprite(new SpellEntry { iconKey = "spell_echo" });
            RoundButton("Grimório", new Vector2(486f + safeR, 342f + safeB), 36f, Ink(ware.tint), art ? art : HandIcon,
                () => Say(ware.name + ": " + ware.text, 3f));
        }
    }
}
