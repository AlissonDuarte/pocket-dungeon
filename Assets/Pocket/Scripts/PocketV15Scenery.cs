using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    /// <summary>Shared procedural particle helper (URP, no external prefabs).</summary>
    static class PocketFx
    {
        static Texture2D softDot, sparkTex, webTex;
        static readonly Dictionary<string, Material> mats = new();

        public static Texture2D SoftDot()
        {
            if (softDot) return softDot;
            const int size = 64;
            softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PocketFx dot" };
            var px = new Color[size * size];
            float c = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    px[y * size + x] = new Color(1, 1, 1, a * a * (3f - 2f * a));
                }
            softDot.SetPixels(px); softDot.Apply();
            return softDot;
        }

        // Four-point star with a hot core, for sparks and glints.
        public static Texture2D Spark()
        {
            if (sparkTex) return sparkTex;
            const int size = 64;
            sparkTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PocketFx spark" };
            var px = new Color[size * size];
            float c = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - c) / c, dy = Mathf.Abs(y - c) / c;
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 1.6f);
                    float rays = Mathf.Clamp01(1f - dx * 9f) * Mathf.Clamp01(1f - dy) + Mathf.Clamp01(1f - dy * 9f) * Mathf.Clamp01(1f - dx);
                    float a = Mathf.Clamp01(core * core + rays * .8f);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            sparkTex.SetPixels(px); sparkTex.Apply();
            return sparkTex;
        }

        public static Texture2D Web()
        {
            if (webTex) return webTex;
            const int size = 128;
            webTex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "PocketFx web" };
            var segments = new List<(Vector2, Vector2)>();
            Vector2 center = new Vector2(size * .5f, size * .5f);
            const int spokes = 9;
            var dirs = new Vector2[spokes];
            for (int i = 0; i < spokes; i++)
            {
                float angle = i * Mathf.PI * 2 / spokes + Mathf.Sin(i * 2.3f) * .12f;
                dirs[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                segments.Add((center, center + dirs[i] * size * .5f));
            }
            for (int ring = 1; ring <= 6; ring++)
            {
                float radius = ring * size * .075f;
                for (int i = 0; i < spokes; i++)
                {
                    float r0 = radius * (1 + Mathf.Sin(i * 1.7f + ring) * .06f);
                    float r1 = radius * (1 + Mathf.Sin((i + 1) * 1.7f + ring) * .06f);
                    segments.Add((center + dirs[i] * r0, center + dirs[(i + 1) % spokes] * r1));
                }
            }
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x, y);
                    float best = 99;
                    foreach (var (a, b) in segments)
                    {
                        Vector2 ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        best = Mathf.Min(best, (a + ab * t - p).magnitude);
                    }
                    float edge = Mathf.Clamp01(1 - (p - center).magnitude / (size * .5f));
                    float alpha = Mathf.Clamp01(1.25f - best) * Mathf.Clamp01(edge * 4f);
                    px[y * size + x] = new Color(1, 1, 1, alpha);
                }
            webTex.SetPixels(px); webTex.Apply(true);
            return webTex;
        }

        public static Material Mat(bool additive, Texture2D texture = null, string tag = null)
        {
            texture ??= SoftDot();
            string key = (additive ? "add_" : "alpha_") + texture.name + (tag ?? "");
            if (mats.TryGetValue(key, out var cached) && cached) return cached;
            var template = Resources.Load<Material>(additive ? "Pocket/ParticleAdditive" : "Pocket/ParticleAlpha");
            Material mat;
            if (template) mat = new Material(template);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                mat = new Material(shader);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", additive ? 2f : 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            mat.name = "PocketFx " + key;
            mat.SetTexture("_BaseMap", texture);
            mat.mainTexture = texture;
            mat.SetColor("_BaseColor", additive ? Color.white * 1.4f : Color.white);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mats[key] = mat;
            return mat;
        }

        /// <summary>Creates a stopped, looping system with sane defaults. Call Play() after configuring.</summary>
        public static ParticleSystem Make(string name, Transform parent, Vector3 position, bool additive, Texture2D texture = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var shape = ps.shape; shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Mat(additive, texture);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        public static Gradient Fade(Color color, float alpha, float inAt = .2f, float outAt = .75f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(alpha, inAt), new GradientAlphaKey(alpha, outAt), new GradientAlphaKey(0, 1) });
            return g;
        }

        public static Gradient Fade(Color from, Color to, float alpha, float inAt = .1f, float outAt = .6f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(from, 0), new GradientColorKey(to, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(alpha, inAt), new GradientAlphaKey(alpha, outAt), new GradientAlphaKey(0, 1) });
            return g;
        }
    }

    // v15: zero-cost scenery for the Crypt and the Swamp, Hi3D swap points and walkable deck junctions.
    public sealed partial class PocketGame
    {
        /// <summary>Junction tiles that close diagonal-only bridge contacts. They read and play as deck, not water.</summary>
        readonly HashSet<Vector2Int> swampDeckFill = new();
        readonly List<Vector3> torchFlameSpots = new();

        static int Hash(int x, int z) => (int)((uint)(x * 73856093 ^ z * 19349663) >> 3);
        static float Hash01(int x, int z, int salt) => (Hash(x * 31 + salt, z * 17 - salt * 7) % 1000) / 1000f;

        // ---------- Hi3D swap points ----------
        // Drop a model at Assets/Resources/Pocket/Models/hi3d/<id>.fbx and it replaces the fallback by technical name.
        // A talking NPC: the Hi3D model when it arrived (fitted to a height), else the KayKit rig at its native size
        // (Model() would shrink skinned files, whose imported bounds are 100x too big).
        Trigger PutNpc(Mission owner, string tag, string id, string fallback, Vector3 p, float nativeScale, float hi3dHeight)
        {
            string key = Swap(id, null);
            if (key != null)
            {
                if (IsRiggedHi3D(key))
                {
                    var riggedProp = Put(owner, tag, null, p, 1, Talkative);
                    NativeModel(key, p, riggedProp.model.transform, hi3dHeight / 1.85f, 0);
                    return riggedProp;
                }
                return Put(owner, tag, key, p, hi3dHeight, Talkative);
            }
            var prop = Put(owner, tag, null, p, 1, Talkative);
            if (!NativeModel(fallback, p, prop.model.transform, nativeScale, 0))
                Primitive(PrimitiveType.Cube, tag, p + Vector3.up * .5f, Vector3.one * .7f, Ink("B99058"), prop.model.transform);
            return prop;
        }

        string Swap(string id, string fallback)
        {
            if (string.IsNullOrEmpty(id)) return fallback;
            string key = "hi3d/" + id;
            if (!models.TryGetValue(key, out var asset)) models[key] = asset = Resources.Load<GameObject>("Pocket/Models/" + key);
            return asset ? key : fallback;
        }

        bool IsSwampWater(Tile t) => t != null && t.c == "m" && !t.bridge && !swampDeckFill.Contains(t.Key);
        bool IsSwampDeck(Vector2Int key) => board.Tiles.TryGetValue(key, out var t) && (t.bridge || swampDeckFill.Contains(key));

        void ComputeSwampDecks()
        {
            swampDeckFill.Clear();
            if (selectedBook != 1) return;
            var bridges = book.cells.Where(t => t.bridge).Select(t => t.Key).ToHashSet();
            foreach (var a in bridges)
                foreach (var diagonal in new[] { new Vector2Int(1, 1), new Vector2Int(1, -1) })
                {
                    var b = a + diagonal;
                    if (!bridges.Contains(b)) continue;
                    var o1 = new Vector2Int(b.x, a.y);
                    var o2 = new Vector2Int(a.x, b.y);
                    if (bridges.Contains(o1) || bridges.Contains(o2) || swampDeckFill.Contains(o1) || swampDeckFill.Contains(o2)) continue;
                    board.Tiles.TryGetValue(o1, out var t1);
                    board.Tiles.TryGetValue(o2, out var t2);
                    Tile pick = t1 != null && t1.c == "m" ? t1 : t2 != null && t2.c == "m" ? t2 : t1 ?? t2;
                    if (pick != null && pick.c == "m") swampDeckFill.Add(pick.Key);
                }
        }

        Material PondWater()
        {
            if (materials.TryGetValue(PondMaterialKey, out var water)) return water;
            var template = Resources.Load<Material>("Water_mat_01");
            if (!template) return null;
            water = new Material(template);
            // Properties exposed by the Simple Water Shader graph.
            water.SetColor("Color_36218622185947c6a5ae36366d8e21d8", new Color(.27f, .52f, .55f, .93f));
            water.SetColor("Color_93e06cd551a5449091bcde90b46765a0", new Color(.27f, .43f, .40f, .40f));
            water.SetFloat("Vector1_6f56a0970372485390c6587863c2374e", 0f);
            water.SetFloat("Vector1_6c82dffdd68049bcb019d3a9c64c92a0", 15f);
            water.SetFloat("Vector1_7273530c27a34c9f8ee5723b84f96baa", 0f);
            water.SetVector("Vector2_4351ac2be1d74054986ec5378db9d578", new Vector4(3, 3, 0, 0));
            water.SetFloat("Vector1_55003dfa023448c3bffa42f3ca4a99a4", .016f);
            water.SetFloat("Vector1_dada42ebfac44076897b6de67441ba32", .58f);
            water.renderQueue = (int)RenderQueue.Transparent - 10;
            materials[PondMaterialKey] = water;
            return water;
        }

        // ---------- Swamp ----------
        void BuildSwampScenery(Transform root)
        {
            if (selectedBook != 1) return;
            BuildSwampWater(root);
            BuildV16Bridges(root);
            DressSwampBanks(root);
            BuildSwampVfx();
        }

        void BuildSwampWater(Transform root)
        {
            var water = PondWater();
            if (!water) return;
            bool Wet(Vector2Int key) => board.Tiles.TryGetValue(key, out var t) && (IsSwampWater(t) || IsSwampDeck(key));
            var groups = new Dictionary<Vector2Int, List<Tile>>();
            foreach (var t in book.cells)
            {
                if (!Wet(t.Key)) continue;
                var chunk = new Vector2Int(Mathf.FloorToInt(t.x * Board.Cell / LightChunk), Mathf.FloorToInt(t.z * Board.Cell / LightChunk));
                if (!groups.TryGetValue(chunk, out var list)) groups[chunk] = list = new List<Tile>();
                list.Add(t);
            }
            foreach (var group in groups.Values)
            {
                var vertices = new List<Vector3>(); var colors = new List<Color32>(); var uv = new List<Vector2>(); var tris = new List<int>();
                foreach (var t in group)
                {
                    Vector3 c = board.Center(t) + Vector3.up * -.02f;
                    int first = vertices.Count;
                    for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++)
                        {
                            Vector3 v = c + new Vector3(i * 2.01f, 0, j * 2.01f);
                            vertices.Add(v);
                            uv.Add(new Vector2(v.x, v.z) / 3f);
                            bool all = true;
                            if (i != 0) all &= Wet(t.Key + new Vector2Int(i, 0));
                            if (j != 0) all &= Wet(t.Key + new Vector2Int(0, j));
                            if (i != 0 && j != 0) all &= Wet(t.Key + new Vector2Int(i, j));
                            colors.Add(new Color32(255, 255, 255, all ? (byte)255 : (byte)70));
                        }
                    for (int j = 0; j < 2; j++)
                        for (int i = 0; i < 2; i++)
                        {
                            int a = first + j * 3 + i;
                            tris.AddRange(new[] { a, a + 3, a + 4, a, a + 4, a + 1 });
                        }
                }
                var mesh = new Mesh { name = "Água do pântano", indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
                mesh.normals = Enumerable.Repeat(Vector3.up, vertices.Count).ToArray();
                mesh.RecalculateTangents(); mesh.RecalculateBounds();
                var go = new GameObject("Água do pântano", typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = PondLayer;
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = water;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        void BuildSwampBridges(Transform root)
        {
            Color[] plankTones = { Ink("8A6A47"), Ink("7A5C3D"), Ink("96754F") };
            Color beam = Ink("4E3B28"), postTone = Ink("5B4630"), rope = Ink("BFA273"), tie = Ink("3E2F22"), moss = Ink("587A3A");
            var posts = new Dictionary<Vector2Int, Vector3>();
            var postHeights = new Dictionary<Vector2Int, float>();
            int lights = 0;
            var decks = book.cells.Where(t => t.bridge || swampDeckFill.Contains(t.Key)).ToList();

            Vector2Int PostKey(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x * 2), Mathf.RoundToInt(p.z * 2));
            void AddPost(Vector3 p, float height)
            {
                var key = PostKey(p);
                if (posts.ContainsKey(key)) { postHeights[key] = Mathf.Max(postHeights[key], height); return; }
                posts[key] = p; postHeights[key] = height;
            }

            foreach (var t in decks)
            {
                Vector3 c = board.Center(t);
                int xRun = Board.Directions.Count(d => d.x != 0 && IsSwampDeck(t.Key + d));
                int zRun = Board.Directions.Count(d => d.y != 0 && IsSwampDeck(t.Key + d));
                bool alongX = xRun > zRun || (xRun == zRun && xRun == 0 && Hash(t.x, t.z) % 2 == 0);
                Vector3 run = alongX ? Vector3.right : Vector3.forward;
                Vector3 across = alongX ? Vector3.forward : Vector3.right;
                // Planks across the walking direction, sagging a little between the supports.
                for (int i = 0; i < 7; i++)
                {
                    float u = -1.71f + i * .57f;
                    float sag = .06f * (1 - (u / 2f) * (u / 2f));
                    float jitter = Hash01(t.x, t.z, i) - .5f;
                    float length = 3.86f + jitter * .14f;
                    var plank = Box("Tábua", c + run * u + across * (jitter * .08f) + Vector3.up * (-.01f - sag),
                        alongX ? new Vector3(.5f, .085f, length) : new Vector3(length, .085f, .5f),
                        plankTones[Hash(t.x + i, t.z - i) % 3], root);
                    plank.transform.rotation = Quaternion.Euler(0, jitter * 3f, 0);
                }
                foreach (float side in new[] { -1.35f, 1.35f })
                    Box("Longarina", c + across * side + Vector3.down * .1f,
                        alongX ? new Vector3(4.02f, .14f, .17f) : new Vector3(.17f, .14f, 4.02f), beam, root);

                foreach (var d in Board.Directions)
                {
                    var next = t.Key + d;
                    if (IsSwampDeck(next)) continue;
                    Vector3 outward = new Vector3(d.x, 0, d.y);
                    Vector3 perp = new Vector3(-d.y, 0, d.x);
                    bool land = board.Tiles.TryGetValue(next, out var n) && n.c != "m";
                    Vector3 edge = c + outward * 1.88f;
                    if (land)
                    {
                        // Exit onto dry land: a pair of short posts, sometimes a lantern post.
                        foreach (float s in new[] { -1.82f, 1.82f })
                        {
                            Vector3 p = edge + perp * s;
                            if (lights < 6 && s > 0 && Hash(t.x * 3 + d.x, t.z * 3 + d.y) % 3 == 0)
                            {
                                Model("bits/post_lantern", p, root, 2.1f, Facing(-outward), maxFootprint: 1.1f);
                                var flame = Primitive(PrimitiveType.Sphere, "Lume da lanterna", p + Vector3.up * 1.68f - outward * .02f + perp * .32f,
                                    new Vector3(.16f, .2f, .16f), Color.white, root);
                                flame.GetComponent<Renderer>().sharedMaterial = FlameMaterial();
                                Glow(p + Vector3.up * 1.7f, Ink("FFC46B"), 7f, 1.9f);
                                lights++;
                            }
                            else AddPost(p, .85f);
                        }
                        continue;
                    }
                    Vector3 p0 = edge - perp * 2f, p1 = edge + perp * 2f;
                    AddPost(p0, 1.12f); AddPost(p1, 1.12f);
                    // Two sagging rope rails per open side (visual only, no colliders).
                    foreach (float h in new[] { .98f, .56f })
                    {
                        const int segments = 4;
                        Vector3 prev = p0 + Vector3.up * h;
                        for (int s = 1; s <= segments; s++)
                        {
                            float f = s / (float)segments;
                            Vector3 point = Vector3.Lerp(p0, p1, f) + Vector3.up * (h - .2f * 4 * f * (1 - f));
                            RopeSegment(prev, point, .045f, rope, root);
                            prev = point;
                        }
                    }
                }
            }

            int index = 0;
            foreach (var pair in posts.OrderBy(p => p.Key.x).ThenBy(p => p.Key.y))
            {
                Vector3 p = pair.Value; float height = postHeights[pair.Key];
                float bottom = -.95f;
                Primitive(PrimitiveType.Cylinder, "Estaca", p + Vector3.up * ((height + bottom) * .5f),
                    new Vector3(.21f, (height - bottom) * .5f, .21f), postTone, root);
                Primitive(PrimitiveType.Sphere, "Musgo", p + Vector3.up * -.03f, new Vector3(.34f, .12f, .34f), moss, root);
                Primitive(PrimitiveType.Sphere, "Topo", p + Vector3.up * height, new Vector3(.23f, .1f, .23f), postTone * .9f, root);
                if (height > 1f)
                {
                    foreach (float h in new[] { .98f, .56f })
                        Primitive(PrimitiveType.Cylinder, "Amarração", p + Vector3.up * h, new Vector3(.27f, .045f, .27f), tie, root);
                    if (Hash(pair.Key.x, pair.Key.y) % 4 == 0)
                        Primitive(PrimitiveType.Sphere, "Musgo no poste", p + Vector3.up * (height - .12f), new Vector3(.27f, .14f, .27f), moss * 1.1f, root);
                    if (Hash(pair.Key.y, pair.Key.x) % 7 == 0)
                    {
                        // A small hanging lantern; the glow is emissive only, to keep the light count.
                        var lantern = Model("bits/lantern_hanging", p + Vector3.up * (height - .55f), root, .55f, index * 37 % 360, maxFootprint: .4f);
                        if (lantern)
                        {
                            var glow = Primitive(PrimitiveType.Sphere, "Brilho da lanterna", p + Vector3.up * (height - .4f), Vector3.one * .12f, Color.white, root);
                            glow.GetComponent<Renderer>().sharedMaterial = FlameMaterial();
                        }
                    }
                }
                index++;
            }
        }

        void RopeSegment(Vector3 a, Vector3 b, float thickness, Color color, Transform parent)
        {
            Vector3 mid = (a + b) * .5f, dir = b - a;
            var rope = Primitive(PrimitiveType.Cylinder, "Corda", mid, new Vector3(thickness, dir.magnitude * .5f, thickness), color, parent);
            rope.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            rope.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        bool NearItem(Vector3 p, float radius) => items.Any(x => (x.position - p).sqrMagnitude < radius * radius);

        void DressSwampBanks(Transform root)
        {
            string[] lilies = { "hex/waterlily_A", "hex/waterlily_B", "swamp/swamp_lily" };
            string[] banks = { "polytope/PT_River_Rock_Pile_02", "polytope/PT_Generic_Rock_01", "swamp/swamp_stump", "polytope/PT_Fruit_Tree_01_stump" };
            foreach (var t in book.cells)
            {
                Vector3 c = board.Center(t);
                int h = Hash(t.x, t.z);
                if (IsSwampWater(t))
                {
                    bool nextToDeck = Board.Directions.Any(d => IsSwampDeck(t.Key + d));
                    if (h % 4 == 1)
                        for (int k = 0, count = 1 + h / 7 % 3; k < count; k++)
                        {
                            Vector3 p = c + new Vector3(Hash01(t.x, t.z, k * 2) - .5f, 0, Hash01(t.x, t.z, k * 2 + 1) - .5f) * 3.2f;
                            if (NearItem(p, 1.6f)) continue;
                            int kind = (h + k) % 3;
                            Model(lilies[kind], p + Vector3.up * -.005f, root, kind == 2 ? .45f : k == 0 ? .1f : .07f, (h * 7 + k * 91) % 360, maxFootprint: k == 0 ? 1.1f : .8f);
                        }
                    if (!nextToDeck && h % 17 == 5 && !NearItem(c, 3))
                        Model("worlds/log_bridge", c + Vector3.down * .35f, root, .55f, h % 360, maxFootprint: 2.8f);
                    foreach (var d in Board.Directions)
                    {
                        if (board.Tiles.TryGetValue(t.Key + d, out var n) && (n.c == "m" || IsSwampDeck(n.Key))) continue;
                        if (Hash(t.x * 5 + d.x, t.z * 5 + d.y) % 3 != 0) continue;
                        Vector3 outward = new Vector3(d.x, 0, d.y), perp = new Vector3(-d.y, 0, d.x);
                        Vector3 p = c + outward * 1.55f + perp * ((Hash01(t.x, t.z, d.x + 3 * d.y) - .5f) * 2.4f);
                        if (NearItem(p, 1.6f)) continue;
                        Model("swamp/swamp_reeds", p, root, 1.05f + Hash01(t.z, t.x, 5) * .6f, h % 360, maxFootprint: 1.3f);
                        Model("polytope/PT_Grass_02", p + perp * .7f, root, .75f, (h * 3) % 360, maxFootprint: .8f);
                    }
                }
                else if (t.c == "." && !t.bridge && string.IsNullOrEmpty(t.up))
                {
                    foreach (var d in Board.Directions)
                    {
                        if (!board.Tiles.TryGetValue(t.Key + d, out var n) || !IsSwampWater(n)) continue;
                        int hh = Hash(t.x * 7 + d.x, t.z * 7 + d.y);
                        if (hh % 4 != 0) continue;
                        Vector3 outward = new Vector3(d.x, 0, d.y), perp = new Vector3(-d.y, 0, d.x);
                        Vector3 p = c + outward * 1.6f + perp * ((hh % 100) / 100f - .5f) * 2.2f;
                        if (NearItem(p, 1.8f)) continue;
                        string key = banks[hh / 5 % banks.Length];
                        Model(key, p, root, key.Contains("stump") ? .7f : .55f, hh % 360, maxFootprint: 1.4f);
                    }
                }
            }
        }

        void BuildSwampVfx()
        {
            var fx = new GameObject("VFX do pântano").transform;
            fx.SetParent(world, false);
            var water = book.cells.Where(IsSwampWater).OrderBy(t => Hash(t.x * 13, t.z * 29)).ToList();
            var used = new List<Vector3>();
            IEnumerable<Vector3> Spread(int count, float spacing)
            {
                int found = 0;
                foreach (var t in water)
                {
                    if (found >= count) yield break;
                    Vector3 c = board.Center(t);
                    if (used.Any(u => (u - c).sqrMagnitude < spacing * spacing)) continue;
                    used.Add(c); found++;
                    yield return c;
                }
            }

            foreach (var c in Spread(12, 9f))
            {
                var ps = PocketFx.Make("Bolhas", fx, c + Vector3.up * .01f, false);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.1f);
                main.startSpeed = 0;
                main.startSize = new ParticleSystem.MinMaxCurve(.07f, .17f);
                main.startColor = new Color(.82f, .95f, .78f, .85f);
                main.gravityModifier = -.03f;
                main.maxParticles = 12;
                var emission = ps.emission; emission.rateOverTime = 2.2f;
                var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 1.5f;
                shape.rotation = new Vector3(-90, 0, 0);
                var size = ps.sizeOverLifetime; size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .2f), new Keyframe(.8f, 1f), new Keyframe(1, 1.6f)));
                var color = ps.colorOverLifetime; color.enabled = true; color.color = PocketFx.Fade(Color.white, .9f, .15f, .85f);
                ps.Play();
            }

            used.Clear();
            foreach (var c in Spread(10, 11f))
            {
                var ps = PocketFx.Make("Lama brilhante", fx, c + Vector3.up * .03f, true);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
                main.startSpeed = 0;
                main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.3f);
                main.startColor = new Color(.48f, 1f, .38f, .32f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                main.maxParticles = 6;
                main.prewarm = true;
                var emission = ps.emission; emission.rateOverTime = .9f;
                var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(3, 0, 3);
                var color = ps.colorOverLifetime; color.enabled = true; color.color = PocketFx.Fade(Color.white, .9f, .35f, .65f);
                ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                ps.Play();
            }

            used.Clear();
            foreach (var c in Spread(14, 10f))
            {
                var ps = PocketFx.Make("Névoa rasteira", fx, c + Vector3.up * .45f, false);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.08f, .25f);
                main.startSize = new ParticleSystem.MinMaxCurve(3.4f, 6f);
                main.startColor = new Color(.58f, .72f, .6f, .2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                main.maxParticles = 12;
                main.prewarm = true;
                var emission = ps.emission; emission.rateOverTime = 1.1f;
                var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(5, .4f, 5);
                var color = ps.colorOverLifetime; color.enabled = true; color.color = PocketFx.Fade(Color.white, 1f, .3f, .7f);
                var rotation = ps.rotationOverLifetime; rotation.enabled = true; rotation.z = new ParticleSystem.MinMaxCurve(-.08f, .08f);
                ps.Play();
            }
        }

        // ---------- Crypt ----------
        void BuildCryptScenery(Transform root)
        {
            if (selectedBook != 0) return;
            BuildCryptPit(root);
            DressCrypt(root);
        }

        void BuildCryptPit(Transform root)
        {
            float minX = book.cells.Min(t => t.x) * Board.Cell - 60, maxX = book.cells.Max(t => t.x) * Board.Cell + 60;
            float minZ = book.cells.Min(t => t.z) * Board.Cell - 60, maxZ = book.cells.Max(t => t.z) * Board.Cell + 60;
            float y = book.cells.Min(t => t.low) * Board.Step - 3.1f;
            Vector3 middle = new Vector3((minX + maxX) * .5f, y, (minZ + maxZ) * .5f);
            float width = maxX - minX, depth = maxZ - minZ;
            var template = Resources.Load<Material>("Pocket/Surfaces/M_L01_cripta_acido_fosso");
            var pit = Primitive(PrimitiveType.Plane, "Fosso de ácido", middle, new Vector3(width / 10f, 1, depth / 10f), Ink("2E6B2A"), root);
            var renderer = pit.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (template)
            {
                var acid = new Material(template) { name = "Fosso de ácido" };
                acid.SetTextureScale("_BaseMap", new Vector2(width / 7f, depth / 7f));
                // A deep, dark abyss with a faint toxic glow: the raw texture reads as a lawn from above.
                if (acid.HasProperty("_BaseColor")) acid.SetColor("_BaseColor", new Color(.16f, .24f, .17f, 1));
                if (acid.HasProperty("_EmissionColor")) acid.SetColor("_EmissionColor", acid.GetColor("_EmissionColor") * .14f);
                if (acid.HasProperty("_Smoothness")) acid.SetFloat("_Smoothness", .2f);
                renderer.sharedMaterial = acid;
                materials["crypt_acid_pit"] = acid;
            }

            var fx = new GameObject("VFX do fosso").transform;
            fx.SetParent(world, false);
            var fog = PocketFx.Make("Névoa do fosso", fx, middle + Vector3.up * 1.1f, false);
            var main = fog.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.05f, .2f);
            main.startSize = new ParticleSystem.MinMaxCurve(7f, 12f);
            main.startColor = new Color(.07f, .11f, .08f, .55f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.maxParticles = 220;
            main.prewarm = true;
            var emission = fog.emission; emission.rateOverTime = 22;
            var shape = fog.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(width - 70, 1.2f, depth - 70);
            var color = fog.colorOverLifetime; color.enabled = true; color.color = PocketFx.Fade(Color.white, 1f, .25f, .7f);
            fog.Play();

            var motes = PocketFx.Make("Vapor do fosso", fx, middle + Vector3.up * .6f, true);
            main = motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.08f, .2f);
            main.startColor = new Color(.5f, .95f, .4f, .55f);
            main.maxParticles = 160;
            main.prewarm = true;
            emission = motes.emission; emission.rateOverTime = 32;
            shape = motes.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(width - 80, .4f, depth - 80);
            var velocity = motes.velocityOverLifetime; velocity.enabled = true;
            velocity.x = new ParticleSystem.MinMaxCurve(-.1f, .1f); velocity.y = new ParticleSystem.MinMaxCurve(.3f, .7f); velocity.z = new ParticleSystem.MinMaxCurve(-.1f, .1f);
            color = motes.colorOverLifetime; color.enabled = true; color.color = PocketFx.Fade(Color.white, 1f, .2f, .6f);
            motes.Play();
        }

        void DressCrypt(Transform root)
        {
            string[] bones = { "bits/bone_A", "bits/bone_B", "bits/bone_C", "bits/ribcage", "bits/skull_candle", "bits/candle_melted", "dungeon/candle_triple" };
            float[] sizes = { .22f, .22f, .25f, .42f, .55f, .38f, .55f };
            int lights = 0;
            var webMaterial = PocketFx.Mat(false, PocketFx.Web(), "web");
            webMaterial.SetColor("_BaseColor", new Color(.86f, .86f, .92f, .62f));
            foreach (var t in book.cells)
            {
                if (t.c != "." || !string.IsNullOrEmpty(t.up) || t.area < 0) continue;
                Vector3 c = board.Center(t);
                bool Wall(Vector2Int d) => !board.Connected(t.Key, t.Key + d) &&
                    (!board.Tiles.TryGetValue(t.Key + d, out var n) || n.area < 0 || n.area != t.area);
                foreach (var d in Board.Directions)
                {
                    if (d == Vector2Int.down || !Wall(d)) continue;
                    int h = Hash(t.x * 5 + d.x, t.z * 5 + d.y);
                    if (h % 5 != 0) continue;
                    Vector3 outward = new Vector3(d.x, 0, d.y), perp = new Vector3(-d.y, 0, d.x);
                    Vector3 spot = c + outward * 1.35f + perp * ((h % 100) / 100f - .5f) * 2f;
                    if (NearItem(spot, 1.9f)) continue;
                    bool candle = false;
                    for (int k = 0, count = 2 + h / 11 % 2; k < count; k++)
                    {
                        int pick = (h / 3 + k * 5) % bones.Length;
                        candle |= pick >= 4;
                        Vector3 p = spot + perp * ((k - .5f) * .7f) + outward * (Hash01(t.x, t.z, k) - .5f) * .5f;
                        Model(bones[pick], p, root, sizes[pick], (h + k * 77) % 360, maxFootprint: 1f);
                    }
                    if (candle && lights < 5 && h % 3 == 0)
                    {
                        Glow(spot + Vector3.up * .9f, Ink("FFB15E"), 5.5f, 2.2f);
                        lights++;
                    }
                }
                // Cobwebs in the upper corners of the far wall.
                if (Wall(Vector2Int.up))
                    foreach (var side in new[] { Vector2Int.left, Vector2Int.right })
                    {
                        if (!Wall(side) || Hash(t.x * 3 + side.x, t.z) % 2 != 0) continue;
                        Vector3 corner = c + new Vector3(side.x * 1.95f, 2.75f, 1.95f);
                        var web = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        web.name = "Teia";
                        Destroy(web.GetComponent<Collider>());
                        web.transform.SetParent(root, false);
                        web.transform.SetPositionAndRotation(corner, Quaternion.LookRotation(new Vector3(side.x, .35f, 1)) * Quaternion.Euler(0, 0, Hash(t.x, t.z) % 90));
                        web.transform.localScale = Vector3.one * 2.1f;
                        var renderer = web.GetComponent<Renderer>();
                        renderer.sharedMaterial = webMaterial;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
            }
        }

        /// <summary>v15 floor variant: grated half plus broken slabs on about 1 in 11 crypt tiles.</summary>
        bool CryptFloorVariant(Tile t, Vector3 center, Transform root, int pick)
        {
            if (pick % 11 != 4) return false;
            float yaw = (pick / 11 % 4) * 90;
            var turn = Quaternion.Euler(0, yaw, 0);
            Vector3 floor = center + Vector3.down * .045f;
            NativeModel("dungeon/floor_tile_grate", floor + turn * new Vector3(0, 0, 1), root, 1, yaw);
            NativeModel("dungeon/floor_tile_small_broken_A", floor + turn * new Vector3(-1, 0, -1), root, 1, yaw);
            NativeModel(pick % 2 == 0 ? "dungeon/floor_tile_small_broken_B" : "dungeon/floor_tile_small_decorated", floor + turn * new Vector3(1, 0, -1), root, 1, yaw + 90);
            return true;
        }

        void GoldenCoffinFx(Transform parent, Vector3 p)
        {
            var ps = PocketFx.Make("Brilho dourado", parent, p + Vector3.up * .6f, true, PocketFx.Spark());
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.1f, .35f);
            main.startSize = new ParticleSystem.MinMaxCurve(.12f, .3f);
            main.startColor = new Color(1f, .82f, .35f, 1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI);
            main.maxParticles = 30;
            main.gravityModifier = -.04f;
            var emission = ps.emission; emission.rateOverTime = 9;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(2.2f, .8f, 1.2f);
            var color = ps.colorOverLifetime; color.enabled = true; color.color = PocketFx.Fade(Color.white, 1f, .15f, .55f);
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .3f), new Keyframe(.3f, 1f), new Keyframe(1, 0f)));
            ps.Play();
            Glow(p + Vector3.up * 1.4f, Ink("FFD36B"), 6f, 3.2f);
        }
    }
}
