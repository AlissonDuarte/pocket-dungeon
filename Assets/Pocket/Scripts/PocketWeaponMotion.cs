using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Poses e animações procedurais por família de arma (sobrepõe os ossos após o Animation
    // para diferenciar Espada, Machado, Martelo, Adagas, Lança, Alabarda, Arco, Cajado, Varinha e Punhos).
    [DefaultExecutionOrder(20)]
    public sealed class PocketWeaponPose : MonoBehaviour
    {
        public Transform spine, chest, head;
        public Transform upperR, lowerR, handR;
        public Transform upperL, lowerL, handL;
        public Transform bowArrowVisual;

        public int kind; // ArmKind cast para int
        public int combo;
        public float elapsed, duration, hitAt;
        public bool active;

        public void Bind(Transform character)
        {
            if (!character) return;
            var bones = character.GetComponentsInChildren<Transform>(true);
            Transform Find(string n) => bones.FirstOrDefault(t => t.name == n);
            spine = Find("spine");
            chest = Find("chest");
            head = Find("head");
            upperR = Find("upperarm.r");
            lowerR = Find("lowerarm.r");
            handR = Find("handslot.r");
            upperL = Find("upperarm.l");
            lowerL = Find("lowerarm.l");
            handL = Find("handslot.l");
        }

        public void StartAttack(int armKind, int comboIndex, float totalDuration, float hitDelay)
        {
            kind = armKind;
            combo = comboIndex;
            duration = Mathf.Max(.14f, totalDuration);
            hitAt = Mathf.Clamp(hitDelay, .04f, duration * .85f);
            elapsed = 0f;
            active = true;
            if (bowArrowVisual) bowArrowVisual.gameObject.SetActive(armKind == 6); // ArmKind.Bow
        }

        public void StopAttack()
        {
            active = false;
            if (bowArrowVisual) bowArrowVisual.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!active)
            {
                if (bowArrowVisual && bowArrowVisual.gameObject.activeSelf) bowArrowVisual.gameObject.SetActive(false);
                return;
            }
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                StopAttack();
                return;
            }

            float hitFrac = Mathf.Clamp(hitAt / duration, .15f, .75f);
            float t = Mathf.Clamp01(elapsed / duration);
            // w: 0..1 durante antecipação; s: 0..1 durante golpe/recuo
            float w = t < hitFrac ? Mathf.SmoothStep(0f, 1f, t / hitFrac) : 1f;
            float s = t < hitFrac ? 0f : Mathf.SmoothStep(0f, 1f, (t - hitFrac) / Mathf.Max(.05f, 1f - hitFrac));
            float env = Mathf.Sin(t * Mathf.PI);

            if (bowArrowVisual) bowArrowVisual.gameObject.SetActive(kind == 6 && t < hitFrac + .08f);

            switch (kind)
            {
                case 0: // Sword: corte limpo e ágil
                    AddRot(chest, 0f, Mathf.Lerp(-20f, 24f, s) * (combo == 1 ? -1f : 1f) * env, 0f);
                    break;

                case 1: // Axe: recuo pesado no ombro; 3º golpe gira 360°
                    if (combo == 2)
                    {
                        AddRot(spine, 10f * env, s * 360f, 0f);
                        AddRot(upperR, -28f * env, 0f, -40f * env);
                    }
                    else
                    {
                        AddRot(chest, Mathf.Lerp(-16f, 24f, s) * env, Mathf.Lerp(-32f, 34f, s) * (combo == 1 ? -1f : 1f), 0f);
                        AddRot(upperR, Mathf.Lerp(-48f, 32f, s) * env, 0f, -18f * env);
                    }
                    break;

                case 2: // Hammer: ergue bem alto acima da cabeça e esmaga para baixo
                    AddRot(chest, Mathf.Lerp(-26f, 36f, s) * env, 0f, 0f);
                    AddRot(upperR, Mathf.Lerp(-76f, 46f, s) * env, 0f, 0f);
                    AddRot(upperL, Mathf.Lerp(-72f, 42f, s) * env, 0f, 0f);
                    break;

                case 3: // Daggers: estocadas e cortes rápidos alternando direita e esquerda
                {
                    bool leftLead = combo == 1;
                    AddRot(chest, 16f * env, (leftLead ? -24f : 24f) * Mathf.Lerp(-1f, 1f, s) * env, 0f);
                    Transform leadUp = leftLead ? upperL : upperR, leadLo = leftLead ? lowerL : lowerR;
                    Transform offUp = leftLead ? upperR : upperL;
                    AddRot(leadUp, Mathf.Lerp(18f, -58f, s) * env, 0f, (leftLead ? 14f : -14f) * env);
                    AddRot(leadLo, Mathf.Lerp(-32f, 18f, s) * env, 0f, 0f);
                    AddRot(offUp, 22f * env, 0f, (leftLead ? -18f : 18f) * env);
                    break;
                }

                case 4: // Spear: postura lateral + estocada linear longa para frente
                    AddRot(chest, 12f * env, Mathf.Lerp(-38f, 18f, s) * env, 0f);
                    AddRot(upperR, Mathf.Lerp(26f, -68f, s) * env, Mathf.Lerp(-22f, 8f, s) * env, 0f);
                    AddRot(lowerR, Mathf.Lerp(-45f, 14f, s) * env, 0f, 0f);
                    AddRot(upperL, Mathf.Lerp(-24f, -48f, s) * env, 18f * env, 0f);
                    break;

                case 5: // Halberd: varrida horizontal ampla de um lado ao outro
                {
                    float dir = combo == 1 ? -1f : 1f;
                    AddRot(chest, 10f * env, Mathf.Lerp(-52f, 56f, s) * dir * env, 0f);
                    AddRot(upperR, -22f * env, Mathf.Lerp(-36f, 44f, s) * dir * env, -32f * env);
                    AddRot(upperL, -22f * env, Mathf.Lerp(-28f, 36f, s) * dir * env, 28f * env);
                    break;
                }

                case 6: // Bow: braço esquerdo estendido mirando, braço direito puxando a corda até o rosto e soltando
                {
                    float draw = t < hitFrac ? w : Mathf.Lerp(1f, 0f, s * 2.2f);
                    float release = t >= hitFrac ? Mathf.Sin(Mathf.Clamp01(s) * Mathf.PI) : 0f;
                    AddRot(chest, -4f * env, -36f * env, 0f);
                    AddRot(head, 0f, 28f * env, 0f);
                    // Braço esquerdo estendido para a frente segurando o arco
                    AddRot(upperL, -72f * env, 24f * env, 12f * env);
                    AddRot(lowerL, 10f * env, 0f, 0f);
                    // Braço direito puxa para trás na linha do ombro/rosto e recua no disparo
                    AddRot(upperR, -62f * env + release * 18f, -32f * draw - release * 22f, -24f * env);
                    AddRot(lowerR, -52f * draw + release * 35f, 0f, 0f);
                    break;
                }

                case 7: // Staff: ergue o cajado para canalizar magia e projeta à frente
                    AddRot(chest, Mathf.Lerp(-14f, 14f, s) * env, 0f, 0f);
                    AddRot(upperR, Mathf.Lerp(-78f, -38f, s) * env, 0f, -14f * env);
                    AddRot(lowerR, Mathf.Lerp(-20f, 12f, s) * env, 0f, 0f);
                    AddRot(upperL, Mathf.Lerp(-44f, -24f, s) * env, 16f * env, 10f * env);
                    break;

                case 8: // Wand: estalo curto e ágil de pulso/braço direito
                {
                    float flick = t < hitFrac ? -w * 28f : Mathf.Lerp(-28f, 24f, Mathf.Clamp01(s * 1.8f));
                    AddRot(chest, 4f * env, Mathf.Lerp(-12f, 14f, s) * env, 0f);
                    AddRot(upperR, -44f * env + flick * .6f, 10f * env, -10f * env);
                    AddRot(lowerR, flick, 0f, 0f);
                    break;
                }

                case 9: // Fists: socos rápidos alternando esquerda/direita e uppercut no 3º
                {
                    bool leftJab = combo == 1;
                    bool uppercut = combo == 2;
                    AddRot(chest, (uppercut ? -10f : 14f) * env, (leftJab ? -28f : 28f) * Mathf.Lerp(-.6f, 1f, s) * env, 0f);
                    Transform punchUp = leftJab ? upperL : upperR, punchLo = leftJab ? lowerL : lowerR;
                    Transform guardUp = leftJab ? upperR : upperL, guardLo = leftJab ? lowerR : lowerL;
                    AddRot(punchUp, Mathf.Lerp(16f, uppercut ? -86f : -66f, s) * env, 0f, 0f);
                    AddRot(punchLo, Mathf.Lerp(-54f, 12f, s) * env, 0f, 0f);
                    AddRot(guardUp, -26f * env, 0f, 0f);
                    AddRot(guardLo, -62f * env, 0f, 0f);
                    break;
                }
            }
        }

        static void AddRot(Transform t, float x, float y, float z)
        {
            if (t) t.localRotation *= Quaternion.Euler(x, y, z);
        }
    }

    public sealed partial class PocketGame
    {
        enum ArrowEnchant { None, Fire, Ice, Poison, Arcane, Light }

        sealed class StuckArrow
        {
            public GameObject body;
            public ParticleSystem embers;
            public float life;
        }
        readonly List<StuckArrow> stuckArrows = new();
        PocketWeaponPose heroPose;

        void ResetStuckArrows()
        {
            for (int i = stuckArrows.Count - 1; i >= 0; i--)
            {
                if (stuckArrows[i].body) Destroy(stuckArrows[i].body);
            }
            stuckArrows.Clear();
        }

        void UpdateStuckArrows(float dt)
        {
            for (int i = stuckArrows.Count - 1; i >= 0; i--)
            {
                var sa = stuckArrows[i];
                sa.life -= dt;
                if (sa.life > 0f && sa.body) continue;
                if (sa.embers) sa.embers.Stop();
                if (sa.body) Destroy(sa.body);
                stuckArrows.RemoveAt(i);
            }
        }

        ArrowEnchant CurrentArrowEnchant()
        {
            if (spell == SpellBlade || blessings.Contains("brasa") || anvilBurn || journal.SetBook == 1) return ArrowEnchant.Fire;
            if (journal.weapon == 1) return glacial ? ArrowEnchant.Ice : ArrowEnchant.Fire;
            if (journal.weapon == 3) return ArrowEnchant.Poison;
            if (journal.weapon == 2) return ArrowEnchant.Arcane;
            if (journal.weapon == 4) return ArrowEnchant.Light;
            return ArrowEnchant.None;
        }

        static (Color primary, Color accent, Color dark) ArrowEnchantColors(ArrowEnchant ench) => ench switch
        {
            ArrowEnchant.Fire => (new Color(1f, .46f, .06f), new Color(.92f, .16f, .02f), new Color(.18f, .04f, .01f, .86f)),
            ArrowEnchant.Ice => (new Color(.52f, .90f, 1f), new Color(.18f, .52f, 1f), new Color(.03f, .10f, .20f, .86f)),
            ArrowEnchant.Poison => (new Color(.42f, .96f, .38f), new Color(.14f, .58f, .16f), new Color(.03f, .15f, .04f, .86f)),
            ArrowEnchant.Arcane => (new Color(.74f, .46f, 1f), new Color(.36f, .16f, .92f), new Color(.10f, .03f, .20f, .86f)),
            ArrowEnchant.Light => (new Color(1f, .88f, .42f), new Color(1f, .64f, .16f), new Color(.18f, .12f, .02f, .84f)),
            _ => (new Color(1f, .86f, .52f), new Color(.85f, .62f, .22f), new Color(.14f, .09f, .04f, .78f))
        };

        // Orienta arrow_A automaticamente pelo seu eixo mais comprido para apontar em +Z (direção do voo),
        // garantindo que a flecha nunca fique na vertical.
        Transform BuildArrow3D(Transform parent, float scale, ArrowEnchant enchant)
        {
            var root = new GameObject("Flecha3D").transform;
            root.SetParent(parent, false);
            var asset = Resources.Load<GameObject>("Pocket/Models/weapons/arrow_A");
            if (asset)
            {
                var model = Instantiate(asset, root, false).transform;
                var b = LocalBounds(model, root);
                Vector3 sz = b.size;
                Vector3 longest = sz.x >= sz.y && sz.x >= sz.z ? Vector3.right
                    : sz.y >= sz.x && sz.y >= sz.z ? Vector3.up
                    : Vector3.forward;
                if (longest != Vector3.forward)
                    model.localRotation = Quaternion.FromToRotation(longest, Vector3.forward) * model.localRotation;
                // Centraliza a haste e aplica escala legível na câmera do celular.
                var aligned = LocalBounds(model, root);
                model.localPosition -= aligned.center;
                model.localScale *= scale;

                var texture = Resources.Load<Texture2D>("Pocket/Models/weapons/weapons_bits_texture");
                Color tint = enchant == ArrowEnchant.Fire ? Color.Lerp(Color.white, Ink("FF9B42"), .55f)
                    : enchant == ArrowEnchant.Ice ? Color.Lerp(Color.white, Ink("9AE8FF"), .50f)
                    : enchant == ArrowEnchant.Poison ? Color.Lerp(Color.white, Ink("8EF278"), .50f)
                    : enchant == ArrowEnchant.Arcane ? Color.Lerp(Color.white, Ink("CE9BFF"), .50f)
                    : enchant == ArrowEnchant.Light ? Color.Lerp(Color.white, Ink("FFE680"), .45f)
                    : Color.white;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = r.sharedMaterials.Select(_ => WeaponMaterial("arrow_" + enchant, texture, tint, null)).ToArray();
            }
            else
            {
                // Fallback geométrico nítido caso arrow_A não exista.
                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shaft.transform.SetParent(root, false);
                shaft.transform.localScale = new Vector3(.08f, .08f, 1.15f) * scale;
                Destroy(shaft.GetComponent<Collider>());
            }

            if (enchant != ArrowEnchant.None)
            {
                var (primary, accent, dark) = ArrowEnchantColors(enchant);
                float s = scale * .5f;
                if (enchant == ArrowEnchant.Fire)
                {
                    // Chama alongada e aerodinâmica na ponta da flecha (com gêmeo escuro, línguas de fogo e núcleo incandescente, nunca orbe).
                    AddHeadQuad(root, "PontaFogoSombra", new Vector3(0, -.02f, .44f * s), Quaternion.identity,
                        new Vector3(.64f * s, 1f, 1.42f * s), SpearLanceTexture(), false, new Color(dark.r, dark.g, dark.b, .82f));
                    AddHeadQuad(root, "PontaEncantadaH", new Vector3(0, .01f, .56f * s), Quaternion.identity,
                        new Vector3(.58f * s, 1f, 1.38f * s), SpearLanceTexture(), true, primary * 2.85f);
                    AddHeadQuad(root, "PontaEncantadaV", new Vector3(0, .01f, .56f * s), Quaternion.Euler(0, 0, 90f),
                        new Vector3(.58f * s, 1f, 1.38f * s), SpearLanceTexture(), true, accent * 2.45f);
                    AddHeadQuad(root, "PontaChamaLinguaH", new Vector3(0, .02f, .24f * s), Quaternion.Euler(0, 180f, 0),
                        new Vector3(.66f * s, 1f, 1.48f * s), VfxPackTex("flame_02"), true, new Color(1f, .50f, .06f) * 2.55f);
                    AddHeadQuad(root, "PontaChamaLinguaV", new Vector3(0, .02f, .24f * s), Quaternion.Euler(0, 180f, 90f),
                        new Vector3(.66f * s, 1f, 1.48f * s), VfxPackTex("flame_02"), true, new Color(1f, .28f, .03f) * 2.25f);
                    AddHeadQuad(root, "PontaNucleoBranco", new Vector3(0, .03f, .58f * s), Quaternion.identity,
                        new Vector3(.28f * s, 1f, .92f * s), SpearLanceTexture(), true, new Color(1f, .96f, .78f) * 3.1f);
                }
                else
                {
                    // Brilho alongado na ponta da flecha encantada (formato fino e aerodinâmico, nunca orbe).
                    AddHeadQuad(root, "PontaEncantadaH", new Vector3(0, 0, .58f * s), Quaternion.identity,
                        new Vector3(.38f * s, 1f, .86f * s), SpearLanceTexture(), true, primary * 2.35f);
                    AddHeadQuad(root, "PontaEncantadaV", new Vector3(0, 0, .58f * s), Quaternion.Euler(0, 0, 90f),
                        new Vector3(.38f * s, 1f, .86f * s), SpearLanceTexture(), true, accent * 2.0f);
                }
            }
            return root;
        }

        void StickArrow(Vector3 worldPos, Vector3 dir, Opponent hitFoe, ArrowEnchant enchant, bool third)
        {
            if (!world) return;
            dir = Flat(dir).sqrMagnitude > .001f ? Flat(dir).normalized : Vector3.forward;
            var holder = new GameObject("FlechaCravada");
            Transform parent = hitFoe != null && hitFoe.body && hitFoe.hp > 0 ? hitFoe.body : world;
            holder.transform.SetParent(parent, true);
            holder.transform.position = worldPos - dir * .18f;
            holder.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(hitFoe != null ? 6f : 14f, 0f, 0f);

            BuildArrow3D(holder.transform, third ? 2.1f : 1.85f, enchant);
            ParticleSystem embers = null;
            if (enchant == ArrowEnchant.Fire)
            {
                embers = PocketFx.Make("FlechaBrasaCravada", holder.transform, holder.transform.position, true, VfxPackTex("flame_02"));
                var em = embers.main;
                em.simulationSpace = ParticleSystemSimulationSpace.World;
                em.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .34f);
                em.startSize = new ParticleSystem.MinMaxCurve(.22f, .38f);
                em.startSpeed = new ParticleSystem.MinMaxCurve(.1f, .45f);
                em.gravityModifier = -.45f;
                em.maxParticles = 14;
                var rate = embers.emission; rate.rateOverTime = 16f;
                var col = embers.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(new Color(1f, .52f, .08f), new Color(.85f, .10f, .01f), .9f, .05f, .5f);
                embers.Play();
            }
            stuckArrows.Add(new StuckArrow { body = holder, embers = embers, life = 3.2f });
        }

        void EnsureHeroPose()
        {
            if (!costume) return;
            if (!heroPose || heroPose.transform != costume)
            {
                heroPose = costume.GetComponent<PocketWeaponPose>() ?? costume.gameObject.AddComponent<PocketWeaponPose>();
                heroPose.Bind(costume);
            }
            // Flecha 3D na mão direita durante a puxada da corda do arco
            if (Kind == ArmKind.Bow && heroPose.handR && !heroPose.bowArrowVisual)
            {
                var arrow = BuildArrow3D(heroPose.handR, 1.55f * .01f, CurrentArrowEnchant());
                arrow.name = "FlechaNaCorda";
                arrow.localRotation = Quaternion.Euler(0, 90, 0);
                arrow.gameObject.SetActive(false);
                heroPose.bowArrowVisual = arrow;
            }
        }

        void PlayWeaponAttackAnimation(ArmKind kind, int comboIndex, float rate, float totalDuration, float hitDelay)
        {
            EnsureHeroPose();
            string clip = kind switch
            {
                ArmKind.Bow => "Idle_A",
                ArmKind.Staff => "Use_Item",
                ArmKind.Wand => "Throw",
                ArmKind.Hammer => comboIndex == 1 ? "Attack_A" : "Attack_C",
                ArmKind.Spear => comboIndex == 2 ? "Attack_C" : "Attack_A",
                ArmKind.Halberd => comboIndex == 0 ? "Attack_B" : "Attack_C",
                _ => comboIndex == 0 ? "Attack_A" : comboIndex == 1 ? "Attack_B" : "Attack_C"
            };
            float animSpeed = kind switch
            {
                ArmKind.Bow => 1.0f,
                ArmKind.Staff => 1.25f * rate,
                ArmKind.Wand => 1.65f * rate,
                ArmKind.Daggers or ArmKind.Fists => 1.65f * rate,
                ArmKind.Hammer or ArmKind.Axe => (comboIndex == 2 ? 1.30f : 1.15f) * rate,
                _ => (comboIndex == 2 ? 1.55f : 1.35f) * rate
            };
            PlayHero(clip, animSpeed, true);
            if (heroPose) heroPose.StartAttack((int)kind, comboIndex, totalDuration, hitDelay);
        }
    }
}
