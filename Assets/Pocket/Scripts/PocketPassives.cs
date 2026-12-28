using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon
{
    // Passivas dos atributos e os servos das sombras.
    public sealed partial class PocketGame
    {
        sealed class Servant
        {
            public Transform body;
            public bool rigged, heals, passive;
            public string anim;
            public float hp, clock, life, aura;
        }

        readonly List<Servant> servants = new();
        float servantRest;
        bool killBlasting;

        void ResetPassive()
        {
            foreach (var s in servants) if (s.body) Destroy(s.body.gameObject);
            servants.Clear(); servantRest = 0; killBlasting = false;
        }

        void PassiveStrike(Opponent foe, float damage)
        {
            var stats = TreeStats;
            var at = foe.body ? foe.body.position : hero.position;
            if (stats.areaHit)
                foreach (var other in FoesNear(at, 1.9f))
                    if (other != foe) Damage(other, damage * .35f);
            if (stats.doubleHit > 0 && foe.hp > 0 && Random.value < stats.doubleHit)
            {
                FadeQuad(at + Vector3.up, PocketFx.SoftDot(), Hdr("7CF2D4"), 1.2f, .16f, 1f);
                Damage(foe, damage * .7f);
            }
            TreeStrike(foe);
        }

        void PassiveDamage(float amount)
        {
            float steal = TreeStats.lifesteal;
            if (steal > 0 && health > 0) health = Mathf.Min(MaxNow, health + amount * steal);
        }

        void PassiveKill(Opponent foe)
        {
            if (!TreeStats.killBlast || killBlasting || foe == null || !foe.body) return;
            killBlasting = true;
            var at = foe.body.position;
            SpellBurst(at, Ink("FF8A3D"), 2.2f);
            Blast(at, 2.4f, EffDamage() * .6f * Scale(PocketTree.Fog), Hdr("FF8A3D"), f => ApplyFoeBurn(f, 2f));
            killBlasting = false;
        }

        void UpdatePassive(float dt)
        {
            if (!hero || !world) return;
            if (TreeStats.shadowPet && !servants.Exists(s => s.passive))
            {
                servantRest -= dt;
                if (servantRest <= 0) SummonShadow(float.PositiveInfinity, false, true);
            }
            for (int i = servants.Count - 1; i >= 0; i--) UpdateServant(i, dt);
        }

        void SummonShadow(float life, bool heals, bool passive = false)
        {
            if (!hero || !world || atlas.enemies.Length == 0) return;
            var data = System.Array.Find(atlas.enemies, x => x.model.Contains("skeletons/")) ?? atlas.enemies[0];
            var s = new Servant { body = new GameObject("Servo das Sombras").transform, life = life, heals = heals, passive = passive, hp = MaxNow * .6f, clock = .6f };
            s.body.SetParent(world, false);
            var side = Vector3.Cross(Vector3.up, forward) * (servants.Count % 2 == 0 ? 1.2f : -1.2f);
            s.body.position = Move(hero.position, side);
            var model = NativeModel(data.model, s.body.position, s.body, (data.scale > 0 ? data.scale : 1) * .95f, 0);
            if (model) s.rigged = SetupCharacterAnim(model);
            else Primitive(PrimitiveType.Sphere, "Sombra", s.body.position + Vector3.up * .8f, Vector3.one * .9f, Ink("3A2450"), s.body);
            foreach (var renderer in s.body.GetComponentsInChildren<Renderer>())
                foreach (var material in renderer.materials)
                {
                    if (material.HasProperty("_Color")) material.color *= new Color(.34f, .2f, .55f, 1f);
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.GetColor("_BaseColor") * new Color(.34f, .2f, .55f, 1f));
                }
            SpellBurst(s.body.position, Ink("B07CF0"), 2.6f);
            servants.Add(s);
        }

        void DropServant(int index, float rest)
        {
            var s = servants[index];
            if (s.body) { SpellBurst(s.body.position, Ink("B07CF0"), 2f); Destroy(s.body.gameObject); }
            if (s.passive) servantRest = rest;
            servants.RemoveAt(index);
        }

        void ServantPlay(Servant s, string clip, float speed)
        {
            if (!s.rigged || s.anim == clip) return;
            s.anim = clip;
            PlayChar(s.body.GetChild(0), clip, speed, true);
        }

        void UpdateServant(int index, float dt)
        {
            var s = servants[index];
            if (!s.body) { servants.RemoveAt(index); return; }
            // Inimigos encostados desgastam o servo.
            s.hp -= FoesNear(s.body.position, 1.3f).Count * MaxNow * .05f * dt;
            s.life -= dt;
            if (s.hp <= 0 || s.life <= 0) { DropServant(index, 20f); return; }

            if ((s.aura -= dt) <= 0)
            {
                s.aura = .22f;
                FadeQuad(s.body.position + Vector3.up * .6f, PocketFx.SoftDot(), Hdr("7A3FD0"), 1.5f, .4f, .55f);
            }
            if (Distance(s.body.position, hero.position) > 9f) s.body.position = Move(hero.position, -forward);
            var target = FoeNearest(s.body.position, 7f);
            var goal = target != null ? target.body.position : hero.position;
            var toward = Flat(goal - s.body.position);
            float reach = target != null ? 1.1f + target.data.radius : 2f;
            if (toward.sqrMagnitude > .01f) s.body.rotation = Quaternion.Slerp(s.body.rotation, Quaternion.LookRotation(toward.normalized), dt * 10f);

            s.clock -= dt;
            if (toward.magnitude > reach)
            {
                s.body.position = Move(s.body.position, toward.normalized * (4.6f * dt));
                if (s.clock <= .6f) ServantPlay(s, "Walking_A", 1.3f);
                return;
            }
            if (target == null) { if (s.clock <= .6f) ServantPlay(s, "Idle_A", 1f); return; }
            if (s.clock > 0) return;
            s.clock = 1.2f;
            s.anim = null; ServantPlay(s, "1H_Melee_Attack_Chop", 1.6f);
            FadeQuad(target.body.position + Vector3.up, PocketFx.SoftDot(), Hdr("B07CF0"), 1.5f, .22f, 1f);
            Damage(target, EffDamage() * .6f * Scale(PocketTree.Som));
            if (s.heals) Restore(.02f);
        }

        void BuildPassiveChip(float safeR, float safeB)
        {
            var list = ActivePassives();
            if (list.Count == 0) return;
            var art = SpellIconSprite(new SpellEntry { iconKey = "spell_echo" });
            RingButton("Passivas", new Vector2(486f + safeR, 342f + safeB), 36f, Ink("B98A45"), Ink("FFE07D"), art ? art : HandIcon, 18f,
                () => Say(string.Join(" · ", list), 3f));
        }

        List<string> ActivePassives(bool hub = false)
        {
            var list = new List<string>();
            for (int i = 0; i < PocketTree.AttrCount; i++)
            {
                int value = EffAttr(i, hub);
                if (value >= PocketTree.FirstPassive) list.Add(PocketTree.AttrPassives[i, 0]);
                if (value >= PocketTree.SecondPassive) list.Add(PocketTree.AttrPassives[i, 1]);
            }
            return list;
        }
    }
}
