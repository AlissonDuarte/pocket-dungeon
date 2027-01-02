using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // v17: Hi3D model integration (16 Crypt & Swamp models), rigged/static scaling,
    // custom URP spectral/gelatinous materials, Sapo de Cartola NPC, and living ambient fauna.
    public sealed partial class PocketGame
    {
        sealed class AmbientCritter
        {
            public Transform body;
            public string kind; // "beetle", "dragonfly", "mudfish", "toad_npc"
            public Vector3 anchor;
            public float phase, speed, radius, timer;
        }

        readonly List<AmbientCritter> ambientCritters = new();

        void ClearAmbientFauna() => ambientCritters.Clear();

        /// <summary>Resolves the Hi3D asset id for an enemy/boss in the current book, or null if none.</summary>
        string ResolveHi3DEnemyId(Foe data, bool elite, bool boss)
        {
            if (data == null) return null;
            string id = data.id;
            if (id == "morcego" && selectedBook == 1) id = "mutuca";
            else if (id == "bruxa" && (elite || boss)) id = "bruxa_lodo";
            else if (id == "lodinho") id = "lodo";
            return Swap(id, null);
        }

        static bool IsRiggedHi3D(string key) =>
            key is "hi3d/carcereiro" or "hi3d/rei" or "hi3d/npc_aprendiz" or "hi3d/bruxa" or "hi3d/bruxa_lodo" or "hi3d/cartografo";

        GameObject SpawnHi3DEnemy(string key, Foe data, bool elite, bool boss, Vector3 p, Transform body)
        {
            if (IsRiggedHi3D(key))
            {
                float s = key switch
                {
                    "hi3d/carcereiro" => 1.32f,
                    "hi3d/rei" => 1.52f,
                    "hi3d/bruxa_lodo" => 1.32f,
                    "hi3d/bruxa" => 1.20f,
                    "hi3d/cartografo" => 1.0f,
                    _ => 1.15f
                };
                if (elite && key != "hi3d/bruxa_lodo") s *= 1.18f;
                var riggedGo = NativeModel(key, p, body, s, 0f);
                if (riggedGo && key == "hi3d/cartografo")
                    riggedGo.transform.position += Vector3.up * 0.35f;
                return riggedGo;
            }

            float h = key switch
            {
                "hi3d/rato" => 0.78f,
                "hi3d/morcego" => 1.05f,
                "hi3d/mutuca" => 1.15f,
                "hi3d/sapo" => 1.12f,
                "hi3d/sapo_rei" => 3.25f,
                "hi3d/lodo" => data.id == "lodinho" ? 0.68f : 1.12f,
                "hi3d/lodao" => 2.55f,
                "hi3d/escriba_bestial" => 1.28f,
                "hi3d/cartografo" => 2.85f,
                _ => 1.55f * Mathf.Max(0.6f, data.scale)
            };
            if (elite && !boss && key != "hi3d/lodao" && key != "hi3d/escriba_bestial") h *= 1.25f;
            var go = Model(key, p, body, h, 0f, maxFootprint: h * 1.75f);
            if (go && (key is "hi3d/morcego" or "hi3d/mutuca"))
                go.transform.position += Vector3.up * 0.75f;
            else if (go && key == "hi3d/cartografo")
                go.transform.position += Vector3.up * 0.35f;
            return go;
        }

        /// <summary>Spawns non-intrusive living ambient fauna and the Swamp Sapo de Cartola NPC.</summary>
        void BuildV17AmbientFauna()
        {
            ambientCritters.Clear();
            if (!world || board == null) return;
            var root = new GameObject("FaunaAmbiente").transform;
            root.SetParent(world, false);

            if (selectedBook == 0)
            {
                // Crypt: 6 wandering candle beetles (escaravelho_vela)
                string key = Swap("fauna_escaravelho", null);
                if (key == null) return;
                var spots = book.cells.Where(t => t.c == "." && string.IsNullOrEmpty(t.up) && t.area >= 0)
                    .OrderBy(t => Hash(t.x * 19, t.z * 37)).ToList();
                var used = new List<Vector3>();
                foreach (var t in spots)
                {
                    if (used.Count >= 6) break;
                    Vector3 c = board.Center(t);
                    if (used.Any(u => (u - c).sqrMagnitude < 12f * 12f)) continue;
                    used.Add(c);
                    var holder = new GameObject("EscaravelhoAmbiente").transform;
                    holder.SetParent(root, false);
                    holder.position = c;
                    var beetleModel = Model(key, c, holder, 0.56f, 0f, maxFootprint: 0.75f);
                    if (beetleModel) PrepareEmbeddedAnimation(beetleModel);
                    var flame = Primitive(PrimitiveType.Sphere, "Lume", c + Vector3.up * 0.58f, Vector3.one * 0.11f, Ink("FFC966"), holder);
                    flame.GetComponent<Renderer>().sharedMaterial = FlameMaterial();
                    flame.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    ambientCritters.Add(new AmbientCritter
                    {
                        body = holder, kind = "beetle", anchor = c,
                        phase = used.Count * 1.1f, speed = 0.65f + (used.Count % 3) * 0.15f, radius = 1.1f
                    });
                }
            }
            else if (selectedBook == 1)
            {
                // Swamp NPC: Sapo de Cartola on a dry bank near the entrance hub
                string toadKey = Swap("pet_sapo_cartola", null);
                if (toadKey != null)
                {
                    Vector3 hub = ZoneCenter(0);
                    var dry = book.cells.Where(t => t.c == "." && !t.bridge && string.IsNullOrEmpty(t.up) &&
                            Distance(board.Center(t), hub) > 2.2f && Distance(board.Center(t), hub) < 9.5f)
                        .OrderBy(t => Distance(board.Center(t), hub + new Vector3(3.2f, 0f, 2.2f))).FirstOrDefault();
                    if (dry != null)
                    {
                        Vector3 tp = board.Center(dry);
                        var holder = new GameObject("Sapo de Cartola").transform;
                        holder.SetParent(root, false);
                        holder.position = tp;
                        Model(toadKey, tp, holder, 1.38f, 180f, maxFootprint: 1.5f);
                        Glow(tp + Vector3.up * 1.4f, Ink("FFD57A"), 5.2f, 1.8f);
                        ambientCritters.Add(new AmbientCritter { body = holder, kind = "toad_npc", anchor = tp, phase = 0f });
                    }
                }

                // Swamp: 8 hovering dragonflies (libelula) over water
                string flyKey = Swap("fauna_libelula", null);
                var water = book.cells.Where(IsSwampWater).OrderBy(t => Hash(t.x * 23, t.z * 41)).ToList();
                if (flyKey != null)
                {
                    var used = new List<Vector3>();
                    foreach (var t in water)
                    {
                        if (used.Count >= 8) break;
                        Vector3 c = board.Center(t);
                        if (used.Any(u => (u - c).sqrMagnitude < 11f * 11f)) continue;
                        used.Add(c);
                        var holder = new GameObject("LibelulaAmbiente").transform;
                        holder.SetParent(root, false);
                        holder.position = c + Vector3.up * 1.35f;
                        Model(flyKey, holder.position, holder, 0.56f, 0f, maxFootprint: 0.9f);
                        ambientCritters.Add(new AmbientCritter
                        {
                            body = holder, kind = "dragonfly", anchor = c + Vector3.up * 1.35f,
                            phase = used.Count * 0.9f, speed = 1.15f + (used.Count % 3) * 0.2f, radius = 1.6f
                        });
                    }
                }

                // Swamp: 6 leaping mudfish (peixe_lama) in water puddles
                string fishKey = Swap("fauna_peixe_lama", null);
                if (fishKey != null)
                {
                    var used = new List<Vector3>();
                    foreach (var t in water.Skip(4))
                    {
                        if (used.Count >= 6) break;
                        Vector3 c = board.Center(t);
                        if (used.Any(u => (u - c).sqrMagnitude < 12f * 12f)) continue;
                        used.Add(c);
                        var holder = new GameObject("PeixeLamaAmbiente").transform;
                        holder.SetParent(root, false);
                        holder.position = c + Vector3.down * 0.35f;
                        Model(fishKey, holder.position, holder, 0.62f, 0f, maxFootprint: 0.95f);
                        ambientCritters.Add(new AmbientCritter
                        {
                            body = holder, kind = "mudfish", anchor = c,
                            phase = used.Count * 1.35f, speed = 1f, radius = 0.85f
                        });
                    }
                }
            }
        }

        void UpdateV17AmbientFauna(float dt)
        {
            if (ambientCritters.Count == 0) return;
            for (int i = 0; i < ambientCritters.Count; i++)
            {
                var c = ambientCritters[i];
                if (!c.body) continue;
                c.phase += dt * c.speed;
                if (c.kind == "beetle")
                {
                    // Marcha orgânica: caminha em ciclo suave com pequenas pausas curtas e patas animadas
                    float cycle = Mathf.Repeat(c.phase, 6.283185f);
                    bool pausing = cycle > 5.35f;
                    if (!pausing)
                    {
                        Vector3 pos = c.anchor + new Vector3(Mathf.Cos(c.phase) * c.radius, 0f, Mathf.Sin(c.phase) * c.radius);
                        Vector3 vel = new Vector3(-Mathf.Sin(c.phase), 0f, Mathf.Cos(c.phase));
                        c.body.position = pos;
                        if (vel.sqrMagnitude > 0.01f)
                            c.body.rotation = Quaternion.Slerp(c.body.rotation, Quaternion.LookRotation(vel), Mathf.Clamp01(dt * 8f));
                        PlayChar(c.body, "Walking_A", 1.85f);
                    }
                    else
                    {
                        PlayChar(c.body, "Idle_A", 1.0f);
                    }
                }
                else if (c.kind == "dragonfly")
                {
                    Vector3 pos = c.anchor + new Vector3(Mathf.Sin(c.phase) * c.radius, Mathf.Sin(c.phase * 2.7f) * 0.22f, Mathf.Sin(c.phase * 2f) * c.radius * 0.55f);
                    Vector3 vel = new Vector3(Mathf.Cos(c.phase) * c.radius, 0f, Mathf.Cos(c.phase * 2f) * c.radius * 1.1f);
                    c.body.position = pos;
                    if (vel.sqrMagnitude > 0.01f) c.body.rotation = Quaternion.LookRotation(vel);
                }
                else if (c.kind == "mudfish")
                {
                    float cycle = Mathf.Repeat(c.phase, 3.6f);
                    bool jumping = cycle < 0.85f;
                    if (c.body.gameObject.activeSelf != jumping) c.body.gameObject.SetActive(jumping);
                    if (jumping)
                    {
                        float u = cycle / 0.85f;
                        float arcY = Mathf.Sin(u * Mathf.PI) * 1.15f - 0.18f;
                        Vector3 pos = c.anchor + new Vector3((u - 0.5f) * 1.4f, arcY, 0f);
                        c.body.position = pos;
                        c.body.rotation = Quaternion.Euler(0f, 90f, (0.5f - u) * 70f);
                    }
                }
                else if (c.kind == "toad_npc")
                {
                    float breathe = 1f + Mathf.Sin(time * 2.6f) * 0.03f;
                    c.body.localScale = new Vector3(1f, breathe, 1f);
                    if (hero)
                    {
                        Vector3 to = Flat(hero.position - c.anchor);
                        if (to.sqrMagnitude > 0.25f && to.sqrMagnitude < 49f)
                            c.body.rotation = Quaternion.Slerp(c.body.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-5f * dt));
                    }
                }
            }
        }
    }
}
