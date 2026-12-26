using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // v16: realistic suspension bridges (catenary plank decks, braided rope rails + vertical ties,
    // sturdy pilings, lanterns, moss) and corner-free framed junction decks with 45-degree inner gussets.
    public sealed partial class PocketGame
    {
        struct BridgeSpanData
        {
            public bool alongX;
            public float minX, maxX, minZ, maxZ;
            public float startCoord, endCoord;
            public float baseY, endLift, sag;
        }

        readonly List<BridgeSpanData> bridgeSpans = new();
        readonly HashSet<Vector2Int> bridgeJunctionTiles = new();
        readonly Dictionary<string, Texture2D> bridgeTextures = new();

        void ClearBridgeSpans()
        {
            bridgeSpans.Clear();
            bridgeJunctionTiles.Clear();
        }

        /// <summary>Smooth deck height for suspension bridges and junction platforms so traversal never floats or snags.</summary>
        float BridgeHeightAt(Vector3 p)
        {
            float baseH = board.Height(p.x, p.z);
            if (bridgeSpans.Count == 0 && bridgeJunctionTiles.Count == 0) return baseH;
            for (int i = 0; i < bridgeSpans.Count; i++)
            {
                var s = bridgeSpans[i];
                if (p.x < s.minX || p.x > s.maxX || p.z < s.minZ || p.z > s.maxZ) continue;
                float u = s.alongX
                    ? Mathf.InverseLerp(s.startCoord, s.endCoord, p.x)
                    : Mathf.InverseLerp(s.startCoord, s.endCoord, p.z);
                float catenary = 4f * u * (1f - u);
                return s.baseY + s.endLift - s.sag * catenary;
            }
            if (bridgeJunctionTiles.Contains(Board.Key(p)))
                return baseH + 0.16f;
            return baseH;
        }

        Material BridgeWoodMat(string key, Color baseTint, bool darkGrain = false)
        {
            if (materials.TryGetValue(key, out var cached) && cached) return cached;
            if (!bridgeTextures.TryGetValue(darkGrain ? "beam" : "plank", out var tex) || !tex)
            {
                const int w = 256, h = 256;
                tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "BridgeWood_" + (darkGrain ? "beam" : "plank") };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = y / (float)h;
                    // Subtle bevel darkening near plank top/bottom edges
                    float edge = Mathf.SmoothStep(0f, 0.08f, v) * Mathf.SmoothStep(0f, 0.08f, 1f - v);
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w;
                        float grain = Mathf.Sin(v * 58f + Mathf.Sin(u * 14f + v * 9f) * 1.4f) * 0.5f + 0.5f;
                        float fine = Mathf.Sin(v * 140f + u * 20f) * 0.5f + 0.5f;
                        float knot = Mathf.Exp(-(((u - 0.32f) * (u - 0.32f)) * 45f + ((v - 0.55f) * (v - 0.55f)) * 90f));
                        float shade = Mathf.Lerp(darkGrain ? 0.68f : 0.78f, 1.06f, grain * 0.7f + fine * 0.3f);
                        shade *= Mathf.Lerp(0.74f, 1f, edge);
                        shade *= (1f - knot * 0.28f);
                        // Iron nail heads near plank ends
                        if (!darkGrain)
                        {
                            float d1 = Vector2.Distance(new Vector2(u, v), new Vector2(0.06f, 0.25f));
                            float d2 = Vector2.Distance(new Vector2(u, v), new Vector2(0.06f, 0.75f));
                            float d3 = Vector2.Distance(new Vector2(u, v), new Vector2(0.94f, 0.25f));
                            float d4 = Vector2.Distance(new Vector2(u, v), new Vector2(0.94f, 0.75f));
                            if (Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(d3, d4)) < 0.022f) shade *= 0.42f;
                        }
                        px[y * w + x] = new Color(shade, shade * 0.98f, shade * 0.94f, 1f);
                    }
                }
                tex.SetPixels(px); tex.Apply(true);
                bridgeTextures[darkGrain ? "beam" : "plank"] = tex;
            }
            var mat = new Material(MaterialFor(baseTint)) { name = key };
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", darkGrain ? 0.16f : 0.24f);
            materials[key] = mat;
            return mat;
        }

        Material BridgeRopeMat(string key, Color baseTint)
        {
            if (materials.TryGetValue(key, out var cached) && cached) return cached;
            if (!bridgeTextures.TryGetValue("rope", out var tex) || !tex)
            {
                const int s = 64;
                tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, name = "BridgeRope" };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float twist = Mathf.Sin((x / (float)s * 3f + y / (float)s * 6f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                        float v = Mathf.Lerp(0.72f, 1.08f, twist);
                        px[y * s + x] = new Color(v, v * 0.96f, v * 0.88f, 1f);
                    }
                tex.SetPixels(px); tex.Apply(true);
                bridgeTextures["rope"] = tex;
            }
            var mat = new Material(MaterialFor(baseTint)) { name = key };
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);
            materials[key] = mat;
            return mat;
        }

        GameObject BridgePiece(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, Transform parent, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        void RopeStrand(Vector3 a, Vector3 b, float thickness, Material mat, Transform parent)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.01f) return;
            BridgePiece(PrimitiveType.Cylinder, "Corda", (a + b) * 0.5f, new Vector3(thickness, len * 0.5f, thickness),
                Quaternion.FromToRotation(Vector3.up, diff / len), mat, parent, castShadows: false);
        }

        /// <summary>v16: builds all Swamp (book 1) and Volcano (book 6) bridges with suspension spans and corner-free framed junctions.</summary>
        void BuildV16Bridges(Transform root)
        {
            if (selectedBook != 1 && selectedBook != 6) return;
            bool volcano = selectedBook == 6;

            var deckSet = new HashSet<Vector2Int>();
            var deckTiles = new List<Tile>();
            foreach (var t in book.cells)
            {
                bool isDeck = volcano ? t.bridge : (t.bridge || swampDeckFill.Contains(t.Key));
                if (!isDeck) continue;
                if (deckSet.Add(t.Key)) deckTiles.Add(t);
            }
            if (deckTiles.Count == 0) return;

            bool IsDeck(Vector2Int k) => deckSet.Contains(k);
            bool IsLand(Vector2Int k) => !IsDeck(k) && board.Tiles.TryGetValue(k, out var n) && (volcano ? (n.c != "a" && n.c != "b" && n.c != "o") : n.c != "m");

            Material[] plankMats = volcano
                ? new[] { BridgeWoodMat("v16_vplank0", Ink("5E473E")), BridgeWoodMat("v16_vplank1", Ink("523D36")), BridgeWoodMat("v16_vplank2", Ink("6A5146")) }
                : new[] { BridgeWoodMat("v16_splank0", Ink("9A764F")), BridgeWoodMat("v16_splank1", Ink("856442")), BridgeWoodMat("v16_splank2", Ink("A88358")) };
            Material beamMat = BridgeWoodMat(volcano ? "v16_vbeam" : "v16_sbeam", Ink(volcano ? "362925" : "4F3A26"), darkGrain: true);
            Material postMat = BridgeWoodMat(volcano ? "v16_vpost" : "v16_spost", Ink(volcano ? "3F302B" : "5C452E"), darkGrain: true);
            Material ropeMat = BridgeRopeMat(volcano ? "v16_vrope" : "v16_srope", Ink(volcano ? "595254" : "C9AC7C"));
            Material tieMat = BridgeWoodMat(volcano ? "v16_vtie" : "v16_stie", Ink(volcano ? "2A2527" : "3B2C1F"), darkGrain: true);
            Material mossMat = MaterialFor(Ink("4E7333"));

            // Step 1: Identify straight suspension runs (>= 2 tiles along one axis with no perpendicular deck neighbors)
            var spanClaimed = new HashSet<Vector2Int>();
            var spans = new List<(bool alongX, List<Tile> tiles)>();

            bool IsPureAxis(Tile t, bool alongX)
            {
                Vector2Int p1 = alongX ? Vector2Int.up : Vector2Int.right;
                Vector2Int p2 = -p1;
                if (IsDeck(t.Key + p1) || IsDeck(t.Key + p2)) return false;
                Vector2Int a1 = alongX ? Vector2Int.right : Vector2Int.up;
                Vector2Int a2 = -a1;
                return IsDeck(t.Key + a1) || IsDeck(t.Key + a2);
            }

            // Collect horizontal straight spans
            var byZ = deckTiles.GroupBy(t => t.z);
            foreach (var row in byZ)
            {
                var ordered = row.OrderBy(t => t.x).ToList();
                int i = 0;
                while (i < ordered.Count)
                {
                    if (!IsPureAxis(ordered[i], true)) { i++; continue; }
                    int j = i;
                    while (j + 1 < ordered.Count && ordered[j + 1].x == ordered[j].x + 1 && IsPureAxis(ordered[j + 1], true)) j++;
                    if (j - i + 1 >= 2)
                    {
                        var run = ordered.GetRange(i, j - i + 1);
                        spans.Add((true, run));
                        foreach (var rt in run) spanClaimed.Add(rt.Key);
                    }
                    i = j + 1;
                }
            }

            // Collect vertical straight spans
            var byX = deckTiles.GroupBy(t => t.x);
            foreach (var col in byX)
            {
                var ordered = col.OrderBy(t => t.z).ToList();
                int i = 0;
                while (i < ordered.Count)
                {
                    if (spanClaimed.Contains(ordered[i].Key) || !IsPureAxis(ordered[i], false)) { i++; continue; }
                    int j = i;
                    while (j + 1 < ordered.Count && ordered[j + 1].z == ordered[j].z + 1 && !spanClaimed.Contains(ordered[j + 1].Key) && IsPureAxis(ordered[j + 1], false)) j++;
                    if (j - i + 1 >= 2)
                    {
                        var run = ordered.GetRange(i, j - i + 1);
                        spans.Add((false, run));
                        foreach (var rt in run) spanClaimed.Add(rt.Key);
                    }
                    i = j + 1;
                }
            }

            // Deduplicated piling registry so adjacent spans & junctions share exact corner posts
            var posts = new Dictionary<Vector2Int, (Vector3 pos, float height, bool anchor)>();
            Vector2Int PostKey(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x * 2f), Mathf.RoundToInt(p.z * 2f));
            void AddPost(Vector3 p, float h, bool anchor = false)
            {
                var k = PostKey(p);
                if (posts.TryGetValue(k, out var cur))
                    posts[k] = (cur.pos, Mathf.Max(cur.height, h), cur.anchor || anchor);
                else
                    posts[k] = (p, h, anchor);
            }

            int lanternLights = 0;
            void TryLantern(Vector3 p, Vector3 outward, int seed)
            {
                if (lanternLights >= 6 || Mathf.Abs(seed) % 3 != 0) return;
                if (volcano)
                {
                    Model("worlds/brazier", p + Vector3.up * 0.12f, root, 1.15f, seed % 360, maxFootprint: 0.9f);
                    torchFlameSpots.Add(p + Vector3.up * 1.15f);
                    Glow(p + Vector3.up * 1.35f, Ink("FF9342"), 7.5f, 2.2f);
                }
                else
                {
                    Model("bits/post_lantern", p, root, 2.15f, Facing(-outward), maxFootprint: 1.1f);
                    Vector3 flamePos = p + Vector3.up * 1.72f + outward * 0.24f;
                    var flame = Primitive(PrimitiveType.Sphere, "Lume da lanterna", flamePos, new Vector3(0.15f, 0.19f, 0.15f), Color.white, root);
                    flame.GetComponent<Renderer>().sharedMaterial = FlameMaterial();
                    flame.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    torchFlameSpots.Add(flamePos);
                    Glow(flamePos, Ink("FFC46B"), 7.5f, 2.0f);
                }
                lanternLights++;
            }

            // Step 2: Build continuous curved Suspension Spans (style from image-2.png)
            const float HalfWidth = 1.88f;
            const float DeckHalf = 1.76f;
            foreach (var (alongX, run) in spans)
            {
                Vector3 firstCenter = board.Center(run[0]);
                Vector3 lastCenter = board.Center(run[^1]);
                float baseY = firstCenter.y;
                Vector3 dir = alongX ? Vector3.right : Vector3.forward;
                Vector3 across = alongX ? Vector3.forward : Vector3.right;
                float startCoord = (alongX ? firstCenter.x : firstCenter.z) - 2.0f;
                float endCoord = (alongX ? lastCenter.x : lastCenter.z) + 2.0f;
                float totalLen = endCoord - startCoord;
                float endLift = 0.24f;
                // Gentle catenary dip: clearly curved from isometric view, always safely above water (-0.02m)
                float sag = Mathf.Clamp(totalLen * 0.022f, 0.16f, 0.20f);

                bridgeSpans.Add(new BridgeSpanData
                {
                    alongX = alongX,
                    minX = alongX ? startCoord : firstCenter.x - 2.02f,
                    maxX = alongX ? endCoord : firstCenter.x + 2.02f,
                    minZ = alongX ? firstCenter.z - 2.02f : startCoord,
                    maxZ = alongX ? firstCenter.z + 2.02f : endCoord,
                    startCoord = startCoord,
                    endCoord = endCoord,
                    baseY = baseY,
                    endLift = endLift,
                    sag = sag
                });

                Vector3 PointAt(float u, float sideOffset, float yOffset)
                {
                    float coord = Mathf.Lerp(startCoord, endCoord, u);
                    float y = baseY + endLift - sag * (4f * u * (1f - u)) + yOffset;
                    Vector3 p = alongX
                        ? new Vector3(coord, y, firstCenter.z + sideOffset)
                        : new Vector3(firstCenter.x + sideOffset, y, coord);
                    return p;
                }

                // Planks following the exact catenary curve and tangent tilt
                int plankCount = Mathf.Max(8, Mathf.RoundToInt(totalLen / 0.50f));
                float step = totalLen / plankCount;
                for (int i = 0; i < plankCount; i++)
                {
                    float u = (i + 0.5f) / plankCount;
                    float slope = -sag * 4f * (1f - 2f * u) / totalLen;
                    float pitchDeg = Mathf.Atan(slope) * Mathf.Rad2Deg;
                    float jitter = Hash01(run[0].x + i, run[0].z - i, 13) - 0.5f;
                    float pLen = DeckHalf * 2f + jitter * 0.06f;
                    Vector3 pos = PointAt(u, jitter * 0.03f, -0.045f);
                    Quaternion rot = alongX
                        ? Quaternion.Euler(0f, jitter * 1.4f, pitchDeg)
                        : Quaternion.Euler(-pitchDeg, jitter * 1.4f, 0f);
                    Vector3 scale = alongX ? new Vector3(step * 0.88f, 0.09f, pLen) : new Vector3(pLen, 0.09f, step * 0.88f);
                    BridgePiece(PrimitiveType.Cube, "Tábua pênsil", pos, scale, rot, plankMats[Mathf.Abs(Hash(run[0].x + i, run[0].z + i)) % plankMats.Length], root);
                }

                // Curved under-deck support beams (stringers) + side edge curbs
                int segs = Mathf.Max(6, run.Count * 3);
                foreach (float side in new[] { -1.32f, 1.32f })
                {
                    Vector3 prev = PointAt(0f, side, -0.13f);
                    for (int s = 1; s <= segs; s++)
                    {
                        Vector3 cur = PointAt(s / (float)segs, side, -0.13f);
                        RopeStrand(prev, cur, 0.15f, beamMat, root);
                        prev = cur;
                    }
                }
                foreach (float side in new[] { -DeckHalf - 0.06f, DeckHalf + 0.06f })
                {
                    Vector3 prev = PointAt(0f, side, 0.01f);
                    for (int s = 1; s <= segs; s++)
                    {
                        Vector3 cur = PointAt(s / (float)segs, side, 0.01f);
                        RopeStrand(prev, cur, 0.09f, beamMat, root);
                        prev = cur;
                    }
                }

                // Anchor pilings at both ends (and intermediate pilings for very long spans > 16m)
                int subSpans = Mathf.Max(1, Mathf.CeilToInt(totalLen / 16f));
                for (int sp = 0; sp < subSpans; sp++)
                {
                    float u0 = sp / (float)subSpans;
                    float u1 = (sp + 1) / (float)subSpans;
                    float postH = 1.42f;
                    foreach (float side in new[] { -HalfWidth, HalfWidth })
                    {
                        Vector3 aBase = PointAt(u0, side, 0f); aBase.y = baseY;
                        Vector3 bBase = PointAt(u1, side, 0f); bBase.y = baseY;
                        AddPost(aBase, postH, anchor: true);
                        AddPost(bBase, postH, anchor: true);

                        // Graceful catenary suspension handrail ropes (top + mid) + vertical rope ties!
                        const int ropeSegs = 8;
                        float topH = postH - 0.10f;
                        float midH = 0.72f;
                        float topSag = Mathf.Clamp((u1 - u0) * totalLen * 0.042f, 0.28f, 0.56f);
                        float midSag = topSag * 0.72f;

                        Vector3 prevTop = PointAt(u0, side, topH - endLift);
                        Vector3 prevMid = PointAt(u0, side, midH - endLift);
                        for (int s = 1; s <= ropeSegs; s++)
                        {
                            float f = s / (float)ropeSegs;
                            float u = Mathf.Lerp(u0, u1, f);
                            float dip = 4f * f * (1f - f);
                            float deckY = baseY + endLift - sag * (4f * u * (1f - u));
                            Vector3 topPt = PointAt(u, side, 0f); topPt.y = baseY + topH - topSag * dip;
                            Vector3 midPt = PointAt(u, side, 0f); midPt.y = baseY + midH - midSag * dip;
                            RopeStrand(prevTop, topPt, 0.058f, ropeMat, root);
                            RopeStrand(prevMid, midPt, 0.036f, ropeMat, root);
                            // Vertical rope tie every segment (matches the vertical cord ticks in image-2.png)
                            if (s < ropeSegs)
                            {
                                Vector3 deckPt = topPt; deckPt.y = deckY;
                                RopeStrand(deckPt, topPt, 0.026f, ropeMat, root);
                            }
                            prevTop = topPt;
                            prevMid = midPt;
                        }
                    }
                }

                // Gentle entry/exit ramp planks where the span meets dry land
                foreach (bool atStart in new[] { true, false })
                {
                    Tile endTile = atStart ? run[0] : run[^1];
                    Vector2Int stepDir = alongX ? (atStart ? Vector2Int.left : Vector2Int.right) : (atStart ? Vector2Int.down : Vector2Int.up);
                    if (!IsLand(endTile.Key + stepDir)) continue;
                    Vector3 outVec = new Vector3(stepDir.x, 0f, stepDir.y);
                    Vector3 edgePos = PointAt(atStart ? 0f : 1f, 0f, -0.04f) + outVec * 0.34f;
                    edgePos.y = baseY + 0.11f;
                    Quaternion rampRot = alongX
                        ? Quaternion.Euler(0f, 0f, atStart ? 15f : -15f)
                        : Quaternion.Euler(atStart ? -15f : 15f, 0f, 0f);
                    Vector3 rampScale = alongX ? new Vector3(0.75f, 0.09f, DeckHalf * 2f) : new Vector3(DeckHalf * 2f, 0.09f, 0.75f);
                    BridgePiece(PrimitiveType.Cube, "Rampa de entrada", edgePos, rampScale, rampRot, beamMat, root);
                    TryLantern(PointAt(atStart ? 0f : 1f, HalfWidth, -endLift), outVec, Hash(endTile.x, endTile.z));
                }
            }

            // Step 3: Build corner-free framed Junction / Turn / Landing Decks for all remaining deck tiles
            foreach (var t in deckTiles)
            {
                if (spanClaimed.Contains(t.Key)) continue;
                bridgeJunctionTiles.Add(t.Key);
                Vector3 c = board.Center(t);
                float deckY = c.y + 0.16f;

                int xN = (IsDeck(t.Key + Vector2Int.right) ? 1 : 0) + (IsDeck(t.Key + Vector2Int.left) ? 1 : 0);
                int zN = (IsDeck(t.Key + Vector2Int.up) ? 1 : 0) + (IsDeck(t.Key + Vector2Int.down) ? 1 : 0);
                bool alongX = xN > zN || (xN == zN && Hash(t.x, t.z) % 2 == 0);
                Vector3 runDir = alongX ? Vector3.right : Vector3.forward;

                // Flush timber deck planks inside the 3.84m framed footprint (never overhanging!)
                const int pCount = 7;
                for (int i = 0; i < pCount; i++)
                {
                    float u = -1.65f + i * 0.55f;
                    Vector3 pos = c + runDir * u + Vector3.up * (deckY - c.y - 0.045f);
                    Vector3 scale = alongX ? new Vector3(0.50f, 0.09f, 3.72f) : new Vector3(3.72f, 0.09f, 0.50f);
                    BridgePiece(PrimitiveType.Cube, "Tábua de junção", pos, scale, Quaternion.identity,
                        plankMats[Mathf.Abs(Hash(t.x + i, t.z - i)) % plankMats.Length], root);
                }

                // Heavy perimeter frame beams & rope rails on open water sides, zero loose corners
                foreach (var d in Board.Directions)
                {
                    var next = t.Key + d;
                    if (IsDeck(next)) continue;
                    Vector3 outward = new Vector3(d.x, 0f, d.y);
                    Vector3 perp = new Vector3(-d.y, 0f, d.x);
                    Vector3 edgeMid = new Vector3(c.x, deckY, c.z) + outward * HalfWidth;
                    bool land = IsLand(next);

                    // Flush border timber beam along the entire edge
                    Vector3 beamScale = d.x != 0 ? new Vector3(0.18f, 0.16f, HalfWidth * 2f + 0.16f) : new Vector3(HalfWidth * 2f + 0.16f, 0.16f, 0.18f);
                    BridgePiece(PrimitiveType.Cube, "Viga de borda", edgeMid + Vector3.down * 0.04f, beamScale, Quaternion.identity, beamMat, root);

                    Vector3 p0 = new Vector3(c.x, c.y, c.z) + outward * HalfWidth - perp * HalfWidth;
                    Vector3 p1 = new Vector3(c.x, c.y, c.z) + outward * HalfWidth + perp * HalfWidth;

                    if (land)
                    {
                        AddPost(p0, 0.96f);
                        AddPost(p1, 0.96f);
                        // Gentle ramp down to land
                        Vector3 rampPos = new Vector3(c.x, c.y + 0.08f, c.z) + outward * 2.18f;
                        Quaternion rampRot = d.x != 0
                            ? Quaternion.Euler(0f, 0f, d.x > 0 ? -12f : 12f)
                            : Quaternion.Euler(d.y > 0 ? 12f : -12f, 0f, 0f);
                        Vector3 rampScale = d.x != 0 ? new Vector3(0.62f, 0.09f, 3.64f) : new Vector3(3.64f, 0.09f, 0.62f);
                        BridgePiece(PrimitiveType.Cube, "Rampa de junção", rampPos, rampScale, rampRot, beamMat, root);
                        TryLantern(p1, outward, Hash(t.x * 3 + d.x, t.z * 3 + d.y));
                        continue;
                    }

                    AddPost(p0, 1.32f, anchor: true);
                    AddPost(p1, 1.32f, anchor: true);

                    // Double sagging rope rails + vertical ties
                    const int segs = 4;
                    Vector3 prevTop = p0 + Vector3.up * 1.22f;
                    Vector3 prevMid = p0 + Vector3.up * 0.68f;
                    for (int s = 1; s <= segs; s++)
                    {
                        float f = s / (float)segs;
                        float dip = 4f * f * (1f - f);
                        Vector3 topPt = Vector3.Lerp(p0, p1, f) + Vector3.up * (1.22f - 0.18f * dip);
                        Vector3 midPt = Vector3.Lerp(p0, p1, f) + Vector3.up * (0.68f - 0.13f * dip);
                        RopeStrand(prevTop, topPt, 0.054f, ropeMat, root);
                        RopeStrand(prevMid, midPt, 0.034f, ropeMat, root);
                        if (s < segs)
                        {
                            Vector3 deckPt = topPt; deckPt.y = deckY;
                            RopeStrand(deckPt, topPt, 0.025f, ropeMat, root);
                        }
                        prevTop = topPt;
                        prevMid = midPt;
                    }
                }

                // Step 4: Chamfered 45-degree inner corner timber gussets where two perpendicular arms meet!
                // Eliminates harsh stepped corners (the exact issue circled in green in image.png).
                Vector2Int[] corners = { new(1, 1), new(1, -1), new(-1, 1), new(-1, -1) };
                foreach (var diag in corners)
                {
                    var nx = t.Key + new Vector2Int(diag.x, 0);
                    var nz = t.Key + new Vector2Int(0, diag.y);
                    var nd = t.Key + diag;
                    if (!IsDeck(nx) || !IsDeck(nz) || IsDeck(nd)) continue;

                    // Place a sturdy corner piling right at the inner vertex + a 45-deg wooden gusset bridging the corner
                    Vector3 vertex = new Vector3(c.x + diag.x * HalfWidth, c.y, c.z + diag.y * HalfWidth);
                    AddPost(vertex, 1.36f, anchor: true);

                    Vector3 gussetCenter = new Vector3(c.x + diag.x * (HalfWidth + 0.18f), deckY - 0.045f, c.z + diag.y * (HalfWidth + 0.18f));
                    float diagYaw = (diag.x * diag.y > 0) ? 45f : -45f;
                    BridgePiece(PrimitiveType.Cube, "Chanfro de canto", gussetCenter, new Vector3(2.05f, 0.09f, 1.35f),
                        Quaternion.Euler(0f, diagYaw, 0f), plankMats[0], root);
                    BridgePiece(PrimitiveType.Cube, "Viga de chanfro", gussetCenter + new Vector3(diag.x * 0.28f, 0.01f, diag.y * 0.28f),
                        new Vector3(2.10f, 0.14f, 0.16f), Quaternion.Euler(0f, diagYaw, 0f), beamMat, root);
                }
            }

            // Step 5: Place all deduplicated pilings with rope lashings, moss collars, and hanging lanterns
            int idx = 0;
            foreach (var pair in posts.OrderBy(p => p.Key.x).ThenBy(p => p.Key.y))
            {
                var (p, height, anchor) = pair.Value;
                float bottom = -0.95f;
                float radius = anchor ? 0.24f : 0.20f;
                BridgePiece(PrimitiveType.Cylinder, "Estaca", p + Vector3.up * ((height + bottom) * 0.5f),
                    new Vector3(radius, (height - bottom) * 0.5f, radius), Quaternion.identity, postMat, root);
                // Rounded weathered cap
                BridgePiece(PrimitiveType.Sphere, "Topo da estaca", p + Vector3.up * height,
                    new Vector3(radius * 1.12f, 0.10f, radius * 1.12f), Quaternion.identity, beamMat, root);
                // Moss collar at waterline (Swamp only)
                if (!volcano)
                    BridgePiece(PrimitiveType.Sphere, "Musgo da estaca", p + Vector3.up * -0.02f,
                        new Vector3(radius * 1.65f, 0.13f, radius * 1.65f), Quaternion.identity, mossMat, root, castShadows: false);

                if (height > 1.05f)
                {
                    foreach (float h in new[] { height - 0.10f, 0.70f })
                        BridgePiece(PrimitiveType.Cylinder, "Amarração", p + Vector3.up * h,
                            new Vector3(radius * 1.24f, 0.048f, radius * 1.24f), Quaternion.identity, tieMat, root, castShadows: false);

                    if (!volcano && Hash(pair.Key.x, pair.Key.y) % 4 == 0)
                        BridgePiece(PrimitiveType.Sphere, "Musgo no poste", p + Vector3.up * (height - 0.14f),
                            new Vector3(radius * 1.22f, 0.13f, radius * 1.22f), Quaternion.identity, mossMat, root, castShadows: false);

                    if (!volcano && anchor && Hash(pair.Key.y, pair.Key.x) % 6 == 0)
                    {
                        Vector3 lPos = p + Vector3.up * (height - 0.42f);
                        var lantern = Model("bits/lantern_hanging", lPos, root, 0.56f, idx * 41 % 360, maxFootprint: 0.42f);
                        if (lantern)
                        {
                            var glow = Primitive(PrimitiveType.Sphere, "Brilho da lanterna", lPos + Vector3.up * 0.14f, Vector3.one * 0.13f, Color.white, root);
                            glow.GetComponent<Renderer>().sharedMaterial = FlameMaterial();
                            glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }
                }
                idx++;
            }
        }
    }
}
