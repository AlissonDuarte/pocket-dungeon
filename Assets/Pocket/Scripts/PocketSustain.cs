using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        // ---------- Sustain orbs: monsters sometimes leave a heal or a shield ----------
        sealed class SustainOrb
        {
            public bool shield;
            public Transform visual;
            public GameObject aura;
            public Vector3 ground;
            public float age, pop;
            public Vector3 from, to;
        }

        const float OrbHealChance = .12f, OrbShieldChance = .06f, OrbHealShare = .12f, OrbShieldShare = .15f,
            OrbShieldCap = .30f, OrbShieldSpan = 20f, OrbPityLine = .35f, OrbGap = 4f, OrbLife = 10f,
            OrbBlink = 3f, OrbMagnet = 1.5f, OrbGrab = .55f, OrbPop = .4f, OrbToss = 1.6f;

        readonly List<SustainOrb> orbs = new();
        float orbShield, orbShieldTime, lastOrbTime = -99f;
        float forcedOrbRoll = -1f;   // captures only: makes the next common drop predictable
        static readonly Color OrbRed = new(1f, .30f, .37f), OrbBlue = new(.30f, .65f, 1f);

        /// <summary>0 = nothing, 1 = heal, 2 = shield. Below 35% life chances double; at full life the heal turns into shield chance.</summary>
        static int RollSustain(float lifeRatio, float roll)
        {
            float pity = lifeRatio < OrbPityLine ? 2f : 1f;
            bool full = lifeRatio >= .999f;
            float heal = full ? 0f : OrbHealChance * pity;
            float shield = OrbShieldChance * pity + (full ? OrbHealChance * pity : 0f);
            return roll < heal ? 1 : roll < heal + shield ? 2 : 0;
        }

        float LifeRatio => MaxNow > 0 ? Mathf.Clamp01(health / MaxNow) : 1f;

        void SustainDrop(Opponent foe, Vector3 point, float roll = -1f)
        {
            if (foe == null || foe.summoned) return;
            bool full = LifeRatio >= .999f;
            if (foe.boss)
            {
                DropOrb(point, full, Toss(point, -40f));
                DropOrb(point, true, Toss(point, 40f));
                lastOrbTime = time;
                return;
            }
            if (foe.elite || foe.data.elite)
            {
                DropOrb(point, full, Toss(point, 0));
                lastOrbTime = time;
                return;
            }
            bool garden = Grimoire("Grimório do Jardineiro");
            if (time - lastOrbTime < (garden ? OrbGap * .5f : OrbGap)) return;
            // O Jardineiro faz a sorte render 60% mais.
            int kind = RollSustain(garden ? Mathf.Min(LifeRatio, OrbPityLine - .01f) : LifeRatio, roll >= 0 ? roll : forcedOrbRoll >= 0 ? forcedOrbRoll : Random.value);
            if (kind == 0) return;
            DropOrb(point, kind == 2, Toss(point, 0));
            lastOrbTime = time;
        }

        /// <summary>Orbs pop out of the fallen foe, away from the hero, so they are seen before the magnet takes them.</summary>
        Vector3 Toss(Vector3 point, float turn)
        {
            Vector3 away = hero ? Flat(point - hero.position) : Vector3.forward;
            away = away.sqrMagnitude < .01f ? Vector3.forward : away.normalized;
            Vector3 land = point + Quaternion.Euler(0, turn, 0) * away * OrbToss;
            if (!board.Tiles.TryGetValue(Board.Key(land), out var tile) || tile.c == "o" || ConstructionBlocks(point, land)) land = point;
            land.y = board.Height(land.x, land.z);
            return land;
        }

        void DropOrb(Vector3 point, bool shield, Vector3? toss = null)
        {
            if (!board.Tiles.TryGetValue(Board.Key(point), out var tile) || tile.c == "o")
            {
                // Never drop over a pit or outside the map: fall back to the hero's side.
                point = hero ? hero.position + Vector3.forward * .9f : point;
                if (!board.Tiles.ContainsKey(Board.Key(point))) return;
            }
            point.y = board.Height(point.x, point.z);
            Color color = shield ? OrbBlue : OrbRed;
            var pivot = new GameObject(shield ? "Orbe de escudo" : "Orbe de cura").transform;
            pivot.SetParent(world, false);
            pivot.position = point + Vector3.up * .8f;
            var glow = LootGlow(color);
            var core = Primitive(PrimitiveType.Sphere, "Orbe", pivot.position, Vector3.one * .52f, color, pivot);
            core.GetComponent<Renderer>().sharedMaterial = glow;
            var white = LootGlow(new Color(1f, .97f, .92f));
            if (shield)
            {
                // A small round buckler floating in front of the orb.
                var disk = Primitive(PrimitiveType.Cylinder, "Broquel", pivot.position + Vector3.back * .3f, new Vector3(.34f, .03f, .34f), Color.white, pivot);
                disk.transform.localRotation = Quaternion.Euler(90, 0, 0);
                disk.GetComponent<Renderer>().sharedMaterial = white;
            }
            else
            {
                // A white cross: the universal sign of healing.
                var bar = Primitive(PrimitiveType.Cube, "Cruz", pivot.position + Vector3.back * .27f, new Vector3(.34f, .1f, .05f), Color.white, pivot);
                bar.GetComponent<Renderer>().sharedMaterial = white;
                var post = Primitive(PrimitiveType.Cube, "Cruz", pivot.position + Vector3.back * .27f, new Vector3(.1f, .34f, .05f), Color.white, pivot);
                post.GetComponent<Renderer>().sharedMaterial = white;
            }
            var aura = PlaceDecal("decal_heroi_anel", point + Vector3.up * .035f, 1.25f, 0, new Color(color.r, color.g, color.b, .8f), world);
            AttachOrbVfx(pivot, shield);
            Burst(pivot.position, color, 5);
            var orb = new SustainOrb { shield = shield, visual = pivot, aura = aura, ground = point };
            if (toss.HasValue && Distance(toss.Value, point) > .1f) { orb.from = point; orb.to = toss.Value; orb.pop = OrbPop; }
            orbs.Add(orb);
        }

        void UpdateSustain(float dt)
        {
            if (orbShieldTime > 0) { orbShieldTime -= dt; if (orbShieldTime <= 0) { orbShieldTime = 0; orbShield = 0; } }
            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                var orb = orbs[i];
                orb.age += dt;
                if (orb.age >= OrbLife || !orb.visual) { RemoveOrb(i, true); continue; }
                if (orb.pop > 0)
                {
                    orb.pop -= dt;
                    float k = 1f - Mathf.Clamp01(orb.pop / OrbPop);
                    orb.ground = Vector3.Lerp(orb.from, orb.to, k);
                    orb.visual.position = orb.ground + Vector3.up * (.8f + Mathf.Sin(k * Mathf.PI) * 1.1f);
                    if (orb.aura) orb.aura.transform.position = orb.ground + Vector3.up * .035f;
                    continue;
                }
                float distance = Distance(hero.position, orb.ground);
                bool level = Mathf.Abs(hero.position.y - orb.ground.y) < 1.6f;
                if (health > 0 && !won && level && distance <= OrbMagnet)
                {
                    float pull = (5.5f + (OrbMagnet - distance) * 9f) * dt;
                    orb.ground = Vector3.MoveTowards(orb.ground, new Vector3(hero.position.x, orb.ground.y, hero.position.z), pull);
                    orb.ground.y = Mathf.Lerp(orb.ground.y, hero.position.y, Mathf.Clamp01(dt * 8));
                    if (Distance(hero.position, orb.ground) <= OrbGrab) { CollectOrb(orb); RemoveOrb(i, false); continue; }
                }
                bool show = orb.age < OrbLife - OrbBlink || Mathf.Repeat(orb.age * (orb.age > OrbLife - 1 ? 9f : 5f), 1f) < .6f;
                if (orb.visual.gameObject.activeSelf != show) orb.visual.gameObject.SetActive(show);
                orb.visual.position = orb.ground + Vector3.up * (.8f + Mathf.Sin(orb.age * 3.4f + i) * .16f);
                orb.visual.Rotate(0, 90f * dt, 0, Space.World);
                if (orb.aura) orb.aura.transform.position = orb.ground + Vector3.up * .035f;
            }
        }

        void RemoveOrb(int index, bool fade)
        {
            var orb = orbs[index];
            if (fade && orb.visual) Mote(orb.visual.position, orb.shield ? OrbBlue : OrbRed, .5f, .3f);
            if (orb.visual) Destroy(orb.visual.gameObject);
            if (orb.aura) Destroy(orb.aura);
            orbs.RemoveAt(index);
        }

        void CollectOrb(SustainOrb orb)
        {
            Vector3 chest = hero.position + Vector3.up * 1.3f;
            if (orb.shield)
            {
                float before = orbShield;
                orbShield = Mathf.Min(orbShield + OrbShieldShare * MaxNow, OrbShieldCap * MaxNow);
                orbShieldTime = OrbShieldSpan;
                PopNumber(hero.position + Vector3.up * 2.6f, orbShield - before, OrbBlue, .2f);
                VfxShieldAbsorb(hero.position, perfectBlock: false);
                if (costume) FlashModel(costume, new Color(.8f, 1.6f, 3.2f), .25f);
                Sfx("hero_shield");
            }
            else
            {
                float before = health;
                health = Mathf.Min(MaxNow, health + OrbHealShare * MaxNow);
                PopNumber(hero.position + Vector3.up * 2.6f, health - before, Ink("6BF08A"), .2f);
                VfxHealBurst(hero.position);
                if (costume) FlashModel(costume, new Color(3.0f, 1.1f, 1.1f), .25f);
                Sfx("hero_heal");
            }
        }

        /// <summary>The orb shield soaks damage after the block barrier.</summary>
        float AbsorbOrbShield(float amount)
        {
            float soaked = Mathf.Min(orbShield, Mathf.Max(0, amount));
            orbShield -= soaked;
            if (orbShield <= .001f) { orbShield = 0; orbShieldTime = 0; }
            return soaked;
        }

        // ---------- Swamp water: standing in it calls small creatures ----------
        sealed class WaterRise { public Vector3 point; public float delay; public GameObject ring; }

        const float WaterGrace = 1f, WaterEvery = 2f, WaterWarn = .6f, WaterFrenzy = 8f, WaterRetreat = 6f, WaterEngage = 2.2f;
        const int WaterCap = 4;
        readonly List<WaterRise> rises = new();
        bool heroWet, waterWarned;
        float wetTime, nextWaterWarn;
        public int waterSummoned;   // total creatures called by the water in this run (tests and captures)

        bool HeroInSwampWater()
        {
            if (selectedBook != 1 || !hero || health <= 0 || won) return false;
            return board.Tiles.TryGetValue(Board.Key(hero.position), out var tile) && IsSwampWater(tile);
        }

        int WaterAlive => foes.Count(f => f.summoned && f.hp > 0);

        void UpdateSwampWater(float dt)
        {
            bool wet = HeroInSwampWater();
            if (wet && !heroWet)
            {
                wetTime = 0; nextWaterWarn = WaterGrace;
                if (!waterWarned) { waterWarned = true; Say("A água atrai criaturas…", 3f); }
            }
            if (!wet && heroWet) StopWaterRises();
            heroWet = wet;

            if (wet)
            {
                wetTime += dt;
                if (wetTime >= nextWaterWarn)
                {
                    nextWaterWarn += WaterEvery;
                    int batch = wetTime + WaterWarn >= WaterFrenzy ? 2 : 1;
                    for (int i = 0; i < batch && WaterAlive + rises.Count < WaterCap; i++)
                    {
                        var spot = WaterSpot(hero.position, 5f, 7f) ?? WaterSpot(hero.position, 4f, 8f);
                        if (spot == null) break;
                        WarnRise(spot.Value);
                    }
                }
                for (int i = rises.Count - 1; i >= 0; i--)
                {
                    var rise = rises[i];
                    rise.delay -= dt;
                    if (rise.ring) rise.ring.transform.localScale = Vector3.one * (1.1f + Mathf.PingPong(rise.delay * 6f, .35f));
                    if (Random.value < dt * 14f) Mote(rise.point + new Vector3(Random.Range(-.5f, .5f), .1f, Random.Range(-.5f, .5f)), Ink("BDEFD8"), .45f, .17f);
                    if (rise.delay > 0) continue;
                    if (rise.ring) Destroy(rise.ring);
                    rises.RemoveAt(i);
                    RiseFromWater(rise.point);
                }
            }

            foreach (var f in foes)
            {
                if (!f.summoned || f.hp <= 0) continue;
                if (wet) { f.fleeing = false; f.retreat = 0; continue; }
                bool engaged = Distance(f.body.position, hero.position) < WaterEngage || f.windup > 0 || time - f.hurtAt < 2f;
                f.fleeing = !engaged;
                if (engaged) continue;
                f.retreat += dt;
                if (f.retreat >= WaterRetreat) SinkSummoned(f);
            }
        }

        void WarnRise(Vector3 point)
        {
            var ring = PlaceDecal("decal_heroi_anel", point + Vector3.up * .05f, 1.6f, 0, new Color(.75f, 1f, .9f, .85f), world);
            VfxWaterSplash(point, big: false);
            rises.Add(new WaterRise { point = point, delay = WaterWarn, ring = ring });
        }

        void RiseFromWater(Vector3 point)
        {
            if (WaterAlive >= WaterCap) return;
            int before = foes.Count;
            string kind = Random.value < .67f ? "lodinho" : "sapo";
            Spawn(kind, point);
            if (foes.Count == before) Spawn(kind == "sapo" ? "lodinho" : "sapo", point);
            if (foes.Count == before) return;
            var foe = foes[^1];
            foe.summoned = true; foe.hurtAt = -99f;
            foe.rest = Mathf.Max(foe.rest, .8f);
            waterSummoned++;
            VfxWaterSplash(point, big: true);
            Sfx("monster_slime", .86f, .96f, 1.04f);
        }

        void SinkSummoned(Opponent f)
        {
            Vector3 p = f.body ? f.body.position : hero.position;
            VfxWaterSplash(p, big: true);
            f.hp = 0;
            if (f.body) Destroy(f.body.gameObject);
        }

        void StopWaterRises()
        {
            foreach (var rise in rises) if (rise.ring) Destroy(rise.ring);
            rises.Clear();
            wetTime = 0;
        }

        Vector3? WaterSpot(Vector3 near, float min, float max)
        {
            for (int attempt = 0; attempt < 28; attempt++)
            {
                float angle = Random.value * Mathf.PI * 2f, radius = Random.Range(min, max);
                var q = near + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                var key = Board.Key(q);
                if (!board.Tiles.TryGetValue(key, out var tile) || !IsSwampWater(tile)) continue;
                if (constructionColliders.ContainsKey(key)) continue;
                q.y = board.Height(q.x, q.z);
                if (Mathf.Abs(q.y - near.y) > 1.5f) continue;
                if (rises.Any(r => Distance(r.point, q) < 1.3f)) continue;
                return q;
            }
            return null;
        }

        /// <summary>Called by UpdateFoes: a summoned creature away from the water and out of combat backs off.</summary>
        bool FleeFromHero(Opponent e, float dt)
        {
            if (!e.summoned || !e.fleeing) return false;
            Vector3 p = e.body.position;
            Vector3 away = Flat(p - hero.position);
            away = away.sqrMagnitude < .01f ? Vector3.forward : away.normalized;
            e.body.position = Move(p, away * e.data.speed * .75f * dt);
            float yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            e.body.rotation = Quaternion.Euler(0, Mathf.LerpAngle(e.body.eulerAngles.y, yaw, 1f - Mathf.Exp(-10f * dt)), 0);
            return true;
        }

        void ResetSustain(bool keepVisuals = false)
        {
            if (!keepVisuals)
            {
                foreach (var orb in orbs) { if (orb.visual) Destroy(orb.visual.gameObject); if (orb.aura) Destroy(orb.aura); }
                foreach (var rise in rises) if (rise.ring) Destroy(rise.ring);
            }
            orbs.Clear(); rises.Clear();
            orbShield = orbShieldTime = 0; lastOrbTime = -99f;
            heroWet = false; wetTime = 0; nextWaterWarn = WaterGrace; waterSummoned = 0;
        }

        // ---------- HUD: blue shield strip over the life bar, ripple border in water ----------
        RectTransform shieldBar;
        Image[] rippleEdges;

        void BuildSustainUI(RectTransform lifeRoom)
        {
            shieldBar = Fill(lifeRoom, 5, 22, LifeWidth, 13, OrbBlue, 0, 1, Pill).rectTransform;
            shieldBar.gameObject.SetActive(false);
            rippleEdges = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var edge = Fill(ui, 0, 0, 10, 10, new Color(.35f, .85f, .8f, 0), 0, 1);
                var r = edge.rectTransform;
                const float t = 18f;
                switch (i)
                {
                    case 0: r.anchorMin = new Vector2(0, 1); r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, 1); r.offsetMin = new Vector2(0, -t); r.offsetMax = Vector2.zero; break;
                    case 1: r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(.5f, 0); r.offsetMin = Vector2.zero; r.offsetMax = new Vector2(0, t); break;
                    case 2: r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, .5f); r.offsetMin = new Vector2(0, t); r.offsetMax = new Vector2(t, -t); break;
                    default: r.anchorMin = new Vector2(1, 0); r.anchorMax = Vector2.one; r.pivot = new Vector2(1, .5f); r.offsetMin = new Vector2(-t, t); r.offsetMax = new Vector2(0, -t); break;
                }
                edge.gameObject.SetActive(false);
                rippleEdges[i] = edge;
            }
        }

        void DrawSustainUI()
        {
            if (shieldBar) Stretch(shieldBar, LifeWidth * Mathf.Clamp01(orbShield / Mathf.Max(1, MaxNow)));
            if (rippleEdges == null) return;
            for (int i = 0; i < rippleEdges.Length; i++)
            {
                var edge = rippleEdges[i];
                if (!edge) continue;
                if (edge.gameObject.activeSelf != heroWet) edge.gameObject.SetActive(heroWet);
                if (!heroWet) continue;
                float wave = Mathf.Sin(Time.time * 4.2f + i * 1.7f) * .5f + .5f;
                edge.color = new Color(.35f, .85f, .8f, .16f + wave * .22f);
                float thick = 12f + wave * 12f;
                var r = edge.rectTransform;
                if (i == 0) r.offsetMin = new Vector2(0, -thick);
                else if (i == 1) r.offsetMax = new Vector2(0, thick);
                else if (i == 2) r.offsetMax = new Vector2(thick, -18f);
                else r.offsetMin = new Vector2(-thick, 18f);
            }
        }
    }
}
