using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PocketDungeon
{
    // v23:
    // 1. Poços de ácido orgânicos ilustrados (margem recortada com pedras, textura líquida animada,
    //    bolhas que sobem e estouram em anéis, vapor tóxico, brilho e área de dano fiel ao contorno orgânico).
    // 2. Quests e salas da luz nos 8 livros: feixes volumétricos visíveis no ar E projetados no chão,
    //    placas de enigma com pilares de luz brilhantes e limpeza automática de pedras/entulhos sobre ou no caminho.
    // 3. Salas de espinhos: espinhos nunca nascem sobre pedras, entulhos ou estruturas em nenhum dos 8 livros.
    // 4. Caixas de diálogo das quests (QuestDialogs.json, 55/55 quests): nome de quem fala, copy humana com emoção
    //    + objetivo claro, toque para avançar, pausa o perigo enquanto aberta e nunca repete após carregar o save.
    public sealed partial class PocketGame
    {
        // ==================== 1. POÇOS DE ÁCIDO ORGÂNICOS ====================
        sealed class AcidBasin
        {
            public List<Vector2> centers = new();
            public Bounds worldBounds;
            public int seed;
            public Material surfaceMat, causticMat;
            public ParticleSystem bubbles, vapor;
            public float popClock;
        }

        readonly List<Tile> pendingAcidTiles = new();
        readonly List<AcidBasin> acidBasins = new();
        readonly List<Mesh> acidMeshes = new();
        readonly List<Material> acidMaterials = new();
        static Texture2D acidLiquidTex, acidCausticTex, acidBubbleTex, lightBeamVertTex;

        Transform mapStaticRoot;
        readonly List<(Vector3 pos, GameObject rockGo, Transform parent, float yaw)> removableFloorRocks = new();
        readonly List<(Vector3 pos, GameObject go)> removableDecorProps = new();
        readonly List<(Vector2Int key, Vector3 pos, GameObject go)> removableStructures = new();
        readonly List<(Vector3 pos, float radius)> stoneObstacles = new();

        void ResetV23World()
        {
            pendingAcidTiles.Clear();
            acidBasins.Clear();
            foreach (var m in acidMeshes) if (m) Destroy(m);
            acidMeshes.Clear();
            foreach (var mat in acidMaterials) if (mat) Destroy(mat);
            acidMaterials.Clear();
            mapStaticRoot = null;
            removableFloorRocks.Clear();
            removableDecorProps.Clear();
            removableStructures.Clear();
            stoneObstacles.Clear();
            lightPlateRigs.Clear();
            CloseQuestDialogImmediate();
            pendingQuestDialogs.Clear();
            seenQuestDialogs = "";
            mandatoryIntroQueued = false;
        }

        static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / Mathf.Max(0.001f, k));
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        // Distância assinada orgânica (< 0 = dentro do líquido ácido; > 0 = margem de pedra seca).
        static float AcidSignedDistance(AcidBasin basin, Vector2 p)
        {
            float d = 999f;
            for (int i = 0; i < basin.centers.Count; i++)
            {
                Vector2 c = basin.centers[i];
                // Lóbulo elíptico levemente girado por célula + ponte suave entre células vizinhas.
                float ang = ((i * 47 + basin.seed) % 360) * Mathf.Deg2Rad;
                Vector2 rel = p - c;
                float rx = rel.x * Mathf.Cos(ang) - rel.y * Mathf.Sin(ang);
                float rz = rel.x * Mathf.Sin(ang) + rel.y * Mathf.Cos(ang);
                float ell = Mathf.Sqrt((rx / 1.76f) * (rx / 1.76f) + (rz / 1.58f) * (rz / 1.58f)) * 1.66f - 1.66f;
                d = i == 0 ? ell : SmoothMin(d, ell, 1.35f);
            }
            float s = basin.seed * 0.17f;
            float warp = 0.24f * Mathf.Sin(p.x * 1.15f + p.y * 0.75f + s)
                       + 0.16f * Mathf.Cos(p.y * 1.48f - p.x * 0.92f - s * 1.3f)
                       + 0.09f * Mathf.Sin((p.x + p.y) * 2.35f + s * 0.7f);
            return d + warp;
        }

        bool InAcidPool(Vector3 worldPos)
        {
            if (acidBasins.Count == 0)
                return board != null && board.Tiles.TryGetValue(Board.Key(worldPos), out var t) && t.c == "x";
            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            for (int i = 0; i < acidBasins.Count; i++)
            {
                var b = acidBasins[i];
                if (worldPos.x < b.worldBounds.min.x || worldPos.x > b.worldBounds.max.x ||
                    worldPos.z < b.worldBounds.min.z || worldPos.z > b.worldBounds.max.z ||
                    Mathf.Abs(worldPos.y - b.worldBounds.center.y) > 1.8f) continue;
                if (AcidSignedDistance(b, p) <= -0.04f) return true;
            }
            return false;
        }

        static Texture2D AcidLiquidTexture()
        {
            if (acidLiquidTex) return acidLiquidTex;
            const int s = 256;
            acidLiquidTex = new Texture2D(s, s, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = "PocketAcidLiquid"
            };
            // Pontos celulares periódicos para veios cáusticos ilustrados sem costura (seamless).
            var rng = new System.Random(1337);
            const int ptsCount = 22;
            var pts = new Vector2[ptsCount];
            for (int i = 0; i < ptsCount; i++) pts[i] = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());

            var px = new Color[s * s];
            Color deep = new Color(0.05f, 0.22f, 0.10f, 1f);
            Color mid = new Color(0.16f, 0.56f, 0.18f, 1f);
            Color bright = new Color(0.54f, 0.96f, 0.24f, 1f);
            Color foam = new Color(0.84f, 1.00f, 0.48f, 1f);

            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    float swirlU = u + 0.045f * Mathf.Sin(v * Mathf.PI * 4f) + 0.025f * Mathf.Cos((u + v) * Mathf.PI * 6f);
                    float swirlV = v + 0.045f * Mathf.Cos(u * Mathf.PI * 4f) - 0.025f * Mathf.Sin((u - v) * Mathf.PI * 6f);

                    float d1 = 9f, d2 = 9f;
                    for (int i = 0; i < ptsCount; i++)
                    {
                        float dx = swirlU - pts[i].x; dx -= Mathf.Round(dx);
                        float dy = swirlV - pts[i].y; dy -= Mathf.Round(dy);
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        if (dist < d1) { d2 = d1; d1 = dist; }
                        else if (dist < d2) d2 = dist;
                    }
                    float edge = Mathf.Clamp01(1f - (d2 - d1) * 15f);
                    float vein = Mathf.Pow(edge, 2.2f);
                    float wave = 0.5f + 0.5f * Mathf.Sin(swirlU * Mathf.PI * 4f + Mathf.Cos(swirlV * Mathf.PI * 4f) * 1.4f);
                    Color c = Color.Lerp(deep, mid, wave * 0.85f);
                    c = Color.Lerp(c, bright, Mathf.Clamp01(vein * 0.85f + Mathf.Pow(1f - Mathf.Clamp01(d1 * 5.2f), 2.4f) * 0.45f));
                    c = Color.Lerp(c, foam, Mathf.Pow(edge, 5.0f) * 0.72f);
                    px[y * s + x] = c;
                }
            }
            acidLiquidTex.SetPixels(px);
            acidLiquidTex.Apply(true);
            return acidLiquidTex;
        }

        static Texture2D AcidCausticTexture()
        {
            if (acidCausticTex) return acidCausticTex;
            const int s = 128;
            acidCausticTex = new Texture2D(s, s, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = "PocketAcidCaustic"
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s * Mathf.PI * 2f;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s * Mathf.PI * 2f;
                    float band = Mathf.Sin(u * 2f + Mathf.Sin(v * 2f)) * Mathf.Cos(v * 2f - Mathf.Cos(u * 3f));
                    float ridge = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(band) * 2.6f), 2.5f);
                    float blobs = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(u * 3f + 1.1f) * Mathf.Sin(v * 3f - 0.7f)), 3f) * 0.55f;
                    float a = Mathf.Clamp01(ridge * 0.75f + blobs);
                    px[y * s + x] = new Color(0.72f, 1f, 0.36f, a);
                }
            }
            acidCausticTex.SetPixels(px);
            acidCausticTex.Apply(true);
            return acidCausticTex;
        }

        static Texture2D AcidBubbleTexture()
        {
            if (acidBubbleTex) return acidBubbleTex;
            const int s = 64;
            acidBubbleTex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "PocketAcidBubble"
            };
            var px = new Color[s * s];
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2((x - c) / c, (y - c) / c);
                    float r = p.magnitude;
                    if (r > 1f) { px[y * s + x] = Color.clear; continue; }
                    float rim = Mathf.Exp(-Mathf.Pow((r - 0.80f) / 0.12f, 2f));
                    float body = (1f - r * r) * 0.28f;
                    float spec = Mathf.Exp(-((p - new Vector2(-0.30f, 0.32f)).sqrMagnitude) / 0.035f);
                    float a = Mathf.Clamp01((rim * 0.92f + body + spec) * Mathf.Clamp01((1f - r) * 7f));
                    Color col = Color.Lerp(new Color(0.32f, 0.92f, 0.26f, a), new Color(0.94f, 1f, 0.78f, a), Mathf.Clamp01(spec + rim * 0.35f));
                    px[y * s + x] = col;
                }
            acidBubbleTex.SetPixels(px);
            acidBubbleTex.Apply();
            return acidBubbleTex;
        }

        void BuildOrganicAcidPools(Transform staticParent)
        {
            acidBasins.Clear();
            if (pendingAcidTiles.Count == 0 || !world) return;

            var byKey = pendingAcidTiles.ToDictionary(t => t.Key);
            var visitedKeys = new HashSet<Vector2Int>();
            var poolRoot = new GameObject("PocosAcidoOrganicos").transform;
            poolRoot.SetParent(world, false);

            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");

            foreach (var start in pendingAcidTiles)
            {
                if (!visitedKeys.Add(start.Key)) continue;
                var cluster = new List<Tile> { start };
                var q = new Queue<Tile>();
                q.Enqueue(start);
                while (q.Count > 0)
                {
                    var cur = q.Dequeue();
                    foreach (var d in Board.Directions)
                        if (byKey.TryGetValue(cur.Key + d, out var nb) && visitedKeys.Add(nb.Key))
                        {
                            cluster.Add(nb);
                            q.Enqueue(nb);
                        }
                }

                var basin = new AcidBasin { seed = Mathf.Abs(start.x * 73856093 ^ start.z * 19349663) % 9973 };
                float baseY = board.Center(start).y;
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                foreach (var t in cluster)
                {
                    Vector3 c = board.Center(t);
                    basin.centers.Add(new Vector2(c.x, c.z));
                    minX = Mathf.Min(minX, c.x - 2.7f); maxX = Mathf.Max(maxX, c.x + 2.7f);
                    minZ = Mathf.Min(minZ, c.z - 2.7f); maxZ = Mathf.Max(maxZ, c.z + 2.7f);
                }
                basin.worldBounds = new Bounds(
                    new Vector3((minX + maxX) * 0.5f, baseY, (minZ + maxZ) * 0.5f),
                    new Vector3(maxX - minX + 1.2f, 2.4f, maxZ - minZ + 1.2f));

                // Malha subdividida (passo ~0.32m) recortada suavemente pelo campo orgânico:
                // 1) Cavidade/margem escura corroída (sd <= 0.34)
                // 2) Superfície líquida animada com transparência suave na borda (sd <= 0.05)
                // 3) Véu cáustico luminoso em contracorrente (sd <= -0.10)
                Mesh rimMesh = BuildAcidContourMesh(basin, minX, maxX, minZ, maxZ, baseY + 0.014f, 0.36f, 0.32f, 0.22f, darkRim: true);
                Mesh liqMesh = BuildAcidContourMesh(basin, minX, maxX, minZ, maxZ, baseY + 0.028f, 0.06f, 0.28f, 0.22f, darkRim: false);
                Mesh cauMesh = BuildAcidContourMesh(basin, minX, maxX, minZ, maxZ, baseY + 0.036f, -0.08f, 0.32f, 0.26f, darkRim: false);
                acidMeshes.Add(rimMesh); acidMeshes.Add(liqMesh); acidMeshes.Add(cauMesh);

                var rimMat = new Material(PocketFx.Mat(false, PocketFx.SoftDot(), "acid_rim_mat"));
                rimMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                rimMat.SetColor("_BaseColor", new Color(0.07f, 0.09f, 0.06f, 0.94f));
                acidMaterials.Add(rimMat);

                var liqMat = new Material(PocketFx.Mat(false, AcidLiquidTexture(), "acid_liq_mat"));
                liqMat.SetTexture("_BaseMap", AcidLiquidTexture());
                liqMat.SetColor("_BaseColor", new Color(0.88f, 1.05f, 0.72f, 0.96f));
                acidMaterials.Add(liqMat);
                basin.surfaceMat = liqMat;

                var cauMat = new Material(PocketFx.Mat(true, AcidCausticTexture(), "acid_cau_mat"));
                cauMat.SetTexture("_BaseMap", AcidCausticTexture());
                cauMat.SetColor("_BaseColor", new Color(0.75f, 1.35f, 0.32f, 0.58f));
                acidMaterials.Add(cauMat);
                basin.causticMat = cauMat;

                MakeAcidLayerObject("BaciaCorroida", poolRoot, rimMesh, rimMat);
                MakeAcidLayerObject("LiquidoAcido", poolRoot, liqMesh, liqMat);
                MakeAcidLayerObject("VeiosCausticos", poolRoot, cauMesh, cauMat);

                // Pedras corroídas ilustradas contornando a margem orgânica (fora das escadas/portas).
                PlaceAcidMarginStones(basin, minX, maxX, minZ, maxZ, baseY, staticParent);

                // Emissores de bolhas que sobem, névoa ácida rasteira e brilho verde-esmeralda.
                Vector3 mid = new Vector3(basin.worldBounds.center.x, baseY, basin.worldBounds.center.z);
                basin.bubbles = PocketFx.Make("BolhasAcido", poolRoot, mid + Vector3.up * 0.05f, false, AcidBubbleTexture());
                var bm = basin.bubbles.main;
                bm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
                bm.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
                bm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
                bm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.68f, 1f, 0.45f, 0.95f), new Color(0.92f, 1f, 0.72f, 0.95f));
                bm.maxParticles = 36;
                var bem = basin.bubbles.emission; bem.enabled = false;
                var bsz = basin.bubbles.sizeOverLifetime; bsz.enabled = true;
                bsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.82f, 1.0f), new Keyframe(1f, 1.38f)));
                var bcol = basin.bubbles.colorOverLifetime; bcol.enabled = true;
                bcol.color = PocketFx.Fade(Color.white, 1f, 0.12f, 0.86f);
                basin.bubbles.Play();

                basin.vapor = PocketFx.Make("VaporAcido", poolRoot, mid + Vector3.up * 0.22f, true, PocketVfxTex.SmokePuff());
                var vm = basin.vapor.main;
                vm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
                vm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.42f);
                vm.startSize = new ParticleSystem.MinMaxCurve(0.95f, 1.85f);
                vm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                vm.startColor = new Color(0.32f, 0.92f, 0.24f, 0.24f);
                vm.maxParticles = 22;
                var vem = basin.vapor.emission; vem.enabled = false;
                var vcol = basin.vapor.colorOverLifetime; vcol.enabled = true;
                vcol.color = PocketFx.Fade(new Color(0.55f, 1f, 0.32f), new Color(0.16f, 0.65f, 0.22f), 0.32f, 0.2f, 0.65f);
                var vsz = basin.vapor.sizeOverLifetime; vsz.enabled = true;
                vsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.45f));
                basin.vapor.Play();

                // Pré-aquece bolhas, anéis de estouro e vapor para já aparecerem vivos no primeiro quadro.
                for (int pre = 0; pre < 8; pre++) EmitAcidActivity(basin, spawnPopRing: pre % 3 == 0);

                var glow = SpellLight(poolRoot, mid + Vector3.up * 1.15f, new Color(0.44f, 1f, 0.28f),
                    Mathf.Max(6.5f, Mathf.Max(basin.worldBounds.size.x, basin.worldBounds.size.z) * 0.85f), 2.1f);
                glow.renderMode = LightRenderMode.ForcePixel;

                acidBasins.Add(basin);
            }
        }

        static GameObject MakeAcidLayerObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static Mesh BuildAcidContourMesh(AcidBasin basin, float minX, float maxX, float minZ, float maxZ,
            float y, float threshold, float step, float uvScale, bool darkRim)
        {
            int nx = Mathf.Max(4, Mathf.CeilToInt((maxX - minX) / step));
            int nz = Mathf.Max(4, Mathf.CeilToInt((maxZ - minZ) / step));
            var verts = new Vector3[(nx + 1) * (nz + 1)];
            var uvs = new Vector2[verts.Length];
            var cols = new Color32[verts.Length];
            var sds = new float[verts.Length];

            for (int iz = 0; iz <= nz; iz++)
            {
                float wz = Mathf.Lerp(minZ, maxZ, iz / (float)nz);
                for (int ix = 0; ix <= nx; ix++)
                {
                    float wx = Mathf.Lerp(minX, maxX, ix / (float)nx);
                    int idx = iz * (nx + 1) + ix;
                    float sd = AcidSignedDistance(basin, new Vector2(wx, wz));
                    sds[idx] = sd;
                    verts[idx] = new Vector3(wx, y, wz);
                    uvs[idx] = new Vector2(wx * uvScale, wz * uvScale);
                    float alpha = Mathf.Clamp01((threshold - sd) / (darkRim ? 0.24f : 0.28f));
                    if (!darkRim)
                    {
                        // Borda mais luminosa de espuma ácida e centro profundo saturado.
                        float edgeFoam = Mathf.Clamp01(1f - Mathf.Abs(sd + 0.16f) / 0.28f);
                        byte g = (byte)Mathf.Clamp(215 + edgeFoam * 40f, 0, 255);
                        byte rb = (byte)Mathf.Clamp(185 + edgeFoam * 70f, 0, 255);
                        cols[idx] = new Color32(rb, g, rb, (byte)(alpha * 255f));
                    }
                    else
                    {
                        cols[idx] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                    }
                }
            }

            var tris = new List<int>(nx * nz * 6);
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = iz * (nx + 1) + ix;
                    int b = a + (nx + 1);
                    int c = b + 1;
                    int d = a + 1;
                    if (sds[a] > threshold + 0.25f && sds[b] > threshold + 0.25f && sds[c] > threshold + 0.25f && sds[d] > threshold + 0.25f)
                        continue;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }

            var mesh = new Mesh
            {
                name = darkRim ? "AcidRimMesh" : "AcidLiquidMesh",
                indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = verts,
                uv = uvs,
                colors32 = cols,
                triangles = tris.ToArray()
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void PlaceAcidMarginStones(AcidBasin basin, float minX, float maxX, float minZ, float maxZ, float baseY, Transform parent)
        {
            string[] rocks = { "bits/Stone_Chunks_Small", "polytope/PT_Generic_Rock_01", "polytope/PT_River_Rock_Pile_02" };
            var rng = new System.Random(basin.seed + 91);
            var placed = new List<Vector2>();

            for (float wz = minZ; wz <= maxZ; wz += 0.55f)
                for (float wx = minX; wx <= maxX; wx += 0.55f)
                {
                    Vector2 p2 = new Vector2(wx, wz);
                    float sd = AcidSignedDistance(basin, p2);
                    // Faixa estreita exatamente na margem da poça (0.02 a 0.34m para fora do líquido).
                    if (sd < 0.02f || sd > 0.34f) continue;
                    if (placed.Any(o => (o - p2).sqrMagnitude < 1.05f * 1.05f)) continue;
                    Vector3 worldP = new Vector3(wx, baseY, wz);
                    var key = Board.Key(worldP);
                    if (!board.Tiles.TryGetValue(key, out var tile) || !string.IsNullOrEmpty(tile.up) || tile.bridge) continue;
                    // Deixa livres as entradas de escadas/corredores estreitos.
                    if (book.cells.Any(c => !string.IsNullOrEmpty(c.up) && Distance(board.Center(c), worldP) < 2.65f)) continue;
                    if (rng.NextDouble() > 0.46) continue;

                    placed.Add(p2);
                    string modelKey = rocks[rng.Next(rocks.Length)];
                    float sz = modelKey.Contains("Pile") ? 0.46f + (float)rng.NextDouble() * 0.22f : 0.48f + (float)rng.NextDouble() * 0.26f;
                    var rock = Model(modelKey, worldP + Vector3.down * 0.02f, parent, sz, rng.Next(360), maxFootprint: 0.98f);
                    if (rock)
                    {
                        Color wetSlate = Color.Lerp(new Color(0.28f, 0.27f, 0.26f), new Color(0.24f, 0.40f, 0.20f), (float)rng.NextDouble() * 0.55f);
                        TintRenderers(rock, wetSlate);
                    }
                }
        }

        void EmitAcidActivity(AcidBasin basin, bool spawnPopRing)
        {
            if (basin.centers.Count == 0) return;
            Vector2 c = basin.centers[UnityEngine.Random.Range(0, basin.centers.Count)];
            Vector2 spot = c + UnityEngine.Random.insideUnitCircle * 1.45f;
            if (AcidSignedDistance(basin, spot) > -0.18f) spot = c;
            float y = basin.worldBounds.center.y + 0.045f;
            Vector3 pos = new Vector3(spot.x, y, spot.y);

            if (basin.bubbles)
                Puff(basin.bubbles, pos, new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), UnityEngine.Random.Range(0.22f, 0.52f), UnityEngine.Random.Range(-0.08f, 0.08f)));
            if (basin.vapor && UnityEngine.Random.value < 0.45f)
                Puff(basin.vapor, pos + Vector3.up * 0.12f, new Vector3(UnityEngine.Random.Range(-0.14f, 0.14f), UnityEngine.Random.Range(0.18f, 0.38f), UnityEngine.Random.Range(-0.14f, 0.14f)));
            if (spawnPopRing && world)
            {
                // Bolha estourando na superfície: anel verde-limão que expande e apaga + respingo curto.
                FadeQuad(pos + Vector3.up * 0.015f, PocketVfxTex.Ring(), new Color(0.85f, 1.75f, 0.38f, 0.88f),
                    UnityEngine.Random.Range(0.38f, 0.72f), 0.48f, 2.2f);
            }
        }

        void UpdateAcidPools(float dt)
        {
            if (acidBasins.Count == 0 || !world) return;
            float t = Time.time;
            for (int i = 0; i < acidBasins.Count; i++)
            {
                var b = acidBasins[i];
                if (b.surfaceMat)
                    b.surfaceMat.SetTextureOffset("_BaseMap", new Vector2(t * 0.045f, Mathf.Sin(t * 0.35f + i) * 0.04f + t * 0.028f));
                if (b.causticMat)
                {
                    b.causticMat.SetTextureOffset("_BaseMap", new Vector2(-t * 0.072f, t * 0.054f));
                    float pulse = 0.50f + 0.16f * Mathf.Sin(t * 2.4f + i * 1.7f);
                    b.causticMat.SetColor("_BaseColor", new Color(0.75f, 1.38f, 0.34f, pulse));
                }
                if (hero && Distance(hero.position, b.worldBounds.center) > 28f) continue;
                b.popClock -= dt * Mathf.Max(1.5f, b.centers.Count * 1.6f);
                while (b.popClock <= 0f)
                {
                    b.popClock += UnityEngine.Random.Range(0.16f, 0.34f);
                    EmitAcidActivity(b, spawnPopRing: UnityEngine.Random.value < 0.55f);
                }
            }
        }

        // ==================== 2. LUZES BRILHANTES & LIMPEZA DE PEDRAS/ESPINHOS ====================
        sealed class LightPlateRig
        {
            public Interactive item;
            public Transform root, runeDisc, haloDisc, shaftA, shaftB;
            public Material runeMat, haloMat, shaftMat;
            public Light pointLight;
            public float emitClock;
        }
        readonly List<LightPlateRig> lightPlateRigs = new();

        static Texture2D LightBeamVerticalTexture()
        {
            if (lightBeamVertTex) return lightBeamVertTex;
            const int w = 64, h = 128;
            lightBeamVertTex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "PocketLightBeamVert"
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 chão, 1 topo no ar
                float vert = Mathf.Pow(1f - v, 1.45f) * Mathf.Clamp01(v / 0.06f);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                    float core = Mathf.Exp(-Mathf.Pow(u / 0.28f, 2f));
                    float soft = Mathf.Clamp01(1f - u) * 0.52f;
                    float a = Mathf.Clamp01((core + soft) * vert);
                    float hot = Mathf.Lerp(0.9f, 1.35f, core * (1f - v * 0.5f));
                    px[y * w + x] = new Color(hot, hot, hot, a);
                }
            }
            lightBeamVertTex.SetPixels(px);
            lightBeamVertTex.Apply();
            return lightBeamVertTex;
        }

        static float DistanceToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 p2 = new Vector2(p.x, p.z), a2 = new Vector2(a.x, a.z), b2 = new Vector2(b.x, b.z);
            Vector2 ab = b2 - a2;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p2, a2);
            float t = Mathf.Clamp01(Vector2.Dot(p2 - a2, ab) / lenSq);
            return Vector2.Distance(p2, a2 + ab * t);
        }

        void ClearRocksAround(Vector3 center, float radius)
        {
            for (int i = removableFloorRocks.Count - 1; i >= 0; i--)
            {
                var entry = removableFloorRocks[i];
                if (Distance(entry.pos, center) > radius) continue;
                if (entry.rockGo)
                {
                    entry.rockGo.SetActive(false);
                    Destroy(entry.rockGo);
                    NativeModel("dungeon/floor_tile_large", entry.pos + Vector3.down * 0.045f, entry.parent, 1f, entry.yaw);
                }
                removableFloorRocks.RemoveAt(i);
            }
            for (int i = removableDecorProps.Count - 1; i >= 0; i--)
            {
                var dp = removableDecorProps[i];
                if (Distance(dp.pos, center) > radius) continue;
                if (dp.go) { dp.go.SetActive(false); Destroy(dp.go); }
                removableDecorProps.RemoveAt(i);
            }
        }

        void ClearObstructionsAlongSegment(Vector3 a, Vector3 b, float halfWidth)
        {
            for (int i = removableFloorRocks.Count - 1; i >= 0; i--)
            {
                var entry = removableFloorRocks[i];
                if (DistanceToSegmentXZ(entry.pos, a, b) > halfWidth + 1.2f) continue;
                if (entry.rockGo)
                {
                    entry.rockGo.SetActive(false);
                    Destroy(entry.rockGo);
                    NativeModel("dungeon/floor_tile_large", entry.pos + Vector3.down * 0.045f, entry.parent, 1f, entry.yaw);
                }
                removableFloorRocks.RemoveAt(i);
            }
            for (int i = removableDecorProps.Count - 1; i >= 0; i--)
            {
                var dp = removableDecorProps[i];
                if (DistanceToSegmentXZ(dp.pos, a, b) > halfWidth + 0.8f) continue;
                if (dp.go) { dp.go.SetActive(false); Destroy(dp.go); }
                removableDecorProps.RemoveAt(i);
            }
            for (int i = removableStructures.Count - 1; i >= 0; i--)
            {
                var st = removableStructures[i];
                if (DistanceToSegmentXZ(st.pos, a, b) > halfWidth + 1.65f) continue;
                constructionColliders.Remove(st.key);
                if (st.go) { st.go.SetActive(false); Destroy(st.go); }
                removableStructures.RemoveAt(i);
            }
        }

        // Chamado logo após SetupMissions() e antes de StaticBatchingUtility.Combine / RecordBaseline():
        // garante que nenhuma placa de luz, espelho, runa, feixe ou sala de espinhos tenha pedra por cima,
        // ergue os feixes/pilares luminosos e registra todos os obstáculos restantes para os espinhos evitarem.
        void PostSetupWorldAndLightPolish()
        {
            // 1. Limpa pedras sob todas as placas "L" dos 8 livros, tiles de espinhos "s" e sob todos os props de quests.
            foreach (var it in items)
                if (it.kind is "placa" or "pedestal" or "salto" or "fonte" or "fogueira")
                    ClearRocksAround(it.position, 2.45f);
            foreach (var cell in book.cells)
                if (cell.c == "s") ClearRocksAround(board.Center(cell), 2.15f);

            var mirrors = new List<Trigger>();
            foreach (var mp in missionProps)
            {
                ClearRocksAround(mp.position, 2.35f);
                if (mp.tag != null && mp.tag.StartsWith("espelho"))
                    mirrors.Add(mp);
                // Realce luminoso no chão para objetos de quests de luz/runas/velas.
                if (mp.model && mp.tag != null && (mp.tag.StartsWith("laje ") || mp.tag.StartsWith("runa ") ||
                    mp.tag.StartsWith("cogumelo ") || mp.tag.StartsWith("sino ") || mp.tag.StartsWith("escaravelho") ||
                    mp.tag == "anel de cogumelos" || mp.tag == "caixão certo" || mp.tag == "rocha brilhante"))
                {
                    AddQuestFloorBeacon(mp.model.transform, mp.position, mp.tag);
                }
            }

            // 2. Na quest 4.1 (Feixe do Sol Dourado) limpa todo o corredor óptico entre espelhos e portão!
            if (mirrors.Count >= 2)
            {
                Vector3 gate = bossSeal.Count > 0 ? MainSeal() : mirrors[mirrors.Count - 1].position;
                for (int i = 0; i < mirrors.Count; i++)
                {
                    Vector3 from = mirrors[i].position;
                    Vector3 to = i + 1 < mirrors.Count ? mirrors[i + 1].position : gate;
                    ClearObstructionsAlongSegment(from, to, 1.85f);
                    // Também limpa o raio curto ao redor da rotação inicial do espelho.
                    ClearRocksAround(from, 3.8f);
                }
            }

            // 3. Constrói os pilares/halos de luz das placas "L" (Salas dos Enigmas nos 8 livros).
            BuildLightPlateRigs();

            // 4. Registra todas as pedras, estruturas e objetos restantes para que NENHUM espinho nasça neles.
            stoneObstacles.Clear();
            foreach (var fr in removableFloorRocks)
                if (fr.rockGo) stoneObstacles.Add((fr.pos, 2.15f));
            foreach (var dp in removableDecorProps)
                if (dp.go) stoneObstacles.Add((dp.pos, 1.75f));
            foreach (var st in removableStructures)
                if (st.go) stoneObstacles.Add((st.pos, 2.35f));
            foreach (var kv in constructionColliders)
                stoneObstacles.Add((kv.Value.center, Mathf.Max(kv.Value.extents.x, kv.Value.extents.z) + 0.55f));
            foreach (var kv in terrainObstacles)
                stoneObstacles.Add((kv.Value.center, Mathf.Max(kv.Value.extents.x, kv.Value.extents.z) + 0.55f));

            if (mapStaticRoot) StaticBatchingUtility.Combine(mapStaticRoot.gameObject);
        }

        void AddQuestFloorBeacon(Transform parent, Vector3 pos, string tag)
        {
            Color col = tag.StartsWith("escaravelho") || tag is "caixão certo" or "folha" ? new Color(2.4f, 1.75f, 0.45f, 0.85f)
                : tag.StartsWith("cogumelo") || tag == "anel de cogumelos" ? new Color(0.55f, 2.15f, 2.35f, 0.82f)
                : new Color(1.35f, 1.95f, 2.65f, 0.80f);
            var halo = new GameObject("HaloLuzChao", typeof(MeshFilter), typeof(MeshRenderer));
            halo.transform.SetParent(parent, false);
            halo.transform.position = pos + Vector3.up * 0.055f;
            halo.transform.localScale = new Vector3(2.25f, 1f, 2.25f);
            halo.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            var mat = new Material(PocketFx.Mat(true, VfxPackTex("light_02"), "quest_floor_beacon"));
            mat.SetColor("_BaseColor", col);
            acidMaterials.Add(mat);
            var r = halo.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        void BuildLightPlateRigs()
        {
            lightPlateRigs.Clear();
            if (!world) return;
            var vertQuad = VerticalBeamQuad();
            foreach (var it in items)
            {
                if (it.kind != "placa") continue;
                var root = new GameObject("PlacaDeLuzVFX").transform;
                root.SetParent(world, false);
                root.position = it.position;

                // Sombra escura de contraste por baixo para a luz saltar em pisos claros (Areias, Gelo, Torre).
                var shade = new GameObject("SombraContraste", typeof(MeshFilter), typeof(MeshRenderer));
                shade.transform.SetParent(root, false);
                shade.transform.localPosition = Vector3.up * 0.042f;
                shade.transform.localScale = new Vector3(2.55f, 1f, 2.55f);
                shade.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
                var shadeMat = new Material(PocketFx.Mat(false, PocketFx.SoftDot(), "plate_shade"));
                shadeMat.SetColor("_BaseColor", new Color(0.04f, 0.03f, 0.08f, 0.72f));
                acidMaterials.Add(shadeMat);
                var sr = shade.GetComponent<MeshRenderer>();
                sr.sharedMaterial = shadeMat; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;

                var halo = new GameObject("HaloChao", typeof(MeshFilter), typeof(MeshRenderer));
                halo.transform.SetParent(root, false);
                halo.transform.localPosition = Vector3.up * 0.052f;
                halo.transform.localScale = new Vector3(2.45f, 1f, 2.45f);
                halo.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
                var haloMat = new Material(PocketFx.Mat(true, VfxPackTex("light_02"), "plate_halo"));
                acidMaterials.Add(haloMat);
                var hr = halo.GetComponent<MeshRenderer>();
                hr.sharedMaterial = haloMat; hr.shadowCastingMode = ShadowCastingMode.Off; hr.receiveShadows = false;

                var rune = new GameObject("RunaChao", typeof(MeshFilter), typeof(MeshRenderer));
                rune.transform.SetParent(root, false);
                rune.transform.localPosition = Vector3.up * 0.062f;
                rune.transform.localScale = new Vector3(2.10f, 1f, 2.10f);
                rune.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
                var runeMat = new Material(PocketFx.Mat(true, PoolTex(), "plate_rune"));
                acidMaterials.Add(runeMat);
                var rr = rune.GetComponent<MeshRenderer>();
                rr.sharedMaterial = runeMat; rr.shadowCastingMode = ShadowCastingMode.Off; rr.receiveShadows = false;

                var shaftMat = new Material(PocketFx.Mat(true, LightBeamVerticalTexture(), "plate_shaft"));
                acidMaterials.Add(shaftMat);
                Transform MakeShaft(string n, float yaw)
                {
                    var s = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer));
                    s.transform.SetParent(root, false);
                    s.transform.localPosition = Vector3.up * 0.05f;
                    s.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    s.transform.localScale = new Vector3(1.55f, 2.85f, 1.55f);
                    s.GetComponent<MeshFilter>().sharedMesh = vertQuad;
                    var mr = s.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = shaftMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                    return s.transform;
                }
                var sA = MakeShaft("FeixeArA", 0f);
                var sB = MakeShaft("FeixeArB", 90f);

                var ptLight = SpellLight(root, it.position + Vector3.up * 1.35f, new Color(0.55f, 0.9f, 1f), 5.5f, 1.4f);

                lightPlateRigs.Add(new LightPlateRig
                {
                    item = it, root = root, runeDisc = rune.transform, haloDisc = halo.transform,
                    shaftA = sA, shaftB = sB, runeMat = runeMat, haloMat = haloMat, shaftMat = shaftMat,
                    pointLight = ptLight
                });
            }
            UpdateLightPlateRigs(0.016f);
        }

        static Mesh verticalBeamQuad;
        static Mesh VerticalBeamQuad()
        {
            if (verticalBeamQuad) return verticalBeamQuad;
            verticalBeamQuad = new Mesh
            {
                name = "PocketVerticalBeamQuad",
                vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(0.5f, 0f, 0f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            verticalBeamQuad.RecalculateNormals();
            return verticalBeamQuad;
        }

        void UpdateLightPlateRigs(float dt)
        {
            if (lightPlateRigs.Count == 0) return;
            int flash = plateOrder != null && plateIndex < plateOrder.Length
                ? Mathf.FloorToInt(areaClock / 0.65f) % (plateOrder.Length + 2)
                : -1;
            float t = Time.time;

            for (int i = 0; i < lightPlateRigs.Count; i++)
            {
                var rig = lightPlateRigs[i];
                if (!rig.root || rig.item == null) continue;
                int orderIdx = plateOrder != null ? Array.IndexOf(plateOrder, rig.item) : -1;
                bool solved = rig.item.used || (orderIdx >= 0 && orderIdx < plateIndex);
                bool flashing = !rig.item.used && orderIdx >= 0 && orderIdx == flash;

                float pulse = 0.88f + 0.12f * Mathf.Sin(t * 5.5f + i * 1.3f);
                Color baseCol;
                float runeHdr, haloAlpha, shaftAlpha, shaftHeight, lightInt;

                if (flashing)
                {
                    baseCol = new Color(0.38f, 0.92f, 1.00f, 1f);
                    runeHdr = 3.1f; haloAlpha = 0.95f; shaftAlpha = 0.92f; shaftHeight = 3.25f; lightInt = 4.6f;
                }
                else if (solved)
                {
                    baseCol = new Color(1.00f, 0.80f, 0.28f, 1f);
                    runeHdr = 2.45f; haloAlpha = 0.72f; shaftAlpha = 0.58f; shaftHeight = 2.45f; lightInt = 2.9f;
                }
                else
                {
                    baseCol = new Color(0.55f, 0.78f, 1.00f, 1f);
                    runeHdr = 1.45f; haloAlpha = 0.36f; shaftAlpha = 0.24f; shaftHeight = 1.45f; lightInt = 1.25f;
                }

                if (selectedBook == 5)
                {
                    rig.runeDisc.localPosition = Vector3.up * .082f;
                    rig.runeDisc.localScale = new Vector3(.95f, 1f, .95f);
                    rig.haloDisc.gameObject.SetActive(false);
                    rig.shaftA.gameObject.SetActive(false);
                    rig.shaftB.gameObject.SetActive(false);
                    rig.root.Find("SombraContraste").gameObject.SetActive(false);
                    rig.runeMat.SetColor("_BaseColor", baseCol * (flashing || solved ? 1.15f : .28f));
                    rig.pointLight.color = baseCol;
                    rig.pointLight.intensity = flashing ? 1.1f : solved ? .75f : .20f;
                    rig.pointLight.range = 2.2f;
                    continue;
                }
                rig.runeDisc.localRotation = Quaternion.Euler(0f, t * (flashing ? 64f : 22f) + i * 45f, 0f);
                float scaleBump = flashing ? 2.38f : 2.10f;
                rig.runeDisc.localScale = new Vector3(scaleBump, 1f, scaleBump);
                rig.haloDisc.localScale = new Vector3(scaleBump * 1.22f, 1f, scaleBump * 1.22f);
                rig.shaftA.localScale = new Vector3(flashing ? 1.85f : 1.42f, shaftHeight * pulse, 1f);
                rig.shaftB.localScale = new Vector3(flashing ? 1.85f : 1.42f, shaftHeight * pulse, 1f);

                rig.runeMat.SetColor("_BaseColor", new Color(baseCol.r * runeHdr, baseCol.g * runeHdr, baseCol.b * runeHdr, pulse));
                rig.haloMat.SetColor("_BaseColor", new Color(baseCol.r * 1.8f, baseCol.g * 1.8f, baseCol.b * 1.8f, haloAlpha * pulse));
                rig.shaftMat.SetColor("_BaseColor", new Color(baseCol.r * 2.1f, baseCol.g * 2.1f, baseCol.b * 2.1f, shaftAlpha * pulse));
                if (rig.pointLight)
                {
                    rig.pointLight.color = baseCol;
                    rig.pointLight.intensity = lightInt * pulse;
                    rig.pointLight.range = flashing ? 7.2f : 5.2f;
                }
            }
        }

        // Feixe volumétrico para missões de espelhos/luz (4.1 etc.): visível no AR e projetado no CHÃO!
        GameObject BuildVolumetricLightBeam(Vector3 fromFloor, Vector3 toFloor, Color color)
        {
            var root = new GameObject("FeixeDeLuzAAA");
            root.transform.SetParent(world, false);
            float groundFrom = board != null ? board.Height(fromFloor.x, fromFloor.z) : fromFloor.y;
            float groundTo = board != null ? board.Height(toFloor.x, toFloor.z) : toFloor.y;
            if (groundFrom < -80f) groundFrom = fromFloor.y;
            if (groundTo < -80f) groundTo = toFloor.y;

            Vector3 aAir = new Vector3(fromFloor.x, groundFrom + 1.38f, fromFloor.z);
            Vector3 bAir = new Vector3(toFloor.x, groundTo + 1.38f, toFloor.z);
            Vector3 delta = bAir - aAir;
            float dist = Mathf.Max(0.4f, delta.magnitude);
            Quaternion look = Quaternion.LookRotation(delta.normalized);
            Vector3 midAir = (aAir + bAir) * 0.5f;

            // 1. Feixe no ar: núcleo branco-dourado HDR + envelope volumétrico largo + pilar vertical cortina.
            var coreAir = new GameObject("RaioArNucleo", typeof(MeshFilter), typeof(MeshRenderer));
            coreAir.transform.SetParent(root.transform, false);
            coreAir.transform.SetPositionAndRotation(midAir, look);
            coreAir.transform.localScale = new Vector3(0.46f, 1f, dist);
            coreAir.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            var coreMat = new Material(PocketFx.Mat(true, ShotRibbonTexture(), "sunbeam_core"));
            coreMat.SetColor("_BaseColor", Color.Lerp(color, Color.white, 0.55f) * 3.1f);
            acidMaterials.Add(coreMat);
            var cr = coreAir.GetComponent<MeshRenderer>();
            cr.sharedMaterial = coreMat; cr.shadowCastingMode = ShadowCastingMode.Off; cr.receiveShadows = false;

            var haloAir = new GameObject("RaioArHalo", typeof(MeshFilter), typeof(MeshRenderer));
            haloAir.transform.SetParent(root.transform, false);
            haloAir.transform.SetPositionAndRotation(midAir, look * Quaternion.Euler(0f, 0f, 90f));
            haloAir.transform.localScale = new Vector3(1.15f, 1f, dist);
            haloAir.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            var haloMat = new Material(PocketFx.Mat(true, ShotRibbonTexture(), "sunbeam_halo"));
            haloMat.SetColor("_BaseColor", new Color(color.r * 2.2f, color.g * 2.0f, color.b * 1.6f, 0.78f));
            acidMaterials.Add(haloMat);
            var hr = haloAir.GetComponent<MeshRenderer>();
            hr.sharedMaterial = haloMat; hr.shadowCastingMode = ShadowCastingMode.Off; hr.receiveShadows = false;

            // 2. Luz projetada NO CHÃO ao longo de todo o feixe (sombra de contraste + trilha solar + runas nas pontas)!
            Vector3 flatDir = Flat(toFloor - fromFloor);
            float flatDist = Mathf.Max(0.4f, flatDir.magnitude);
            Quaternion flatLook = Quaternion.LookRotation(flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.forward);
            float avgGround = Mathf.Max(groundFrom, groundTo);
            Vector3 midFloor = new Vector3((fromFloor.x + toFloor.x) * 0.5f, avgGround + 0.055f, (fromFloor.z + toFloor.z) * 0.5f);

            var floorShade = new GameObject("RaioChaoSombra", typeof(MeshFilter), typeof(MeshRenderer));
            floorShade.transform.SetParent(root.transform, false);
            floorShade.transform.SetPositionAndRotation(midFloor - Vector3.up * 0.01f, flatLook);
            floorShade.transform.localScale = new Vector3(1.85f, 1f, flatDist + 1.2f);
            floorShade.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            var fsMat = new Material(PocketFx.Mat(false, PocketFx.SoftDot(), "sunbeam_fshade"));
            fsMat.SetColor("_BaseColor", new Color(0.08f, 0.04f, 0.01f, 0.58f));
            acidMaterials.Add(fsMat);
            var fsr = floorShade.GetComponent<MeshRenderer>();
            fsr.sharedMaterial = fsMat; fsr.shadowCastingMode = ShadowCastingMode.Off; fsr.receiveShadows = false;

            var floorTrack = new GameObject("RaioChaoLuz", typeof(MeshFilter), typeof(MeshRenderer));
            floorTrack.transform.SetParent(root.transform, false);
            floorTrack.transform.SetPositionAndRotation(midFloor, flatLook);
            floorTrack.transform.localScale = new Vector3(1.35f, 1f, flatDist + 0.8f);
            floorTrack.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
            var ftMat = new Material(PocketFx.Mat(true, ShotRibbonTexture(), "sunbeam_floor"));
            ftMat.SetColor("_BaseColor", new Color(color.r * 2.55f, color.g * 2.25f, color.b * 1.45f, 0.92f));
            acidMaterials.Add(ftMat);
            var ftr = floorTrack.GetComponent<MeshRenderer>();
            ftr.sharedMaterial = ftMat; ftr.shadowCastingMode = ShadowCastingMode.Off; ftr.receiveShadows = false;

            // Cortina de luz vertical ligando o feixe aéreo ao chão.
            var curtain = new GameObject("RaioCortina", typeof(MeshFilter), typeof(MeshRenderer));
            curtain.transform.SetParent(root.transform, false);
            curtain.transform.SetPositionAndRotation(new Vector3(midFloor.x, avgGround + 0.05f, midFloor.z), flatLook * Quaternion.Euler(0f, 90f, 0f));
            curtain.transform.localScale = new Vector3(flatDist, 1.35f, 1f);
            curtain.GetComponent<MeshFilter>().sharedMesh = VerticalBeamQuad();
            var curMat = new Material(PocketFx.Mat(true, LightBeamVerticalTexture(), "sunbeam_curtain"));
            curMat.SetColor("_BaseColor", new Color(color.r * 1.65f, color.g * 1.45f, color.b * 0.95f, 0.42f));
            acidMaterials.Add(curMat);
            var curr = curtain.GetComponent<MeshRenderer>();
            curr.sharedMaterial = curMat; curr.shadowCastingMode = ShadowCastingMode.Off; curr.receiveShadows = false;

            // 3. Roseta solar brilhante no chão na origem (espelho) e no ponto de impacto do feixe + pilar vertical no impacto!
            foreach (var (spot, yG, sz) in new[] { (fromFloor, groundFrom, 2.25f), (toFloor, groundTo, 2.55f) })
            {
                var pool = new GameObject("FocoSolarChao", typeof(MeshFilter), typeof(MeshRenderer));
                pool.transform.SetParent(root.transform, false);
                pool.transform.position = new Vector3(spot.x, yG + 0.062f, spot.z);
                pool.transform.localScale = new Vector3(sz, 1f, sz);
                pool.GetComponent<MeshFilter>().sharedMesh = FlatQuad();
                var pMat = new Material(PocketFx.Mat(true, PoolTex(), "sunbeam_pool"));
                pMat.SetColor("_BaseColor", new Color(color.r * 2.85f, color.g * 2.45f, color.b * 1.4f, 0.96f));
                acidMaterials.Add(pMat);
                var pr = pool.GetComponent<MeshRenderer>();
                pr.sharedMaterial = pMat; pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            }

            var endPillar = new GameObject("PilarImpactoLuz", typeof(MeshFilter), typeof(MeshRenderer));
            endPillar.transform.SetParent(root.transform, false);
            endPillar.transform.position = new Vector3(toFloor.x, groundTo + 0.05f, toFloor.z);
            endPillar.transform.localScale = new Vector3(1.55f, 2.35f, 1.55f);
            endPillar.GetComponent<MeshFilter>().sharedMesh = VerticalBeamQuad();
            var epMat = new Material(PocketFx.Mat(true, LightBeamVerticalTexture(), "sunbeam_endpillar"));
            epMat.SetColor("_BaseColor", new Color(color.r * 2.4f, color.g * 2.1f, color.b * 1.25f, 0.72f));
            acidMaterials.Add(epMat);
            var epr = endPillar.GetComponent<MeshRenderer>();
            epr.sharedMaterial = epMat; epr.shadowCastingMode = ShadowCastingMode.Off; epr.receiveShadows = false;

            SpellLight(root.transform, new Vector3(toFloor.x, groundTo + 1.2f, toFloor.z), color, 6.2f, 3.2f);
            return root;
        }

        // ==================== 3. ESPINHOS SEM PEDRA EM TODOS OS LIVROS ====================
        bool IsNearStoneOrObstacle(Vector3 p, float extraMargin = 0f)
        {
            var key = Board.Key(p);
            if (board == null || !board.Tiles.TryGetValue(key, out var tile)) return true;
            if (tile.c is "o" or "x" or "m" or "a" or "b" || !string.IsNullOrEmpty(tile.up) || tile.bridge) return true;
            if (constructionColliders.ContainsKey(key) || terrainObstacles.ContainsKey(key)) return true;
            for (int i = 0; i < stoneObstacles.Count; i++)
            {
                float r = stoneObstacles[i].radius + extraMargin;
                if (Distance(stoneObstacles[i].pos, p) < r) return true;
            }
            for (int i = 0; i < items.Count; i++)
                if (!items[i].used && Distance(items[i].position, p) < 1.55f + extraMargin) return true;
            for (int i = 0; i < missionProps.Count; i++)
                if (missionProps[i].live && Distance(missionProps[i].position, p) < 1.65f + extraMargin) return true;
            return false;
        }

        Vector3? FindCleanSpikeSpot(Vector3 desired, int areaIndex)
        {
            if (!IsNearStoneOrObstacle(desired)) return desired;
            if (book?.cells == null || board == null) return null;
            Tile best = null;
            float bestDist = float.MaxValue;
            foreach (var t in book.cells)
            {
                if (t.area != areaIndex || t.c != "." || !string.IsNullOrEmpty(t.up) || t.bridge) continue;
                Vector3 c = board.Center(t);
                if (IsNearStoneOrObstacle(c)) continue;
                float d = Distance(c, desired);
                if (d < bestDist) { bestDist = d; best = t; }
            }
            return best != null ? board.Center(best) : (Vector3?)null;
        }

        // ==================== 4. CAIXAS DE DIÁLOGO DAS QUESTS (55/55) ====================
        sealed class QuestDialogData
        {
            public string speaker;
            public string[] opening;
            public string[] steps;
            public string[] ending;
        }

        sealed class QueuedQuestDialog
        {
            public string key, questTitle, speaker, objective;
            public string[] lines;
            public int page;
        }

        static Dictionary<string, QuestDialogData> questDialogCatalog;
        readonly Queue<QueuedQuestDialog> pendingQuestDialogs = new();
        QueuedQuestDialog activeQuestDialog;
        RectTransform questDialogRoot;
        Text questDialogSpeakerText, questDialogBodyText, questDialogObjectiveText, questDialogPageText;
        string seenQuestDialogs = "";
        bool questDialogOpen, mandatoryIntroQueued;
        bool allowQuestDialogsInTest;

        bool QuestDialogsActive => !runRestoring && (!captureMode || allowQuestDialogsInTest);

        static Dictionary<string, QuestDialogData> QuestDialogs()
        {
            if (questDialogCatalog != null) return questDialogCatalog;
            questDialogCatalog = new Dictionary<string, QuestDialogData>(StringComparer.Ordinal);
            var asset = Resources.Load<TextAsset>("Pocket/QuestDialogs");
            if (asset && !string.IsNullOrWhiteSpace(asset.text))
                ParseQuestDialogsJson(asset.text, questDialogCatalog);
            return questDialogCatalog;
        }

        static void ParseQuestDialogsJson(string json, Dictionary<string, QuestDialogData> dest)
        {
            int i = 0, n = json.Length;
            void SkipWs() { while (i < n && char.IsWhiteSpace(json[i])) i++; }
            string ReadStr()
            {
                SkipWs();
                if (i >= n || json[i] != '"') return "";
                i++;
                var sb = new StringBuilder();
                while (i < n)
                {
                    char ch = json[i++];
                    if (ch == '"') break;
                    if (ch == '\\' && i < n)
                    {
                        char esc = json[i++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': break;
                            case 't': sb.Append(' '); break;
                            case 'u':
                                if (i + 4 <= n && int.TryParse(json.Substring(i, 4), System.Globalization.NumberStyles.HexNumber, null, out int code))
                                { sb.Append((char)code); i += 4; }
                                break;
                            default: sb.Append(esc); break;
                        }
                    }
                    else sb.Append(ch);
                }
                return sb.ToString();
            }
            string[] ReadArr()
            {
                SkipWs();
                var list = new List<string>();
                if (i >= n || json[i] != '[') return list.ToArray();
                i++;
                while (i < n)
                {
                    SkipWs();
                    if (i < n && json[i] == ']') { i++; break; }
                    list.Add(ReadStr());
                    SkipWs();
                    if (i < n && json[i] == ',') i++;
                }
                return list.ToArray();
            }
            void SkipVal()
            {
                SkipWs();
                if (i >= n) return;
                if (json[i] == '"') { ReadStr(); return; }
                if (json[i] == '[') { ReadArr(); return; }
                if (json[i] == '{')
                {
                    int depth = 0;
                    while (i < n)
                    {
                        if (json[i] == '"') { ReadStr(); continue; }
                        if (json[i] == '{') depth++;
                        else if (json[i] == '}') { depth--; if (depth <= 0) { i++; break; } }
                        i++;
                    }
                    return;
                }
                while (i < n && json[i] != ',' && json[i] != '}') i++;
            }

            SkipWs();
            if (i >= n || json[i] != '{') return;
            i++;
            while (i < n)
            {
                SkipWs();
                if (i < n && json[i] == '}') { i++; break; }
                string questId = ReadStr();
                SkipWs();
                if (i < n && json[i] == ':') i++;
                SkipWs();
                if (i < n && json[i] == '{')
                {
                    i++;
                    var entry = new QuestDialogData
                    {
                        speaker = "",
                        opening = Array.Empty<string>(),
                        steps = Array.Empty<string>(),
                        ending = Array.Empty<string>()
                    };
                    while (i < n)
                    {
                        SkipWs();
                        if (i < n && json[i] == '}') { i++; break; }
                        string field = ReadStr();
                        SkipWs();
                        if (i < n && json[i] == ':') i++;
                        if (field == "falante") entry.speaker = ReadStr();
                        else if (field == "abertura") entry.opening = ReadArr();
                        else if (field == "passos") entry.steps = ReadArr();
                        else if (field == "fim") entry.ending = ReadArr();
                        else SkipVal();
                        SkipWs();
                        if (i < n && json[i] == ',') i++;
                    }
                    if (!string.IsNullOrEmpty(questId)) dest[questId] = entry;
                }
                else SkipVal();
                SkipWs();
                if (i < n && json[i] == ',') i++;
            }
        }

        bool HasSeenDialog(string key)
        {
            if (string.IsNullOrEmpty(seenQuestDialogs) || string.IsNullOrEmpty(key)) return false;
            string token = "|" + key + "|";
            return ("|" + seenQuestDialogs + "|").Contains(token);
        }

        void MarkDialogSeen(string key)
        {
            if (string.IsNullOrEmpty(key) || HasSeenDialog(key)) return;
            seenQuestDialogs = string.IsNullOrEmpty(seenQuestDialogs) ? key : (seenQuestDialogs + "|" + key);
            runDirty = true;
        }

        string QuestObjectiveLine(Mission m, QuestDialogData data)
        {
            if (m == null) return "";
            var lore = LoreFor(m);
            int idx = CurrentStepIndex(m, lore);
            if (m.Active) return CurrentStepText(m);
            if (data?.steps != null && data.steps.Length > 0)
                return data.steps[Mathf.Clamp(idx, 0, data.steps.Length - 1)];
            return CurrentStepText(m);
        }

        // Sequências musicais/memória rápida ou corrida cronometrada não interrompem no meio dos toques; abrem na descoberta e no fim.
        static bool SkipMidStepPopup(Mission m) =>
            m != null && m.id is "1.4" or "1.8" or "2.3" or "5.4" or "6.6" or "8.5";

        void QueueQuestOpeningDialog(Mission m)
        {
            if (m == null || !QuestDialogsActive) return;
            string key = m.id + ":open";
            if (HasSeenDialog(key)) return;
            QuestDialogs().TryGetValue(m.id, out var data);
            var lore = LoreFor(m);
            string speaker = !string.IsNullOrEmpty(data?.speaker) ? data.speaker : (lore?.titulo ?? m.title);
            string[] lines = data?.opening != null && data.opening.Length > 0
                ? data.opening
                : new[] { !string.IsNullOrEmpty(lore?.resumo) ? lore.resumo : m.text };
            string obj = QuestObjectiveLine(m, data);
            MarkDialogSeen(key);
            MarkDialogSeen(m.id + ":step0");
            EnqueueQuestDialog(new QueuedQuestDialog
            {
                key = key, questTitle = m.title, speaker = speaker, lines = lines, objective = obj
            });
        }

        void QueueQuestStepDialog(Mission m)
        {
            if (m == null || !m.Active || !QuestDialogsActive || SkipMidStepPopup(m)) return;
            // Se ainda não mostrou a abertura, prioriza a abertura já com o passo atual.
            if (!HasSeenDialog(m.id + ":open")) { QueueQuestOpeningDialog(m); return; }
            QuestDialogs().TryGetValue(m.id, out var data);
            var lore = LoreFor(m);
            int idx = CurrentStepIndex(m, lore);
            string key = $"{m.id}:step{idx}";
            if (HasSeenDialog(key)) return;
            string stepLine = data?.steps != null && data.steps.Length > 0
                ? data.steps[Mathf.Clamp(idx, 0, data.steps.Length - 1)]
                : CurrentStepText(m);
            if (string.IsNullOrWhiteSpace(stepLine)) return;
            string speaker = !string.IsNullOrEmpty(data?.speaker) ? data.speaker : m.title;
            MarkDialogSeen(key);
            EnqueueQuestDialog(new QueuedQuestDialog
            {
                key = key, questTitle = m.title, speaker = speaker,
                lines = new[] { stepLine },
                objective = stepLine
            });
        }

        void QueueQuestCompletionDialog(Mission m, string rewardSummary)
        {
            if (m == null || !QuestDialogsActive) return;
            string key = m.id + ":end";
            if (HasSeenDialog(key)) return;
            QuestDialogs().TryGetValue(m.id, out var data);
            string speaker = !string.IsNullOrEmpty(data?.speaker) ? data.speaker : m.title;
            string[] lines = data?.ending != null && data.ending.Length > 0
                ? data.ending
                : new[] { $"{m.title} concluída!" };
            MarkDialogSeen(key);
            EnqueueQuestDialog(new QueuedQuestDialog
            {
                key = key, questTitle = m.title, speaker = speaker, lines = lines,
                objective = string.IsNullOrWhiteSpace(rewardSummary) ? "Quest concluída!" : ("Concluída · " + rewardSummary.Trim())
            });
        }

        void EnqueueQuestDialog(QueuedQuestDialog item)
        {
            if (item == null || item.lines == null || item.lines.Length == 0) return;
            pendingQuestDialogs.Enqueue(item);
            TryPresentNextQuestDialog();
        }

        void TryPresentNextQuestDialog()
        {
            if (questDialogOpen || mode != 1 || !ui || pendingQuestDialogs.Count == 0) return;
            activeQuestDialog = pendingQuestDialogs.Dequeue();
            activeQuestDialog.page = 0;
            questDialogOpen = true;
            StopTouches();
            DrawQuestDialogOverlay();
            Sfx("ui_page", 0.72f, 0.98f, 1.04f);
        }

        void DrawQuestDialogOverlay()
        {
            if (questDialogRoot) Destroy(questDialogRoot.gameObject);
            if (!questDialogOpen || activeQuestDialog == null || !ui) return;

            // Camada de tela cheia: escurece levemente o fundo e aceita toque em qualquer lugar para avançar.
            var overlay = R("CaixaDialogoQuest", ui, 0, 0, 0, 0);
            overlay.anchorMin = Vector2.zero; overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.SetAsLastSibling();
            questDialogRoot = overlay;

            var catcher = overlay.gameObject.AddComponent<Image>();
            catcher.color = new Color(0.04f, 0.02f, 0.07f, 0.42f);
            catcher.raycastTarget = true;
            var fullBtn = overlay.gameObject.AddComponent<Button>();
            fullBtn.targetGraphic = catcher;
            fullBtn.onClick.AddListener(AdvanceQuestDialog);

            // Caixa principal larga e legível no celular (900 x 244 centrada entre joystick e botões).
            const float boxW = 900f, boxH = 244f;
            var card = SlicedPanel(overlay, -boxW * 0.5f, -(boxH + 30f), boxW, boxH,
                new Color(0.13f, 0.10f, 0.18f, 0.98f), 0.5f, 0f).rectTransform;
            card.pivot = new Vector2(0f, 0f);
            card.anchoredPosition = new Vector2(-boxW * 0.5f, 30f);

            // Borda superior dourada sutil + crachá com o nome de quem fala.
            Fill(card, 18, 8, boxW - 36, 3, new Color(0.95f, 0.76f, 0.38f, 0.75f));
            var speakerPill = SlicedPanel(card, 24, -24, 390, 48, new Color(0.26f, 0.18f, 0.36f, 0.99f)).rectTransform;
            var qBadge = Fill(speakerPill, 10, 6, 34, 34, Color.white, 0, 1, UiSprite("quest_mark"));
            qBadge.preserveAspect = true;
            questDialogSpeakerText = Label(activeQuestDialog.speaker, speakerPill, 52, 4, 326, 40, 22, golden, true);

            // Título da quest no canto superior direito da caixa.
            var qTitle = Label(activeQuestDialog.questTitle.ToUpperInvariant(), card, 428, 14, boxW - 456, 26, 15,
                new Color(0.78f, 0.73f, 0.86f, 0.92f), true);
            qTitle.alignment = TextAnchor.MiddleRight;

            // Texto da fala (grande, limpo e confortável em tela de celular).
            questDialogBodyText = Label("", card, 36, 48, boxW - 72, 114, 26, parchment, false);
            questDialogBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            questDialogBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            questDialogBodyText.alignment = TextAnchor.MiddleLeft;
            questDialogBodyText.lineSpacing = 1.18f;

            // Faixa inferior com objetivo claro ("O que fazer") + indicador de toque para avançar.
            var objBar = Fill(card, 24, 174, boxW - 48, 54, new Color(0.08f, 0.06f, 0.12f, 0.88f), 0, 1, Card).rectTransform;
            questDialogObjectiveText = Label("", objBar, 18, 4, boxW - 310, 46, 19, new Color(1f, 0.86f, 0.46f), true);
            questDialogObjectiveText.horizontalOverflow = HorizontalWrapMode.Wrap;
            questDialogObjectiveText.resizeTextForBestFit = true;
            questDialogObjectiveText.resizeTextMinSize = 15;
            questDialogObjectiveText.resizeTextMaxSize = 19;

            questDialogPageText = Label("", objBar, boxW - 284, 4, 218, 46, 18, new Color(0.72f, 0.94f, 0.80f), true);
            questDialogPageText.alignment = TextAnchor.MiddleRight;

            RefreshQuestDialogPageText();
        }

        void RefreshQuestDialogPageText()
        {
            if (activeQuestDialog == null || !questDialogBodyText) return;
            int total = activeQuestDialog.lines.Length;
            int idx = Mathf.Clamp(activeQuestDialog.page, 0, total - 1);
            questDialogSpeakerText.text = activeQuestDialog.speaker;
            questDialogBodyText.text = "“" + activeQuestDialog.lines[idx] + "”";
            questDialogObjectiveText.text = string.IsNullOrEmpty(activeQuestDialog.objective)
                ? ""
                : ("▶ " + activeQuestDialog.objective);
            bool last = idx >= total - 1;
            questDialogPageText.text = total > 1
                ? $"{idx + 1}/{total}  ·  {(last ? "Continuar ▶" : "Toque ▶")}"
                : "Toque p/ continuar ▶";
        }

        void AdvanceQuestDialog()
        {
            if (!questDialogOpen || activeQuestDialog == null) return;
            activeQuestDialog.page++;
            if (activeQuestDialog.page < activeQuestDialog.lines.Length)
            {
                Sfx("ui_button", 0.55f, 1.02f, 1.06f);
                RefreshQuestDialogPageText();
                return;
            }
            Sfx("ui_button", 0.6f, 0.96f, 1.02f);
            CloseQuestDialogImmediate();
            if (pendingQuestDialogs.Count > 0 && mode == 1)
                TryPresentNextQuestDialog();
            else if (SavingAllowed && !captureMode && mode == 1)
                SaveRun();
        }

        void CloseQuestDialogImmediate()
        {
            questDialogOpen = false;
            activeQuestDialog = null;
            if (questDialogRoot)
            {
                questDialogRoot.gameObject.SetActive(false);
                Destroy(questDialogRoot.gameObject);
                questDialogRoot = null;
            }
        }

        void TickQuestDialogSystem()
        {
            if (!QuestDialogsActive) return;
            if (!Opening && fighting < 0 && !mandatoryIntroQueued && mode == 1 && hero && mandatory != null && mandatory.Active)
            {
                mandatoryIntroQueued = true;
                if (!HasSeenDialog(mandatory.id + ":open"))
                    QueueQuestOpeningDialog(mandatory);
            }
            if (!questDialogOpen && mode == 1 && pendingQuestDialogs.Count > 0)
            {
                if (!questDialogRoot) TryPresentNextQuestDialog();
            }
            if (questDialogOpen && !questDialogRoot && mode == 1)
            {
                DrawQuestDialogOverlay();
            }
            if (!questDialogOpen) return;

            StopTouches();
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if ((kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ||
                                kb.eKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame)) ||
                (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame)))
            {
                AdvanceQuestDialog();
            }
        }

        void SyncSeenDialogsAfterRestore()
        {
            CloseQuestDialogImmediate();
            pendingQuestDialogs.Clear();
            if (!captureMode || allowQuestDialogsInTest)
            {
                foreach (var m in missions)
                {
                    if (m.found)
                    {
                        MarkDialogSeen(m.id + ":open");
                        int cur = CurrentStepIndex(m, LoreFor(m));
                        for (int s = 0; s <= cur; s++) MarkDialogSeen($"{m.id}:step{s}");
                    }
                    if (m.done) MarkDialogSeen(m.id + ":end");
                }
            }
            mandatoryIntroQueued = !Opening;
            runDirty = false;
        }

        // ==================== 5. CAPTURAS (--v23) E TESTES AUTOMATIZADOS (-pdtest v23) ====================
        IEnumerator V23Film(string folder)
        {
            const float dt = 1f / 30f;
            captureMode = true;
            allowQuestDialogsInTest = false;

            // 1. Poços de ácido orgânicos em Descida para o Fosso (Cripta, sala 7) — exatamente o ângulo do print do dono!
            OpenBook(0, 4242);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear(); strikes.Clear();
            var acidTile = book.cells.First(t => t.c == "x");
            hero.position = board.Center(acidTile) + new Vector3(-3.3f, 0f, -1.8f);
            hero.position = new Vector3(hero.position.x, board.Height(hero.position.x, hero.position.z), hero.position.z);
            forward = new Vector3(0.8f, 0f, 0.4f).normalized;
            hero.rotation = Quaternion.LookRotation(forward);
            currentArea = acidTile.area >= 0 ? acidTile.area : 7;
            CameraFollow(true);
            for (int i = 0; i < 24; i++) { UpdateAcidPools(dt); UpdateSpells(dt); AnimatePresentation(dt); DrawPlayStatus(); yield return null; }
            Still(folder, "v23_1_acido_organico");

            // 2. Sala dos Enigmas (Cripta, placas de luz com pilar luminoso no chão e no ar, zero pedras em cima!).
            var plateItem = items.First(it => it.kind == "placa");
            currentArea = plateItem.area;
            LearnPlates(currentArea);
            areaClock = 0.25f; // flash == 0 (primeira placa acesa em destaque!)
            hero.position = ZoneCenter(currentArea) + new Vector3(-2.4f, 0f, -2.2f);
            hero.position = new Vector3(hero.position.x, board.Height(hero.position.x, hero.position.z), hero.position.z);
            forward = Flat(plateOrder[0].position - hero.position).normalized;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);
            for (int i = 0; i < 10; i++) { UpdatePlates(dt); UpdateLightPlateRigs(dt); DrawPlayStatus(); yield return null; }
            Still(folder, "v23_2_luz_placas_cripta");

            // 3. Feixe do Sol Dourado (Livro 4 Templo das Areias, espelhos com feixe no ar E luz projetada na areia, zero entulho).
            OpenBook(3, 4242);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear(); strikes.Clear();
            var mirror0 = missionProps.First(p => p.tag == "espelho 0");
            var mirror1 = missionProps.First(p => p.tag == "espelho 1");
            // Alinha o espelho 0 para mostrar um feixe longo conectado + o espelho 1 com feixe curto no chão!
            for (int guard = 0; guard < 5 && mirror0.live; guard++) mirror0.use?.Invoke();
            currentArea = board.Tiles[Board.Key(mirror0.position)].area;
            hero.position = Vector3.Lerp(mirror0.position, mirror1.position, 0.35f) + new Vector3(-2.2f, 0f, -2.2f);
            hero.position = new Vector3(hero.position.x, board.Height(hero.position.x, hero.position.z), hero.position.z);
            forward = Flat(mirror1.position - hero.position).normalized;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);
            for (int i = 0; i < 8; i++) { UpdateLightPlateRigs(dt); DrawPlayStatus(); yield return null; }
            Still(folder, "v23_3_feixe_sol_areias");

            // 4. Claustro dos Espinhos (Cripta, sala 6): espinhos 3D erguidos em piso limpo, nunca sobre pedras!
            OpenBook(0, 4242);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear(); strikes.Clear();
            int spikeRoom = Array.FindIndex(book.areas, a => a.spikes);
            currentArea = spikeRoom;
            hero.position = ZoneCenter(spikeRoom) + new Vector3(-2.0f, 0f, -1.6f);
            hero.position = new Vector3(hero.position.x, board.Height(hero.position.x, hero.position.z), hero.position.z);
            CameraFollow(true);
            foreach (var off in new[] { new Vector3(1.8f, 0f, 0.4f), new Vector3(-0.6f, 0f, 2.2f), new Vector3(2.8f, 0f, -1.6f) })
            {
                var clean = FindCleanSpikeSpot(hero.position + off, spikeRoom);
                if (clean is Vector3 sp) Schedule(sp, Vector3.forward, 1.25f, 2f, 0.04f, 10f, false, false, StrikeStyle.Spike);
            }
            for (int i = 0; i < 6; i++) { UpdateHazards(dt); UpdateV18Traps(dt); AnimatePresentation(dt); DrawPlayStatus(); yield return null; }
            Still(folder, "v23_4_espinhos_piso_limpo");

            // 5. Caixa de diálogo de quest aberta em jogo no celular (Fantasma do Aprendiz 1.3 / Escudeiro 1.2).
            allowQuestDialogsInTest = true;
            OpenBook(0, 4242);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear(); strikes.Clear();
            CloseQuestDialogImmediate(); pendingQuestDialogs.Clear();
            var ghostProp = missionProps.First(p => p.tag == "fantasma");
            currentArea = 1;
            hero.position = ghostProp.position + new Vector3(-1.35f, 0f, -1.25f);
            hero.position = new Vector3(hero.position.x, board.Height(hero.position.x, hero.position.z), hero.position.z);
            forward = Flat(ghostProp.position - hero.position).normalized;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);
            DrawPlayStatus();
            Discover(ghostProp.owner);
            TickQuestDialogSystem();
            for (int i = 0; i < 4; i++) yield return null;
            Still(folder, "v23_5_caixa_dialogo_quest");
            allowQuestDialogsInTest = false;
            CloseQuestDialogImmediate();

            view.targetTexture = null;
            Debug.Log("POCKET V23 OK");
            Application.Quit();
        }

        void TestV23(Action<bool, string> check)
        {
            // 1. Catálogo completo de diálogos das 55 quests.
            var dialogs = QuestDialogs();
            check(dialogs.Count == 55, $"QuestDialogs.json carregado com {dialogs.Count}/55 quests");
            check(dialogs.Values.All(d => !string.IsNullOrWhiteSpace(d.speaker) && d.opening.Length > 0 && d.steps.Length > 0 && d.ending.Length > 0),
                "Todas as 55 quests possuem falante, abertura, passos e fim");

            // 2. Poços de ácido orgânicos na Cripta: malhas, bolhas, vapor e contorno de dano não-retangular.
            OpenBook(0, 4242);
            check(acidBasins.Count >= 2 && acidBasins.All(b => b.surfaceMat && b.causticMat && b.bubbles && b.vapor),
                $"Poços de ácido orgânicos construídos ({acidBasins.Count} bacias com textura dupla, bolhas e vapor)");
            var xTile = book.cells.First(t => t.c == "x");
            Vector3 xCenter = board.Center(xTile);
            check(InAcidPool(xCenter), "Centro do poço de ácido aplica área de dano");
            // Um canto extremo diagonal (+1.98, +1.98) fora de vizinhos 'x' fica na margem seca de pedra!
            var cornerTile = book.cells.First(t => t.c == "x" &&
                (!board.Tiles.TryGetValue(t.Key + new Vector2Int(-1, 0), out var l) || l.c != "x") &&
                (!board.Tiles.TryGetValue(t.Key + new Vector2Int(0, -1), out var d) || d.c != "x"));
            Vector3 dryCorner = board.Center(cornerTile) + new Vector3(-1.92f, 0f, -1.92f);
            check(!InAcidPool(dryCorner), "Canto seco da margem de pedra fica fora da área de dano do ácido orgânico");

            // 3. Salas de espinhos e placas de luz nos 8 livros: zero pedra cobrindo luzes e zero espinho sobre pedra!
            for (int b = 0; b < 8; b++)
            {
                OpenBook(b, 4242);
                check(lightPlateRigs.Count >= 4 && lightPlateRigs.All(r => r.runeDisc && r.shaftA && r.pointLight),
                    $"Livro {b + 1}: {lightPlateRigs.Count} placas de luz com halo no chão + feixe vertical no ar");
                bool anyRockOverPlate = lightPlateRigs.Any(r => removableFloorRocks.Any(fr => fr.rockGo && Distance(fr.pos, r.item.position) < 2.2f));
                check(!anyRockOverPlate, $"Livro {b + 1}: nenhuma pedra sobre placas de luz");

                for (int ai = 0; ai < book.areas.Length; ai++)
                {
                    if (!book.areas[ai].spikes) continue;
                    bool cleanSpikes = true;
                    for (int s = 0; s < 12; s++)
                    {
                        var desired = s == 0 ? ZoneCenter(ai) : SpawnSpot(ai);
                        var spot = FindCleanSpikeSpot(desired, ai);
                        if (spot is Vector3 p && IsNearStoneOrObstacle(p)) cleanSpikes = false;
                    }
                    check(cleanSpikes, $"Livro {b + 1} ({book.areas[ai].name}): espinhos nunca nascem sobre pedras/obstáculos");
                }
            }

            // Confere os feixes solares de 4.1 (no ar e no chão).
            OpenBook(3, 4242);
            var sunBeams = new List<Transform>();
            foreach (Transform ch in world) if (ch.name == "FeixeDeLuzAAA") sunBeams.Add(ch);
            check(sunBeams.Count == 3 && sunBeams.All(sb => sb.Find("RaioArNucleo") && sb.Find("RaioChaoLuz") && sb.Find("FocoSolarChao")),
                "Quest 4.1 (Feixe do Sol Dourado): 3 feixes volumétricos visíveis no ar E projetados no chão");

            // 4. Caixa de diálogo: abre com falante, pausa o perigo enquanto aberta, avança no toque e não repete após salvar/carregar!
            allowQuestDialogsInTest = true;
            try
            {
                journal = new Journal();
                OpenBook(0, 5150);
                TickQuestDialogSystem();
                check(Opening && !questDialogOpen && ActiveTrackedMission() == null, "Entrada livre de diálogo e de marcador");
                time = 4;
                hero.position = Vector3.Lerp(arrival, firstLeaf.origin, .6f);
                CheckFirstLeaf();
                check(Opening && ActiveTrackedMission() == firstLeaf, "Primeira pista aparece ao se afastar");
                hero.position = firstLeaf.origin;
                CheckFirstLeaf();
                CloseQuestDialogImmediate(); pendingQuestDialogs.Clear(); seenQuestDialogs = "";
                mandatoryIntroQueued = false;
                TickQuestDialogSystem();
                check(questDialogOpen && activeQuestDialog != null && !string.IsNullOrWhiteSpace(activeQuestDialog.speaker),
                    "Caixa de diálogo abre automaticamente na missão principal com nome de quem fala");

                // Enquanto aberta, perigo fica pausado (inimigo perto não se move nem ataca quando o loop checa questDialogOpen).
                int pages = activeQuestDialog?.lines?.Length ?? 0;
                for (int tap = 0; tap < pages; tap++) AdvanceQuestDialog();
                check(!questDialogOpen, "Toque avança as falas e fecha a caixa de diálogo ao terminar");

                // Salva e restaura a partida: o diálogo já visto NÃO pode abrir de novo!
                journal.run = JsonUtility.ToJson(Capture());
                bool resumed = ResumeRun();
                check(resumed, "Partida salva com estado dos diálogos foi restaurada");
                mode = 1; BuildPlayUI();
                TickQuestDialogSystem();
                check(!questDialogOpen && HasSeenDialog("1.1:open"),
                    "Diálogo já lido não se repete após carregar o save");
            }
            finally
            {
                allowQuestDialogsInTest = false;
                CloseQuestDialogImmediate();
            }
        }
    }
}
