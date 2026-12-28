using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // v18: Kenney Particle Pack (CC0) URP loader, real ground telegraphs & detonations
    // (no generic red spheres/lines), physical 3D spike/rock/dart traps, and clear status VFX
    // (poison, chill/slow, burn, stun).
    public sealed partial class PocketGame
    {
        enum StrikeStyle
        {
            Default,
            EnemyMelee,
            EnemyMagic,
            HeroSkill,
            Spike,
            Rock,
            Dart,
            Fire,
            Ice,
            Poison,
            Arcane,
            Shockwave
        }

        // ---------- Kenney Particle Pack (CC0) texture cache ----------
        static readonly Dictionary<string, Texture2D> vfxPackCache = new();

        static Texture2D VfxPackTex(string name, Texture2D fallback = null)
        {
            if (vfxPackCache.TryGetValue(name, out var cached) && cached) return cached;
            var tex = Resources.Load<Texture2D>("Pocket/VfxPack/" + name);
            if (tex) { vfxPackCache[name] = tex; return tex; }
            return fallback ? fallback : PocketFx.SoftDot();
        }

        // ---------- Procedural 3D Spike Cluster mesh (shared, lightweight) ----------
        static Mesh spikeConeMesh;
        static Material spikeMetalMat, spikeBaseMat, rockTrapMat, dartTrapMat;

        static Mesh SpikeConeMesh()
        {
            if (spikeConeMesh) return spikeConeMesh;
            const int sides = 6;
            var verts = new Vector3[sides + 2];
            var uvs = new Vector2[sides + 2];
            var tris = new int[sides * 3];
            verts[0] = new Vector3(0f, 1.15f, 0f); // sharp tip
            uvs[0] = new Vector2(0.5f, 1f);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * 0.14f, 0f, Mathf.Sin(a) * 0.14f);
                uvs[i + 1] = new Vector2(i / (float)sides, 0f);
                int next = (i + 1) % sides;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }
            spikeConeMesh = new Mesh { name = "SpikeCone", vertices = verts, uv = uvs, triangles = tris };
            spikeConeMesh.RecalculateNormals();
            spikeConeMesh.RecalculateBounds();
            return spikeConeMesh;
        }

        Material SpikeMetalMaterial()
        {
            if (spikeMetalMat) return spikeMetalMat;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            spikeMetalMat = new Material(sh) { name = "M_SpikeMetal" };
            spikeMetalMat.SetColor("_BaseColor", new Color(0.76f, 0.78f, 0.84f, 1f));
            spikeMetalMat.SetFloat("_Metallic", 0.82f);
            spikeMetalMat.SetFloat("_Smoothness", 0.68f);
            return spikeMetalMat;
        }

        Material SpikeBaseMaterial()
        {
            if (spikeBaseMat) return spikeBaseMat;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            spikeBaseMat = new Material(sh) { name = "M_SpikeBase" };
            spikeBaseMat.SetColor("_BaseColor", new Color(0.22f, 0.21f, 0.24f, 1f));
            spikeBaseMat.SetFloat("_Metallic", 0.45f);
            spikeBaseMat.SetFloat("_Smoothness", 0.35f);
            return spikeBaseMat;
        }

        Material RockTrapMaterial()
        {
            if (rockTrapMat) return rockTrapMat;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            rockTrapMat = new Material(sh) { name = "M_RockTrap" };
            rockTrapMat.SetColor("_BaseColor", new Color(0.46f, 0.41f, 0.37f, 1f));
            rockTrapMat.SetFloat("_Smoothness", 0.18f);
            return rockTrapMat;
        }

        Material DartTrapMaterial()
        {
            if (dartTrapMat) return dartTrapMat;
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            dartTrapMat = new Material(sh) { name = "M_DartTrap" };
            dartTrapMat.SetColor("_BaseColor", new Color(1.4f, 0.88f, 0.36f, 1f));
            return dartTrapMat;
        }

        Transform CreateSpikeCluster(Transform parent, Vector3 groundPos, float radius)
        {
            var root = new GameObject("Espinhos3D").transform;
            root.SetParent(parent, false);
            root.position = groundPos;

            // Dark iron floor plate with holes
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plate.name = "PlacaEspinhos";
            Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(root, false);
            plate.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            plate.transform.localScale = new Vector3(radius * 1.55f, 0.03f, radius * 1.55f);
            var pr = plate.GetComponent<Renderer>();
            pr.sharedMaterial = SpikeBaseMaterial();
            pr.shadowCastingMode = ShadowCastingMode.Off;

            // Movable spikes group
            var spikes = new GameObject("Laminas").transform;
            spikes.SetParent(root, false);
            spikes.localPosition = new Vector3(0f, -1.05f, 0f);

            var mesh = SpikeConeMesh();
            var mat = SpikeMetalMaterial();
            float r = Mathf.Clamp(radius * 0.45f, 0.28f, 0.72f);
            Vector3[] offsets =
            {
                Vector3.zero,
                new(r, 0f, 0f), new(-r, 0f, 0f),
                new(0f, 0f, r), new(0f, 0f, -r),
                new(r * 0.72f, 0f, r * 0.72f), new(-r * 0.72f, 0f, -r * 0.72f)
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                var sp = new GameObject("Espinho_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                sp.transform.SetParent(spikes, false);
                sp.transform.localPosition = offsets[i];
                float hScale = i == 0 ? 1.18f : (i % 2 == 0 ? 0.96f : 1.05f);
                sp.transform.localScale = new Vector3(1.1f, hScale, 1.1f);
                sp.transform.localRotation = Quaternion.Euler(
                    i == 0 ? 0f : (offsets[i].z * 8f),
                    i * 51f,
                    i == 0 ? 0f : (-offsets[i].x * 8f));
                sp.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = sp.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
            return spikes;
        }

        // ---------- Active physical trap animations (spikes lingering up & retracting, falling rocks, darts) ----------
        sealed class ActiveTrapAnim
        {
            public GameObject root;
            public Transform movable;
            public Vector3 startPos, endPos;
            public float elapsed, hold, retract;
            public bool isDart;
        }
        readonly List<ActiveTrapAnim> activeTrapAnims = new();

        // ---------- Tile-based timed spikes (tile.c == "s") ----------
        readonly List<(Transform spikes, GameObject warnQuad, Vector3 pos)> tileSpikes = new();

        void ResetV18Effects()
        {
            activeTrapAnims.Clear();
            tileSpikes.Clear();
            heroPoisonPs = null;
            heroChillPs = null;
            foeStatusVfx.Clear();
            statusVfxClock = 0f;
        }

        void BuildTileSpikes()
        {
            tileSpikes.Clear();
            if (!world || book?.cells == null) return;
            Transform parent = null;
            foreach (var t in book.cells)
            {
                if (t.c != "s") continue;
                if (!parent)
                {
                    parent = new GameObject("EspinhosDePiso").transform;
                    parent.SetParent(world, false);
                }
                Vector3 p = board.Center(t);
                var blades = CreateSpikeCluster(parent, p, 1.15f);
                var warn = MakeGroundQuad("AvisoEspinhoPiso", parent, p + Vector3.up * 0.05f, 2.3f, 2.3f,
                    VfxPackTex("scorch_02"), new Color(0.95f, 0.52f, 0.16f, 0.35f), true);
                tileSpikes.Add((blades, warn, p));
            }
        }

        void UpdateV18Traps(float dt)
        {
            // 1. Update lingering spike clusters & flying darts
            for (int i = activeTrapAnims.Count - 1; i >= 0; i--)
            {
                var a = activeTrapAnims[i];
                if (!a.root || !a.movable) { activeTrapAnims.RemoveAt(i); continue; }
                a.elapsed += dt;
                if (a.isDart)
                {
                    float t = Mathf.Clamp01(a.elapsed / Mathf.Max(0.05f, a.hold));
                    a.movable.position = Vector3.Lerp(a.startPos, a.endPos, t);
                    if (t >= 1f) { Destroy(a.root); activeTrapAnims.RemoveAt(i); }
                    continue;
                }
                if (a.elapsed <= a.hold)
                {
                    // Pop up quickly in first 0.09s, then hold firmly visible
                    float pop = Mathf.Clamp01(a.elapsed / 0.09f);
                    float ease = 1f - Mathf.Pow(1f - pop, 3f);
                    a.movable.localPosition = Vector3.Lerp(a.startPos, a.endPos, ease);
                }
                else if (a.elapsed <= a.hold + a.retract)
                {
                    float r = Mathf.Clamp01((a.elapsed - a.hold) / Mathf.Max(0.05f, a.retract));
                    a.movable.localPosition = Vector3.Lerp(a.endPos, a.startPos, r * r);
                }
                else
                {
                    Destroy(a.root);
                    activeTrapAnims.RemoveAt(i);
                }
            }

            // 2. Update timed tile spikes (tile.c == "s", synced with areaClock % 5 > 2.9f)
            if (tileSpikes.Count > 0)
            {
                float phase = areaClock % 5f;
                float targetY;
                bool warnOn;
                if (phase > 2.9f)
                {
                    float up = Mathf.Clamp01((phase - 2.9f) / 0.12f);
                    targetY = Mathf.Lerp(-0.95f, 0.05f, 1f - Mathf.Pow(1f - up, 3f));
                    warnOn = false;
                }
                else if (phase > 2.0f)
                {
                    float tremor = Mathf.Sin(phase * 38f) * 0.04f;
                    targetY = Mathf.Lerp(-0.95f, -0.78f, (phase - 2.0f) / 0.9f) + tremor;
                    warnOn = true;
                }
                else
                {
                    float down = Mathf.Clamp01(phase / 0.25f);
                    targetY = Mathf.Lerp(0.05f, -1.05f, down);
                    warnOn = false;
                }
                bool nowUp = phase > 2.9f;
                if (nowUp && !tileSpikesWereUp && hero)
                {
                    for (int i = 0; i < tileSpikes.Count; i++)
                    {
                        if (Distance(tileSpikes[i].pos, hero.position) < 13.5f)
                        {
                            Sfx("trap_spikes", .76f, .97f, 1.03f);
                            break;
                        }
                    }
                }
                tileSpikesWereUp = nowUp;

                for (int i = 0; i < tileSpikes.Count; i++)
                {
                    var ts = tileSpikes[i];
                    if (ts.spikes) ts.spikes.localPosition = new Vector3(0f, targetY, 0f);
                    if (ts.warnQuad && ts.warnQuad.activeSelf != warnOn) ts.warnQuad.SetActive(warnOn);
                }
            }
        }

        // ---------- Styled ground telegraphs & real impact VFX (replaces red cubes/cylinders) ----------
        GameObject MakeGroundQuad(string name, Transform parent, Vector3 pos, float sx, float sz, Texture2D tex, Color color, bool additive)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(sx, sz, 1f);
            var mat = new Material(PocketFx.Mat(additive, tex, name + "_mat"));
            mat.SetColor("_BaseColor", color);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        StrikeStyle InferStrikeStyle(bool friendly, bool line)
        {
            if (friendly) return StrikeStyle.HeroSkill;
            if (book != null)
            {
                if (book.theme == "gelo") return StrikeStyle.Ice;
                if (book.theme == "pantano") return StrikeStyle.Poison;
                if (book.theme == "vulcao") return StrikeStyle.Fire;
                if (book.theme == "torre") return StrikeStyle.Arcane;
            }
            return line ? StrikeStyle.EnemyMagic : StrikeStyle.EnemyMelee;
        }

        Color StrikeColor(StrikeStyle style, bool friendly) => style switch
        {
            StrikeStyle.HeroSkill => new Color(0.45f, 0.88f, 1.0f, 1f),
            StrikeStyle.Spike => new Color(0.95f, 0.56f, 0.22f, 1f),
            StrikeStyle.Rock => new Color(0.92f, 0.62f, 0.28f, 1f),
            StrikeStyle.Dart => new Color(1.0f, 0.72f, 0.26f, 1f),
            StrikeStyle.Fire => new Color(1.0f, 0.44f, 0.14f, 1f),
            StrikeStyle.Ice => new Color(0.46f, 0.86f, 1.0f, 1f),
            StrikeStyle.Poison => new Color(0.42f, 0.92f, 0.34f, 1f),
            StrikeStyle.Arcane => new Color(0.76f, 0.44f, 1.0f, 1f),
            StrikeStyle.Shockwave => new Color(1.0f, 0.62f, 0.20f, 1f),
            _ => friendly ? new Color(0.45f, 0.88f, 1.0f, 1f) : new Color(1.0f, 0.50f, 0.18f, 1f)
        };

        void BuildStyledStrike(Strike s)
        {
            Color c = s.customTint ?? StrikeColor(s.style, s.player);
            var root = new GameObject("Telegraph_" + s.style);
            root.transform.SetParent(world, false);
            root.transform.position = s.center;
            if (s.line && s.axis.sqrMagnitude > 0.01f)
                root.transform.rotation = Quaternion.LookRotation(s.axis);
            s.mark = root;

            if (s.line)
            {
                // Contraste escuro ("black twin") sob a trilha para legibilidade AAA em qualquer piso
                var darkLane = MakeGroundQuad("ContrasteChao", root.transform,
                    root.transform.TransformPoint(new Vector3(0f, 0.025f, s.length * 0.5f)),
                    s.width * 2.25f, s.length * 1.02f, VfxPackTex("trace_05"), new Color(0.06f, 0.03f, 0.08f, 0.48f), false);
                darkLane.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                // Styled energy lane / rune corridor (not a solid red box!)
                var baseTex = VfxPackTex(s.style == StrikeStyle.Dart ? "trace_03" : "trace_05");
                var outer = MakeGroundQuad("TrilhaBase", root.transform,
                    root.transform.TransformPoint(new Vector3(0f, 0.045f, s.length * 0.5f)),
                    s.width * 2.1f, s.length, baseTex, new Color(c.r, c.g, c.b, 0.48f), true);
                outer.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var fillQuad = MakeGroundQuad("TrilhaCarga", root.transform,
                    root.transform.TransformPoint(new Vector3(0f, 0.065f, 0.1f)),
                    s.width * 1.45f, s.length, VfxPackTex("muzzle_04"), new Color(c.r * 1.25f, c.g * 1.2f, c.b * 1.15f, 0.78f), true);
                fillQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                fillQuad.transform.localScale = new Vector3(s.width * 1.45f, 0.15f, 1f);
                s.fill = fillQuad.transform;

                // Origin muzzle: só usa runa mágica em golpes arcanos/gelo/herói; bichos e golpes físicos usam clarão orgânico/poeira
                bool arcaneOrigin = s.style is StrikeStyle.Arcane or StrikeStyle.EnemyMagic or StrikeStyle.HeroSkill or StrikeStyle.Ice;
                string originTex = arcaneOrigin ? "magic_04" : s.style == StrikeStyle.Poison ? "smoke_04" : "scorch_02";
                MakeGroundQuad("RunaOrigem", root.transform,
                    root.transform.TransformPoint(new Vector3(0f, 0.075f, 0.35f)),
                    s.width * 1.9f, s.width * 1.9f, VfxPackTex(originTex), new Color(c.r * 1.2f, c.g * 1.2f, c.b * 1.2f, 0.72f), true)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else
            {
                // Telegrafia condizente com a natureza do ataque (sem símbolo arcano em gosmas, sapos, bichos ou pancadas físicas!)
                bool isMagicStyle = s.style is StrikeStyle.Arcane or StrikeStyle.EnemyMagic or StrikeStyle.HeroSkill or StrikeStyle.Ice;
                string baseName = s.style switch
                {
                    StrikeStyle.Spike => "scorch_02",
                    StrikeStyle.Rock => "scorch_01",
                    StrikeStyle.Poison => "smoke_04",
                    StrikeStyle.Fire => "scorch_02",
                    StrikeStyle.Arcane => "magic_05",
                    StrikeStyle.Shockwave => "scorch_01",
                    StrikeStyle.EnemyMelee => "circle_02",
                    _ => "circle_02"
                };
                Texture2D fillTex = isMagicStyle
                    ? AreaTex()
                    : s.style == StrikeStyle.Poison ? VfxPackTex("circle_02")
                    : s.style == StrikeStyle.Fire ? VfxPackTex("fire_01")
                    : VfxPackTex("circle_03");
                float dia = s.width * 2.05f;
                // Disco escuro de contraste ("black twin") para destacar o aviso mesmo em areia/neve
                MakeGroundQuad("ContrasteChao", root.transform, s.center + Vector3.up * 0.025f,
                    dia * 1.08f, dia * 1.08f, DiscTexture(), new Color(0.06f, 0.03f, 0.08f, 0.44f), false);

                MakeGroundQuad("RunaBase", root.transform, s.center + Vector3.up * 0.045f,
                    dia, dia, s.style == StrikeStyle.Ice ? FrostTex() : VfxPackTex(baseName), new Color(c.r * 1.1f, c.g * 1.1f, c.b * 1.1f, 0.56f), true);

                var fillQuad = MakeGroundQuad("RunaCarga", root.transform, s.center + Vector3.up * 0.07f,
                    dia, dia, fillTex,
                    new Color(c.r * 1.25f, c.g * 1.2f, c.b * 1.15f, 0.84f), true);
                fillQuad.transform.localScale = new Vector3(0.15f, 0.15f, 1f);
                s.fill = fillQuad.transform;

                // Physical pre-telegraph props for Spike and Rock traps
                if (s.style == StrikeStyle.Spike)
                {
                    s.prop = CreateSpikeCluster(root.transform, s.center - Vector3.up * 0.04f, s.width);
                    s.prop.localPosition = new Vector3(0f, -0.98f, 0f);
                }
                else if (s.style == StrikeStyle.Rock)
                {
                    var boulder = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    boulder.name = "RochaCaindo";
                    Destroy(boulder.GetComponent<Collider>());
                    boulder.transform.SetParent(root.transform, false);
                    boulder.transform.localPosition = new Vector3(0f, 10.5f, 0f);
                    boulder.transform.localScale = new Vector3(s.width * 0.75f, s.width * 0.62f, s.width * 0.72f);
                    boulder.GetComponent<Renderer>().sharedMaterial = RockTrapMaterial();
                    s.prop = boulder.transform;
                }
            }
        }

        void UpdateStyledStrike(Strike s)
        {
            if (!s.mark) return;
            float t = Mathf.Clamp01(1f - s.delay / Mathf.Max(0.01f, s.lead));
            if (s.fill)
            {
                if (s.line)
                {
                    float curLen = Mathf.Lerp(0.25f, s.length, t);
                    s.fill.localScale = new Vector3(s.width * 1.45f, curLen, 1f);
                    s.fill.localPosition = new Vector3(0f, 0.06f, curLen * 0.5f);
                }
                else
                {
                    float dia = s.width * 2.05f;
                    float cur = Mathf.Lerp(dia * 0.15f, dia, t);
                    s.fill.localScale = new Vector3(cur, cur, 1f);
                    s.fill.localRotation = Quaternion.Euler(90f, t * 75f, 0f);
                }
            }
            if (s.prop)
            {
                if (s.style == StrikeStyle.Spike)
                {
                    // Tips peek and tremble right before erupting
                    float peek = t > 0.55f ? Mathf.Lerp(-0.95f, -0.72f, (t - 0.55f) / 0.45f) + Mathf.Sin(t * 42f) * 0.03f : -0.98f;
                    s.prop.localPosition = new Vector3(0f, peek, 0f);
                }
                else if (s.style == StrikeStyle.Rock)
                {
                    // Accelerating fall from above
                    float y = Mathf.Lerp(10.5f, 0.45f, t * t);
                    s.prop.localPosition = new Vector3(0f, y, 0f);
                    s.prop.Rotate(140f * Time.deltaTime, 90f * Time.deltaTime, 0f);
                }
            }
        }

        void DetonateStyledStrike(Strike s)
        {
            if (!world) return;
            Color c = StrikeColor(s.style, s.player);

            if (s.style == StrikeStyle.Spike)
            {
                // Spawn physical 3D spikes erupting out of the ground and staying visible before retracting!
                var holder = new GameObject("EspinhosAtivos");
                holder.transform.SetParent(world, false);
                var blades = CreateSpikeCluster(holder.transform, s.center - Vector3.up * 0.04f, s.width);
                blades.localPosition = new Vector3(0f, -0.92f, 0f);
                activeTrapAnims.Add(new ActiveTrapAnim
                {
                    root = holder,
                    movable = blades,
                    startPos = new Vector3(0f, -0.98f, 0f),
                    endPos = new Vector3(0f, 0.06f, 0f),
                    hold = 0.65f,
                    retract = 0.28f
                });
                VfxDustBurst(s.center, new Color(0.68f, 0.62f, 0.56f, 0.72f), s.width * 0.85f, 10);
                VfxRadialSparks(s.center + Vector3.up * 0.35f, new Color(1f, 0.92f, 0.72f), new Color(0.85f, 0.55f, 0.25f), 10);
                Sfx("trap_spikes", 1f, .96f, 1.04f);
                return;
            }

            if (s.style == StrikeStyle.Dart)
            {
                // Flying glowing dart/spear along the corridor
                var holder = new GameObject("DardoAtivo");
                holder.transform.SetParent(world, false);
                var bolt = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bolt.name = "Projetil";
                Destroy(bolt.GetComponent<Collider>());
                bolt.transform.SetParent(holder.transform, false);
                bolt.transform.localScale = new Vector3(0.18f, 0.14f, 1.35f);
                bolt.transform.rotation = Quaternion.LookRotation(s.axis.sqrMagnitude > 0.01f ? s.axis : Vector3.forward);
                bolt.GetComponent<Renderer>().sharedMaterial = DartTrapMaterial();
                Vector3 a = s.center + Vector3.up * 0.85f;
                Vector3 b = a + (s.axis.sqrMagnitude > 0.01f ? s.axis.normalized : Vector3.forward) * s.length;
                bolt.transform.position = a;
                activeTrapAnims.Add(new ActiveTrapAnim { root = holder, movable = bolt.transform, startPos = a, endPos = b, hold = 0.22f, isDart = true });
                VfxLineBlast(s.center, s.axis, s.width, s.length, c);
                Sfx("trap_darts", 1f, .96f, 1.04f);
                return;
            }

            if (s.style == StrikeStyle.Rock)
            {
                VfxGroundRing(s.center, s.width * 2.2f, "scorch_01", new Color(0.95f, 0.72f, 0.42f, 0.9f), 0.55f);
                VfxDustBurst(s.center, new Color(0.62f, 0.54f, 0.44f, 0.82f), s.width * 1.15f, 14);
                VfxRadialSparks(s.center + Vector3.up * 0.4f, new Color(1f, 0.82f, 0.45f), new Color(0.65f, 0.45f, 0.28f), 14);
                Sfx("trap_rocks", 1f, .96f, 1.04f);
                return;
            }

            if (s.line)
            {
                VfxLineBlast(s.center, s.axis, s.width, s.length, s.customTint ?? c);
                if (!s.player) VfxEnemyPowerDetonation(s);
                return;
            }

            // Circular / ring detonation: shockwave + elemental particles
            Color detCol = s.customTint ?? c;
            string ringTex = s.style switch
            {
                StrikeStyle.Fire => "fire_01",
                StrikeStyle.Poison => "smoke_04",
                StrikeStyle.Arcane => "magic_05",
                _ => "circle_03"
            };
            if (s.style == StrikeStyle.Ice) FadeQuad(s.center + Vector3.up * .09f, FrostTex(), detCol * 1.8f, s.width * 2.3f, .7f, .25f);
            else VfxGroundRing(s.center, s.width * 2.15f, ringTex, detCol, 0.48f);
            VfxRadialSparks(s.center + Vector3.up * 0.35f, Color.Lerp(detCol, Color.white, 0.45f), detCol, s.width > 2.2f ? 18 : 11);
            if (!s.player) VfxEnemyPowerDetonation(s);
            else if (s.style is StrikeStyle.Fire or StrikeStyle.Poison or StrikeStyle.EnemyMelee or StrikeStyle.Shockwave)
                VfxDustBurst(s.center, new Color(detCol.r, detCol.g, detCol.b, 0.55f), s.width * 0.9f, 8);
        }

        void VfxGroundRing(Vector3 pos, float size, string texName, Color color, float life)
        {
            var ps = OneShotFx("VFX_OndaChao", pos + Vector3.up * 0.08f, true, VfxPackTex(texName), life + 0.15f);
            if (!ps) return;
            var main = ps.main;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = new Color(color.r * 1.25f, color.g * 1.25f, color.b * 1.25f, 0.95f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.28f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 1.28f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.06f, 0.45f);
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            ps.Emit(1);
        }

        void VfxLineBlast(Vector3 origin, Vector3 axis, float width, float length, Color color)
        {
            Vector3 dir = axis.sqrMagnitude > 0.01f ? Flat(axis).normalized : Vector3.forward;
            var ps = OneShotFx("VFX_FeixeLinha", origin + Vector3.up * 0.75f, true, VfxPackTex("spark_05"), 0.55f);
            if (!ps) return;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, Mathf.Clamp(width * 0.65f, 0.35f, 0.95f));
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, 0.4f), color);
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.45f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 3.2f;
            int steps = Mathf.Clamp(Mathf.RoundToInt(length * 1.8f), 6, 18);
            for (int i = 0; i < steps; i++)
            {
                float dist = (i + 0.5f) / steps * length;
                var ep = new ParticleSystem.EmitParams
                {
                    position = origin + dir * dist + Vector3.up * Random.Range(0.45f, 1.05f) + Random.insideUnitSphere * (width * 0.25f),
                    velocity = dir * Random.Range(5.5f, 10.5f)
                };
                ps.Emit(ep, 1);
            }
            VfxGroundRing(origin + dir * length, Mathf.Max(1.6f, width * 2.2f), "star_08", color, 0.32f);
        }

        void VfxDustBurst(Vector3 pos, Color color, float radius, int count)
        {
            var ps = OneShotFx("VFX_NuvemImpacto", pos + Vector3.up * 0.18f, false, VfxPackTex("smoke_04"), 0.85f);
            if (!ps) return;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.68f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = color;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = Mathf.Max(0.25f, radius * 0.6f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.08f, 0.5f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1.65f)));
            ps.Emit(count);
        }

        void VfxRadialSparks(Vector3 pos, Color a, Color b, int count)
        {
            var ps = OneShotFx("VFX_FaiscasImpacto", pos, true, VfxPackTex("spark_04"), 0.65f);
            if (!ps) return;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 6.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.42f);
            main.gravityModifier = 1.4f;
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.25f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.05f, 0.5f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 2.2f;
            ps.Emit(count);
        }

        // ---------- Clear Status VFX (Poison, Chill/Slow, Burn, Stun) ----------
        ParticleSystem heroPoisonPs, heroChillPs;
        sealed class FoeStatusNodes { public ParticleSystem burn, slow, stun; }
        readonly Dictionary<Opponent, FoeStatusNodes> foeStatusVfx = new();
        float statusVfxClock;

        ParticleSystem MakeStatusEmitter(string name, Transform parent, Vector3 localPos, string texName, Color colA, Color colB, float rate, float sizeMin, float sizeMax, float speed, float grav, float orbital = 0f, bool additive = true)
        {
            var ps = PocketFx.Make(name, parent, parent.TransformPoint(localPos), additive, VfxPackTex(texName));
            ps.transform.localPosition = localPos;
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.gravityModifier = grav;
            main.maxParticles = 18;
            var em = ps.emission; em.rateOverTime = rate;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.58f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            if (Mathf.Abs(orbital) > 0.01f)
            {
                var vel = ps.velocityOverLifetime; vel.enabled = true;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(orbital);
            }
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 1f, 0.12f, 0.6f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            ps.Play();
            return ps;
        }

        void ToggleEmitter(ParticleSystem ps, bool on)
        {
            if (!ps) return;
            var em = ps.emission;
            if (em.enabled != on) em.enabled = on;
            if (on && !ps.isPlaying) ps.Play();
        }

        void UpdateStatusVfx(float dt)
        {
            if (!hero || !world) return;
            // Hero Poison (green bubbling toxic cloud)
            if (poison > 0.05f && !heroPoisonPs)
                heroPoisonPs = MakeStatusEmitter("VFX_VenenoHeroi", hero, Vector3.up * 0.75f, "smoke_04",
                    new Color(0.36f, 0.96f, 0.30f, 0.9f), new Color(0.72f, 1f, 0.25f, 0.85f), 14f, 0.34f, 0.62f, 1.15f, -0.22f, 1.4f, true);
            ToggleEmitter(heroPoisonPs, poison > 0.05f);

            // Hero Chill/Slow (icy blue crystals & frost)
            if (chill > 0.05f && !heroChillPs)
                heroChillPs = MakeStatusEmitter("VFX_FrioHeroi", hero, Vector3.up * 0.65f, "star_04",
                    new Color(0.45f, 0.88f, 1f, 0.95f), new Color(0.86f, 0.96f, 1f, 0.9f), 14f, 0.28f, 0.52f, 0.65f, 0.08f, 1.8f, true);
            ToggleEmitter(heroChillPs, chill > 0.05f);

            // Enemy statuses: Burn, Slow, Stun (throttled lightly for FPS)
            statusVfxClock -= dt;
            if (statusVfxClock > 0f) return;
            statusVfxClock = 0.08f;

            for (int i = 0; i < foes.Count; i++)
            {
                var f = foes[i];
                if (f.hp <= 0 || !f.body) continue;
                bool any = f.burn > 0.05f || f.slow > 0.05f || f.stun > 0.05f;
                if (!any && !foeStatusVfx.ContainsKey(f)) continue;
                if (!foeStatusVfx.TryGetValue(f, out var nodes))
                {
                    nodes = new FoeStatusNodes();
                    foeStatusVfx[f] = nodes;
                }
                float h = Mathf.Clamp(f.data.scale > 0 ? f.data.scale * 1.45f : 1.5f, 1.1f, 2.8f);
                if (f.burn > 0.05f && !nodes.burn)
                    nodes.burn = MakeStatusEmitter("VFX_Queimadura", f.body, Vector3.up * (h * 0.45f), "fire_01",
                        new Color(1f, 0.68f, 0.16f, 1f), new Color(1f, 0.28f, 0.06f, 0.95f), 16f, 0.42f, 0.78f, 1.45f, -0.35f, 0f, true);
                ToggleEmitter(nodes.burn, f.burn > 0.05f);

                if (f.slow > 0.05f && !nodes.slow)
                    nodes.slow = MakeStatusEmitter("VFX_Lentidao", f.body, Vector3.up * 0.35f, "star_04",
                        new Color(0.42f, 0.86f, 1f, 0.95f), new Color(0.84f, 0.96f, 1f, 0.9f), 12f, 0.28f, 0.52f, 0.55f, 0.05f, 1.8f, true);
                ToggleEmitter(nodes.slow, f.slow > 0.05f);

                if (f.stun > 0.05f && !nodes.stun)
                    nodes.stun = MakeStatusEmitter("VFX_Atordoamento", f.body, Vector3.up * (h + 0.35f), "star_06",
                        new Color(1f, 0.92f, 0.32f, 1f), new Color(1f, 0.72f, 0.18f, 0.95f), 10f, 0.28f, 0.48f, 0.12f, 0f, 5.2f, true);
                ToggleEmitter(nodes.stun, f.stun > 0.05f);
            }
        }
    }
}
