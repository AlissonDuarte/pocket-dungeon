using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        static Texture2D forestCanopyCookie;
        static Material forestCrowMat;
        readonly List<(Vector3 origin, Quaternion inverse, Bounds bounds)> forestWalls = new();

        int ForestRitualArea => Array.FindIndex(book.areas, area => area.key == "enigma");

        static readonly Vector3 CemeteryArch = new(-3.45f, 0f, 5.1f);
        static readonly Vector3 CemeteryWestCircle = new(-8.8f, 0f, 4.4f);
        static readonly Vector3 CemeteryEastCircle = new(6.3f, 0f, 4.7f);
        static readonly Vector3[] CemeteryWestFence =
            { new(-12.6f, 0f, -.85f), new(-9.6f, 0f, .35f), new(-6.65f, 0f, 1.58f), new(-4.94f, 0f, 5.68f) };
        static readonly Vector3[] CemeteryEastFence =
            { new(-1.96f, 0f, 4.52f), new(.10f, 0f, 6.43f), new(2.4f, 0f, 9.2f), new(4.6f, 0f, 11.3f), new(8.0f, 0f, 11.3f),
              new(11.3f, 0f, 10.3f), new(12.8f, 0f, 7.3f), new(12.8f, 0f, 4.1f), new(12.3f, 0f, .8f) };
        // Caminho central do Círculo das Almas (trilhas de pedra): set dressing nunca entra nele.
        static readonly (Vector3 a, Vector3 b)[] CemeteryPaths =
        {
            (new(3.9f, 0f, -7.3f), new(.6f, 0f, -1.25f)), (new(.6f, 0f, -1.25f), new(-3.45f, 0f, 5.1f)),
            (new(-3.45f, 0f, 5.1f), new(-8.8f, 0f, 4.4f)), (new(-3.45f, 0f, 5.1f), new(-9.7f, 0f, 7.02f)),
            (new(.6f, 0f, -1.25f), new(6.3f, 0f, 4.7f))
        };

        static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 P = new(p.x, p.z), A = new(a.x, a.z), B = new(b.x, b.z);
            Vector2 ab = B - A;
            float t = Mathf.Clamp01(Vector2.Dot(P - A, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return Vector2.Distance(P, A + ab * t);
        }

        // Distância (relativa ao centro da área) até a grade de ferro mais próxima.
        static float CemeteryFenceDistance(Vector3 local)
        {
            float best = float.MaxValue;
            foreach (var run in new[] { CemeteryWestFence, CemeteryEastFence })
                for (int i = 1; i < run.Length; i++)
                    best = Mathf.Min(best, SegmentDistance(local, run[i - 1], run[i]));
            return best;
        }

        static float CemeteryPathDistance(Vector3 local) =>
            CemeteryPaths.Min(s => SegmentDistance(local, s.a, s.b));

        bool ForestWallBlocks(Ray ray, float distance, float radius)
        {
            foreach (var (origin, inverse, footprint) in forestWalls)
            {
                var bounds = footprint;
                bounds.Expand(new Vector3(radius * 2f, 0f, radius * 2f));
                var local = new Ray(inverse * (ray.origin - origin), inverse * ray.direction);
                if (bounds.Contains(local.origin))
                {
                    var end = local.GetPoint(distance);
                    if (bounds.Contains(end) &&
                        (end - bounds.center).sqrMagnitude < (local.origin - bounds.center).sqrMagnitude)
                        return true;
                    continue;
                }
                if (bounds.IntersectRay(local, out float hit) && hit <= distance) return true;
            }
            return false;
        }

        void BuildForestScenery(Transform root, Dictionary<int, Tile> sites)
        {
            if (selectedBook != 5) return;
            var holder = new GameObject("CenarioFlorestaAmaldicoada").transform;
            holder.SetParent(root, false);
            var rng = new System.Random(5519);

            ApplyForestCanopyCookie();
            var circleCenters = CollectForestSoulCircles();
            BuildForestCobblePaths(holder, circleCenters, rng);
            BuildForestPuddlesAndGroundFlora(holder, circleCenters, rng);
            EnhanceForestSoulCircles(holder, circleCenters, rng);
            BuildForestArchLanterns(holder, rng);
            BuildForestCemetery(holder, rng);
            BuildForestLandmarks(holder, sites);
            BuildForestEdgeClusters(holder, circleCenters, rng);
            BuildForestStoryVignettes(holder, rng);
            BuildForestVfx();
            LightEastCircleTorch();
            BuildForestDensityLayers(holder, circleCenters, sites);
            foreach (var col in holder.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(col);
        }

        // Cookie sutil de sombra de copa na luz direcional (contraste suave sem escurecer demais).
        void ApplyForestCanopyCookie()
        {
            var sun = world ? world.Find("Luz principal")?.GetComponent<Light>() : null;
            if (!sun) return;
            if (!forestCanopyCookie)
                forestCanopyCookie = BuildCanopyCookieTexture();
            sun.cookie = forestCanopyCookie;
            sun.cookieSize = 26f;
        }

        static Texture2D BuildCanopyCookieTexture()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "ForestCanopyCookie",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size * Mathf.PI * 2f;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * Mathf.PI * 2f;
                    float n1 = Mathf.Sin(u * 2f + Mathf.Cos(v * 2f) * 0.8f) * Mathf.Cos(v * 2f - Mathf.Sin(u * 3f) * 0.6f);
                    float branch = Mathf.Abs(Mathf.Sin(u * 3f + v * 2f + Mathf.Cos(u * 2f - v * 3f) * 0.7f));
                    float canopy = Mathf.Clamp01(0.84f + n1 * 0.14f);
                    if (branch < 0.12f) canopy *= Mathf.Lerp(0.68f, 1f, branch / 0.12f);
                    float shade = Mathf.Clamp(canopy, 0.62f, 1f);
                    px[y * size + x] = new Color(shade, shade, shade, shade);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        List<Vector3> CollectForestSoulCircles()
        {
            var circleCenters = new List<Vector3>();
            foreach (var t in book.cells)
                if (t.c == "R") circleCenters.Add(board.Center(t));

            int ritualArea = ForestRitualArea;
            if (ritualArea >= 0)
            {
                Vector3 center = ZoneCenter(ritualArea);
                circleCenters.Add(center + CemeteryWestCircle);
                circleCenters.Add(center + CemeteryEastCircle);
            }
            return circleCenters;
        }

        // Trilhas nítidas de paralelepípedos / tijolinhos de pedra ligando arcos, centro e círculos rúnicos.
        void BuildForestCobblePaths(Transform parent, List<Vector3> circleCenters, System.Random rng)
        {
            var pathRoot = new GameObject("TrilhasDePedra").transform;
            pathRoot.SetParent(parent, false);
            var usedCells = new HashSet<Vector2Int>();
            Color[] stonePalette = { Ink("6E6B72"), Ink("615F66"), Ink("767277"), Ink("58565E") };
            int brickBudget = 950;

            void StampCobblePath(Vector3 from, Vector3 to)
            {
                if (brickBudget <= 0) return;
                Vector3 delta = Flat(to - from);
                float dist = delta.magnitude;
                if (dist < 1.8f || dist > 26f) return;
                Vector3 dir = delta / dist;
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                float baseYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

                int rows = Mathf.Max(3, Mathf.RoundToInt(dist / 0.68f));
                for (int r = 0; r <= rows && brickBudget > 0; r++)
                {
                    float frac = r / (float)rows;
                    float sway = Mathf.Sin(frac * Mathf.PI) * 0.35f;
                    Vector3 rowCenter = Vector3.Lerp(from, to, frac) + perp * sway;
                    if (!board.Tiles.TryGetValue(Board.Key(rowCenter), out var tile) || tile.c == "o" || tile.bridge) continue;
                    // Não sobrepor o interior dos círculos rúnicos.
                    if (circleCenters.Any(c => Distance(c, rowCenter) < 2.35f)) continue;

                    // 2 a 3 paralelepípedos por fileira (padrão de calçamento antigo irregular).
                    int cols = (r % 2 == 0) ? 3 : 2;
                    for (int c = 0; c < cols && brickBudget > 0; c++)
                    {
                        float lateral = (c - (cols - 1) * 0.5f) * 0.62f + ((float)rng.NextDouble() - 0.5f) * 0.14f;
                        Vector3 p = rowCenter + perp * lateral + dir * (((float)rng.NextDouble() - 0.5f) * 0.12f);
                        var key = new Vector2Int(Mathf.RoundToInt(p.x * 2.2f), Mathf.RoundToInt(p.z * 2.2f));
                        if (!board.Tiles.TryGetValue(Board.Key(p), out var underBrick) ||
                            underBrick.c == "o" || underBrick.bridge ||
                            (UsesMapContracts && GroundOf(underBrick.Key) == GroundClass.Wilderness) || !usedCells.Add(key)) continue;

                        p.y = board.Height(p.x, p.z) + 0.018f;
                        float bw = 0.42f + (float)rng.NextDouble() * 0.16f;
                        float bl = 0.36f + (float)rng.NextDouble() * 0.16f;
                        var brick = Box("LajotaTrilha", p, new Vector3(bw, 0.048f, bl),
                            stonePalette[rng.Next(stonePalette.Length)], pathRoot);
                        brick.transform.rotation = Quaternion.Euler(
                            ((float)rng.NextDouble() - 0.5f) * 2.5f,
                            baseYaw + ((float)rng.NextDouble() - 0.5f) * 14f,
                            ((float)rng.NextDouble() - 0.5f) * 2.5f);
                        var rend = brick.GetComponent<Renderer>();
                        if (rend) rend.shadowCastingMode = ShadowCastingMode.Off;
                        brickBudget--;
                    }
                }
            }

            int ritualArea = ForestRitualArea;
            if (ritualArea >= 0)
            {
                Vector3 center = ZoneCenter(ritualArea);
                Vector3 junction = center + new Vector3(.6f, 0f, -1.25f);
                Vector3 arch = center + CemeteryArch;
                StampCobblePath(center + new Vector3(3.9f, 0f, -7.3f), junction);
                StampCobblePath(junction, arch);
                StampCobblePath(arch, center + CemeteryWestCircle);
                StampCobblePath(arch, center + new Vector3(-9.7f, 0f, 7.02f));
                StampCobblePath(junction, center + CemeteryEastCircle);
            }

            for (int areaId = 0; areaId < book.areas.Length && brickBudget > 0; areaId++)
            {
                if (book.areas[areaId].key != "sala2") continue;
                Vector3 center = ZoneCenter(areaId);
                var targets = new List<Vector3>();

                foreach (var link in book.joins)
                {
                    if (!board.Tiles.TryGetValue(link.a.Key, out var ta) || !board.Tiles.TryGetValue(link.b.Key, out var tb)) continue;
                    if (ta.area == areaId || tb.area == areaId)
                    {
                        Vector3 mid = (board.Center(link.a) + board.Center(link.b)) * 0.5f;
                        if (targets.All(x => Distance(x, mid) > 4.5f)) targets.Add(mid);
                    }
                    if (targets.Count >= 4) break;
                }
                foreach (var cc in circleCenters)
                {
                    if (Distance(cc, center) < 13f && targets.All(x => Distance(x, cc) > 3.5f))
                        targets.Add(cc);
                }
                // Garante trilha em Y saindo do arco norte para o centro e os círculos.
                Vector3 northEntry = center + new Vector3(0f, 0f, 5.8f);
                if (board.Tiles.ContainsKey(Board.Key(northEntry)) && targets.All(x => Distance(x, northEntry) > 3.2f))
                    targets.Add(northEntry);

                foreach (var pt in targets)
                    StampCobblePath(center, pt);
                if (targets.Count >= 2)
                    StampCobblePath(targets[0], targets[1]);
            }
        }

        // Poças d'água estilizadas (sem manchas pretas!) + folhagem rasa discreta fora das rotas principais.
        void BuildForestPuddlesAndGroundFlora(Transform parent, List<Vector3> circleCenters, System.Random rng)
        {
            var groundRoot = new GameObject("DetalhesChaoFloresta").transform;
            groundRoot.SetParent(parent, false);
            int floraBudget = 130;

            // 1 a 2 poças estilizadas bem posicionadas por área (com contorno orgânico e reflexo suave).
            for (int areaId = 0; areaId < book.areas.Length; areaId++)
            {
                if (areaId == ForestRitualArea) continue;
                Vector3 zc = ZoneCenter(areaId);
                var candidates = book.cells.Where(t => t.area == areaId && t.c == "." && !t.bridge
                    && !constructionColliders.ContainsKey(t.Key)
                    && Distance(board.Center(t), zc) is >= 2.2f and <= 8.5f
                    && circleCenters.All(c => Distance(c, board.Center(t)) > 3.2f))
                    .OrderBy(_ => rng.NextDouble()).ToList();

                int puddlesPlaced = 0;
                Vector3 firstPuddle = Vector3.zero;
                foreach (var t in candidates)
                {
                    if (puddlesPlaced >= 2) break;
                    Vector3 p = board.Center(t) + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.9f, 0.022f, ((float)rng.NextDouble() - 0.5f) * 0.9f);
                    if (puddlesPlaced == 1 && Distance(firstPuddle, p) < 4.5f) continue;
                    PlaceDecal("decal_floresta_poca", p, 2.0f + (float)rng.NextDouble() * 0.85f, rng.Next(360),
                        new Color(0.68f, 0.78f, 0.86f, 0.70f), groundRoot);
                    firstPuddle = p;
                    puddlesPlaced++;
                }
            }

            // Samambaias/tufos secos pequenos e pedrinhas discretas (nunca ossos gigantes no meio da sala).
            foreach (var t in book.cells)
            {
                if (floraBudget <= 0) break;
                if (t.area == ForestRitualArea || t.c != "." || t.bridge || rng.NextDouble() > 0.22) continue;
                Vector3 center = board.Center(t);
                if (circleCenters.Any(c => Distance(c, center) < 2.8f)) continue;

                bool nearEdge = Board.Directions.Any(d => !board.Connected(t.Key, t.Key + d));
                Vector3 sp = center + new Vector3(((float)rng.NextDouble() - 0.5f) * 2.4f, 0.01f, ((float)rng.NextDouble() - 0.5f) * 2.4f);

                if (nearEdge)
                {
                    string key = rng.Next(4) switch
                    {
                        0 => "polytope/PT_Generic_Shrub_01_dead",
                        1 => "polytope/PT_Grass_02",
                        2 => "bits/Stone_Chunks_Small",
                        _ => "polytope/PT_Generic_Shrub_01_green"
                    };
                    var sc = Model(key, sp, groundRoot, 0.36f + (float)rng.NextDouble() * 0.28f, rng.Next(360), maxFootprint: 0.72f);
                    if (sc)
                    {
                        ApplyKitCamaleao(sc, KitPartOf(key), key.Contains("Grass") || key.Contains("green") ? Ink("4E7A3C") : (Color?)null);
                        DisableShadows(sc);
                        floraBudget--;
                    }
                }
                else if (rng.NextDouble() < 0.35)
                {
                    var grass = Model(rng.Next(2) == 0 ? "polytope/PT_Grass_02" : "polytope/PT_Generic_Shrub_01_dead",
                        sp, groundRoot, 0.24f + (float)rng.NextDouble() * 0.16f, rng.Next(360), maxFootprint: 0.48f);
                    if (grass)
                    {
                        ApplyKitCamaleao(grass, KitPart.Vegetacao, Ink("4E7A3C"));
                        DisableShadows(grass);
                        floraBudget--;
                    }
                }
            }
        }

        // Círculos rúnicos góticos brilhantes + pedras rúnicas baixas + velinhas acesas + espíritos apenas sobre o círculo.
        void EnhanceForestSoulCircles(Transform parent, List<Vector3> circleCenters, System.Random rng)
        {
            var circleRoot = new GameObject("CirculosRunicos").transform;
            circleRoot.SetParent(parent, false);

            foreach (var raw in circleCenters)
            {
                Vector3 c = raw;
                c.y = board.Height(c.x, c.z);
                if (c.y < -50f) continue;

                // "Prefab" do Círculo Rúnico: tudo do círculo fica sob uma raiz só.
                var prefab = new GameObject("Prefab_CirculoRunico").transform;
                prefab.SetParent(circleRoot, false);
                prefab.position = c;

                float yaw = rng.Next(360);
                PlaceDecal("decal_floresta_runas", c + Vector3.up * 0.032f, 4.65f, yaw,
                    new Color(0.48f, 0.72f, 0.77f, 0.46f), prefab);
                // Runas aditivas HDR + brilho radial no chão + faíscas subindo do centro.
                BuildRunicCircleLayers(c, yaw, prefab);

                // Quatro menires rúnicos na borda externa (inclinados para fora) + 4 grupos de velas entre eles.
                for (int k = 0; k < 4; k++)
                {
                    float ang = (k * 90f + 45f + rng.Next(-12, 13)) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    PlaceRunicMenhir(c + dir * 2.6f, c, 1.05f + (float)rng.NextDouble() * 0.45f, rng, prefab);
                    PlaceCandleCluster(CandleSpotClearOfFence(c, ang + 45f * Mathf.Deg2Rad), rng, prefab);
                }

                // Point Light ciano a 0.8 m do chão no centro + espíritos subindo SOMENTE deste círculo.
                var circleLight = Glow(c + Vector3.up * 0.8f, Ink("2CE6FF"), 7.5f, 4f, castShadows: false);
                circleLight.intensity = 4f;
                circleLight.transform.SetParent(prefab, true);
                SpawnSpectralWisps(c + Vector3.up * 0.35f, prefab, 1.45f, 5);
                RegisterForestLightZone(c, 5.4f);
            }
        }

        // Grupo de velas na borda do círculo, desviado (ângulo/raio) para não ficar atrás da grade de ferro.
        Vector3 CandleSpotClearOfFence(Vector3 c, float baseAng)
        {
            Vector3 Spot(float ang, float radius) => c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radius;
            int area = ForestRitualArea;
            if (area < 0) return Spot(baseAng, 2.2f);
            Vector3 zone = ZoneCenter(area);
            foreach (float radius in new[] { 2.2f, 1.9f, 1.65f })
                foreach (float offset in new[] { 0f, 18f, -18f, 30f, -30f })
                {
                    Vector3 p = Spot(baseAng + offset * Mathf.Deg2Rad, radius);
                    if (CemeteryFenceDistance(p - zone) >= 1.55f) return p;
                }
            return Spot(baseAng, 1.5f);
        }

        // Luz quente na tocha à direita do círculo leste do Círculo das Almas (contraste com o ciano).
        void LightEastCircleTorch()
        {
            int area = ForestRitualArea;
            if (area < 0) return;
            Vector3 c = ZoneCenter(area) + CemeteryEastCircle;
            Vector3 best = c + new Vector3(3.3f, 1.6f, -1.3f);
            float bestDist = 6f;
            foreach (var f in torchFlameSpots)
            {
                Vector3 d = f - c;
                if (d.x < 1.2f) continue;
                float dist = new Vector2(d.x, d.z).magnitude;
                if (dist < bestDist) { bestDist = dist; best = f + Vector3.up * .1f; }
            }
            if (bestDist >= 6f) best.y = board.Height(best.x, best.z) + 1.6f;
            var torch = Glow(best, Ink("FF9B3D"), 7f, 4.5f, castShadows: false);
            torch.intensity = 4.5f;
            PocketDungeon.Art.TorchFlicker.Add(torch);
        }

        // Arcos de pedra com lanterna quente pendurada, tocha lateral e corvo pousado.
        void BuildForestArchLanterns(Transform parent, System.Random rng)
        {
            var archRoot = new GameObject("ArcosELanternasFloresta").transform;
            archRoot.SetParent(parent, false);

            foreach (var link in book.joins.Where(l => l.gate >= 0))
            {
                Vector3 a = board.Center(link.a), b = board.Center(link.b);
                Vector3 p = (a + b) * 0.5f;
                p.y = Mathf.Max(a.y, b.y);
                Vector3 side = Flat(b - a).normalized;
                float yaw = Vector3.SignedAngle(Vector3.forward, side, Vector3.up);
                Vector3 tangent = new Vector3(-side.z, 0f, side.x);

                Model("bits/lantern_hanging", p + Vector3.up * 2.15f, archRoot, 0.62f, yaw, maxFootprint: 0.58f);
                var archLight = Glow(p + Vector3.up * 2.05f, Ink("FF9B3D"), 9f, 6f, castShadows: false);
                archLight.intensity = 6f; // valor exato: sem o redutor genérico do Glow
                PocketDungeon.Art.TorchFlicker.Add(archLight);
                torchFlameSpots.Add(p + Vector3.up * 2.02f);
                RegisterForestLightZone(p, 5.0f);

                // Pequenos cogumelos brilhantes na base do arco e corvo no topo.
                SpawnForestMushroomCluster(p + tangent * 1.75f, rng, archRoot, cyanBias: 0.55f);
                if (rng.NextDouble() < 0.80)
                    PlacePerchedCrow(p + Vector3.up * 3.18f + tangent * 0.55f, yaw + rng.Next(-35, 36), archRoot);
            }
        }

        void BuildForestCemetery(Transform parent, System.Random rng)
        {
            int area = ForestRitualArea;
            if (area < 0) return;
            var cemetery = new GameObject("Cemitério do Círculo das Almas").transform;
            cemetery.SetParent(parent, false);
            Vector3 center = ZoneCenter(area);
            Vector3 At(float x, float z) => center + new Vector3(x, 0f, z);
            GameObject Prop(string key, float x, float z, float height, float yaw, float width)
                => Model(key, At(x, z), cemetery, height, yaw, maxFootprint: width);

            Vector3 arch = center + CemeteryArch;
            ForestModule("arco_pedra", arch, cemetery, new Vector3(3.35f, 3.38f, .95f), 22f);
            Model("bits/lantern_hanging", arch + Vector3.up * 1.94f, cemetery, .63f, 22f, maxFootprint: .60f);
            var archGlow = Glow(arch + new Vector3(0f, 1.72f, -.43f), Ink("FF9B3D"), 9f, 6f);
            archGlow.intensity = 6f; // valor exato pedido para o arco
            PocketDungeon.Art.TorchFlicker.Add(archGlow);
            RegisterForestLightZone(arch, 5f);
            PlacePerchedCrow(arch + new Vector3(.68f, 3.05f, .02f), 220f, cemetery);

            var ironwork = new GameObject("Grade de ferro do cemitério").transform;
            ironwork.SetParent(cemetery, false);
            // The fence meets the arch's stone jambs and the entrance remains open.
            Vector3[] west = CemeteryWestFence.Select(p => center + p).ToArray();
            Vector3[] east = CemeteryEastFence.Select(p => center + p).ToArray();
            BuildForestFenceRun(west, ironwork);
            BuildForestFenceRun(east, ironwork);

            Vector3 cryptSite = At(-10.45f, 8.45f);
            var crypt = ForestModule("mausoleu", cryptSite, cemetery, new Vector3(2.65f, 3.52f, 2.5f), 174f);
            if (crypt)
            {
                Prop("forest/raiz_alvenaria", -11.42f, 9.05f, 2.15f, 174f, 1.9f);
                AddForestWall(cryptSite, 174f, new Vector3(2.55f, 2.5f, 2.45f));
            }
            Prop("bits/candle_melted", -11.26f, 7.0f, .29f, 0f, .32f);
            Prop("bits/candle_melted", -9.60f, 7.0f, .32f, 45f, .32f);
            Glow(At(-10.45f, 7.05f) + Vector3.up * .65f, Ink("FFAF66"), 3.2f, .95f);

            Prop("forest/mureta", -5.85f, 4.55f, 1.00f, 55f, 1.90f);
            Prop("forest/carroca", -6.4f, 1.10f, 1.04f, 111f, 2.0f);
            Prop("dungeon/barrel_large", -7.05f, 1.92f, .70f, 12f, .75f);
            Prop("bits/bone_B", -9.15f, -.1f, .20f, 65f, .62f);
            Prop("bits/bone_A", -8.5f, -.45f, .20f, 10f, .60f);

            Prop("bits/gravestone", 3.2f, 8.5f, 1.04f, 163f, .84f);
            Prop("bits/gravemarker_A", 6.1f, 9.5f, .86f, 180f, .66f);
            Prop("bits/grave_A_destroyed", 9.7f, 8.7f, .63f, 200f, 1.25f);
            Prop("bits/bench_decorated", 9.45f, 10.15f, .78f, 165f, 1.64f);
            Prop("polytope/PT_Generic_Rock_01", 8.6f, -4.6f, 1.2f, 42f, 1.9f);
            Prop("dungeon/barrel_large", 7.1f, -4.3f, .71f, 33f, .76f);
            Prop("dungeon/barrel_large", 7.9f, -5.65f, .69f, 63f, .76f);
            Prop("bits/post_lantern", 10.1f, 1.1f, 2.1f, 220f, .8f);
            Glow(At(10.1f, 1.1f) + Vector3.up * 1.59f, Ink("FFAC61"), 5.1f, 1.75f);

            foreach (var (x, z, size, yaw) in new[]
            {
                (-12.7f, 5.85f, 6.4f, 135f), (-.7f, 8.6f, 5.5f, 220f),
                (10.9f, 3.0f, 6.0f, 28f), (11.45f, 9.0f, 5.7f, 62f),
                (-9.6f, -4.4f, 5.8f, 82f)
            })
            {
                var tree = Prop("forest/arvore_morta", x, z, size, yaw, 5.8f);
                if (tree)
                {
                    AddForestWall(At(x, z), 0f, new Vector3(.82f, 2.2f, .82f));
                }
                Prop("forest/raiz_rasteira", x, z, .42f, yaw, 3.65f);
                Prop("forest/tapete_musgo", x + .42f, z - .64f, .08f, yaw, 2.4f);
                for (int i = 0; i < 3; i++)
                {
                    float angle = (yaw + i * 118f) * Mathf.Deg2Rad;
                    Prop(i == 0 ? "forest/moita_seca" : "forest/samambaia",
                        x + Mathf.Cos(angle) * 1.15f, z + Mathf.Sin(angle) * 1.15f,
                        .41f + .1f * i, yaw + i * 70f, .92f);
                }
            }

            SpawnForestMushroomCluster(At(-.9f, 7.8f), rng, cemetery, cyanBias: 1f);
            SpawnForestMushroomCluster(At(10.15f, 2.45f), rng, cemetery, cyanBias: 1f);
            SpawnForestMushroomCluster(At(-11.2f, 5.95f), rng, cemetery, cyanBias: 0f);
            PlaceDecal("decal_floresta_poca", At(4.35f, -.6f) + Vector3.up * .019f, 2.55f, 20f,
                new Color(.43f, .65f, .69f, .78f), cemetery);
            PlaceDecal("decal_floresta_poca", At(-10.1f, 2.7f) + Vector3.up * .019f, 2.75f, 115f,
                new Color(.43f, .65f, .69f, .73f), cemetery);
            foreach (var (x, z, yaw) in new[] { (-5.8f, -2.9f, 10f), (-7.0f, -5.1f, 90f),
                (-3.5f, -6.3f, 130f), (6.0f, -3.6f, 42f), (9.55f, -3.2f, 86f) })
            {
                var scrub = Prop("polytope/PT_Generic_Shrub_01_dead", x, z, .66f, yaw, 1.34f);
                if (scrub) TintRenderers(scrub, Ink("625145"));
                var grass = Prop("polytope/PT_Grass_02", x + .43f, z - .34f, .35f, yaw, .8f);
                if (grass) ApplyKitCamaleao(grass, KitPart.Vegetacao, Ink("4E7A3C"));
            }
            Prop("polytope/PT_Generic_Shrub_01_dead", 7.6f, -.95f, .57f, 105f, 1.38f);

            BuildCemeterySetDressing(cemetery, center, rng);
        }

        // Regra de clusters (nunca prop isolado): base da grade/muros, base das árvores e os dois cantos de baixo.
        void BuildCemeterySetDressing(Transform cemetery, Vector3 center, System.Random rng)
        {
            var dressing = new GameObject("SetDressingClusters").transform;
            dressing.SetParent(cemetery, false);
            Vector3 At(float x, float z) => center + new Vector3(x, 0f, z);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            bool Clear(Vector3 local, float pathGap) =>
                CemeteryPathDistance(local) >= pathGap &&
                Distance(local, CemeteryWestCircle) >= 3.05f && Distance(local, CemeteryEastCircle) >= 3.05f &&
                Distance(local, CemeteryArch) >= 1.9f;

            GameObject Put(string key, Vector3 local, float height, float width, Color? tint = null)
            {
                var go = Model(key, center + local, dressing, height, rng.Next(360), maxFootprint: width);
                if (!go) return null;
                // Kit Camaleão: tinta troca o matiz sem escurecer; pedras/restos ganham musgo por cima.
                ApplyKitCamaleao(go, KitPartOf(key), tint);
                DisableShadows(go);
                return go;
            }

            // Cluster misto: samambaia + arbusto seco + 2 pedras pequenas.
            void WallCluster(Vector3 local, Vector3 along, Vector3 outward)
            {
                Put("forest/samambaia", local + along * R(-.25f, .05f), R(.72f, .88f), 1.4f, Ink("6FB04A"));
                Put("forest/moita_seca", local + along * R(.45f, .7f) + outward * .12f, R(.62f, .78f), 1.2f, Ink("8A7058"));
                Put("bits/Stone_Chunks_Small", local + along * R(-.8f, -.55f) + outward * .25f, R(.22f, .3f), .55f);
                Put(rng.Next(2) == 0 ? "hex/rock_single_A" : "hex/rock_single_C",
                    local + along * R(.05f, .3f) + outward * .42f, R(.24f, .32f), .5f);
            }

            // 1) Base da grade/mureta: a cada ~2.5 m, encostado no lado visível (voltado para o pátio).
            int wallClusters = 0;
            foreach (var run in new[] { CemeteryWestFence, CemeteryEastFence })
                for (int i = 1; i < run.Length; i++)
                {
                    Vector3 a = run[i - 1], b = run[i];
                    Vector3 along = (b - a).normalized;
                    Vector3 normal = new Vector3(-along.z, 0f, along.x);
                    Vector3 mid = (a + b) * .5f;
                    if (Vector3.Dot(-mid, normal) < 0f) normal = -normal; // lado voltado ao centro da área
                    float length = Vector3.Distance(a, b);
                    int count = Mathf.Max(1, Mathf.CeilToInt(length / 2.6f));
                    for (int k = 0; k < count; k++)
                    {
                        Vector3 local = Vector3.Lerp(a, b, (k + .5f) / count) + normal * .58f;
                        if (!Clear(local, 1.35f)) continue;
                        WallCluster(local, along, normal);
                        wallClusters++;
                    }
                }
            // Mureta solta junto à carroça.
            {
                Vector3 along = Quaternion.Euler(0f, 55f, 0f) * Vector3.right;
                Vector3 normal = new Vector3(-along.z, 0f, along.x);
                if (Vector3.Dot(-new Vector3(-5.85f, 0f, 4.55f), normal) < 0f) normal = -normal;
                Vector3 local = new Vector3(-5.85f, 0f, 4.55f) + normal * .62f;
                if (Clear(local, 1.2f)) { WallCluster(local, along, normal); wallClusters++; }
            }

            // 2) Base das árvores: cogumelos bioluminescentes (ciano/roxo alternados) + tufo de musgo/samambaia na raiz.
            int treeIndex = 0;
            foreach (var (x, z) in new[] { (-12.7f, 5.85f), (-.7f, 8.6f), (10.9f, 3.0f), (11.45f, 9.0f), (-9.6f, -4.4f) })
            {
                Vector3 trunk = new Vector3(x, 0f, z);
                Vector3 toward = (-trunk).normalized; // raiz do lado que a câmera/pátio vê
                Vector3 side = new Vector3(-toward.z, 0f, toward.x);
                SpawnForestMushroomCluster(center + trunk + toward * .62f + side * .38f, rng, dressing,
                    cyanBias: treeIndex % 2 == 0 ? 1f : 0f, scale: 1.6f, forceGlow: true);
                Put("forest/tapete_musgo", trunk + toward * .48f - side * .3f, .1f, 1.5f, Ink("5E8F48"));
                Put("forest/samambaia", trunk + toward * .6f - side * .6f, R(.68f, .8f), 1.3f, Ink("6FB04A"));
                treeIndex++;
            }

            // 3) Canto inferior esquerdo (carroça/barril/muro): crânio + ossos, 2 arbustos secos e 1 raiz caída.
            Put("bits/skull_candle", new Vector3(-7.85f, 0f, 1.05f), .5f, .55f);
            Put("bits/bone_C", new Vector3(-7.4f, 0f, .65f), .2f, .55f);
            Put("polytope/PT_Generic_Shrub_01_dead", new Vector3(-8.55f, 0f, 1.25f), .85f, 1.35f, Ink("8A7058"));
            Put("forest/moita_seca", new Vector3(-5.55f, 0f, .35f), .75f, 1.25f, Ink("8A7058"));
            var fallenRoot = Model("forest/raiz_rasteira", At(-7.3f, -.15f), dressing, .42f, 18f, maxFootprint: 2.4f);
            if (fallenRoot) { ApplyKitCamaleao(fallenRoot, KitPart.Resto, Ink("7A5A40")); DisableShadows(fallenRoot); }

            // 4) Canto inferior direito (barris): 3 rochas angulares + samambaias + 1 tocha de pé.
            foreach (var (key, x, z, h, w) in new[] { ("hex/rock_single_B", 6.05f, -5.35f, .78f, 1.0f),
                         ("hex/rock_single_D", 8.95f, -6.25f, .6f, .85f), ("hex/rock_single_E", 6.6f, -6.4f, .45f, .65f) })
                Put(key, new Vector3(x, 0f, z), h, w);
            Put("forest/samambaia", new Vector3(6.75f, 0f, -4.75f), .78f, 1.3f, Ink("6FB04A"));
            Put("forest/samambaia", new Vector3(8.4f, 0f, -6.95f), .7f, 1.2f, Ink("6FB04A"));
            Put("forest/samambaia", new Vector3(9.4f, 0f, -5.0f), .66f, 1.15f, Ink("6FB04A"));
            Vector3 torchSpot = At(5.55f, -6.05f);
            PostLight("dungeon/torch_lit", torchSpot, dressing, 1.95f);
            RegisterForestLightZone(torchSpot, 4.2f);

            Debug.Log($"POCKET SETDRESSING floresta: muro={wallClusters} arvores={treeIndex}");
        }

        static KitPart KitPartOf(string key) =>
            System.Text.RegularExpressions.Regex.IsMatch(key, "samambaia|moita|Shrub|Grass|musgo|fern", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? KitPart.Vegetacao
            : System.Text.RegularExpressions.Regex.IsMatch(key, "rock|Stone", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? KitPart.Rocha : KitPart.Resto;

        void BuildForestFenceRun(Vector3[] posts, Transform parent)
        {
            for (int i = 0; i < posts.Length; i++)
            {
                Vector3 post = posts[i];
                Model("bits/fence_pillar", post, parent, 1.75f, 0f, maxFootprint: .76f);
                if (i == 0) continue;
                Vector3 previous = posts[i - 1];
                Vector3 along = (post - previous).normalized;
                float length = Vector3.Distance(post, previous);
                Vector3 mid = (post + previous) * .5f;
                float yaw = Mathf.Atan2(-along.z, along.x) * Mathf.Rad2Deg;
                AddForestWall(mid, yaw, new Vector3(length + .26f, 1.76f, .55f));
                BuildForestMasonryFence(mid, length, yaw, parent);
            }
        }

        void BuildForestMasonryFence(Vector3 center, float length, float yaw, Transform parent, bool low = false)
        {
            float wallHeight = low ? .43f : .59f;
            float ironHeight = low ? .77f : 1.16f;
            var wall = ForestModule("mureta", center - Vector3.up * .035f, parent,
                new Vector3(length + .10f, wallHeight + .035f, .60f), yaw);
            if (wall) wall.name = "Mureta da grade";

            // The stone coping bridges the irregular top of the masonry and seats each upright.
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 At(float x, float y, float z) => center + rotation * new Vector3(x, y, z);
            void Prism(MacroMesh mesh, float x, float bottom, float top,
                float lengthX, float depth, float tipX, float tipZ)
            {
                Vector3 a = At(x - lengthX / 2, bottom, -depth / 2);
                Vector3 b = At(x - lengthX / 2, bottom,  depth / 2);
                Vector3 c = At(x + lengthX / 2, bottom,  depth / 2);
                Vector3 d = At(x + lengthX / 2, bottom, -depth / 2);
                Vector3 e = At(x - tipX / 2, top, -tipZ / 2);
                Vector3 f = At(x - tipX / 2, top,  tipZ / 2);
                Vector3 g = At(x + tipX / 2, top,  tipZ / 2);
                Vector3 h = At(x + tipX / 2, top, -tipZ / 2);
                mesh.Face(e, f, g, h);
                mesh.Face(d, c, b, a);
                mesh.Face(a, b, f, e);
                mesh.Face(b, c, g, f);
                mesh.Face(c, d, h, g);
                mesh.Face(d, a, e, h);
            }

            var coping = new MacroMesh();
            Prism(coping, 0f, wallHeight - .10f, wallHeight, length + .11f, .66f, length + .08f, .59f);
            PublishMacro(coping, "Capeamento de pedra", MaterialFor(Ink("716B61")), parent);

            var iron = new MacroMesh();
            foreach (float height in new[] { .26f, .73f })
            {
                float rail = wallHeight + ironHeight * height;
                Prism(iron, 0f, rail - .039f, rail + .039f, length + .07f, .092f, length + .07f, .092f);
            }

            int bars = Mathf.Max(2, Mathf.RoundToInt(length / .29f));
            for (int i = 0; i < bars; i++)
            {
                float x = length * ((i + .5f) / bars - .5f);
                float top = wallHeight + ironHeight;
                Prism(iron, x, wallHeight - .04f, top - .16f, .057f, .072f, .057f, .072f);
                Prism(iron, x, top - .17f, top - .11f, .057f, .072f, .111f, .116f);
                Prism(iron, x, top - .11f, top, .111f, .116f, .008f, .008f);
            }
            PublishMacro(iron, "Barras de ferro 3D", MaterialFor(Ink("323538")), parent);
        }

        void AddForestWall(Vector3 origin, float yaw, Vector3 size)
        {
            var inverse = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f));
            forestWalls.Add((origin, inverse, new Bounds(Vector3.up * size.y * .5f, size)));
        }

        void BuildForestEdgeClusters(Transform parent, List<Vector3> circleCenters, System.Random rng)
        {
            var propRoot = new GameObject("ClustersFloresta").transform;
            propRoot.SetParent(parent, false);

            foreach (var t in book.cells)
            {
                if (t.area == ForestRitualArea || t.c != "." || t.bridge) continue;
                Vector3 center = board.Center(t);
                if (circleCenters.Any(c => Distance(c, center) < 3.2f)) continue;

                Vector2Int wallDir = Vector2Int.zero;
                foreach (var d in Board.Directions)
                {
                    if (!board.Connected(t.Key, t.Key + d))
                    {
                        wallDir = d;
                        if (d != South) break;
                    }
                }
                if (wallDir == Vector2Int.zero) continue;

                Vector3 outVec = new Vector3(wallDir.x, 0f, wallDir.y);
                Vector3 sideVec = new Vector3(-outVec.z, 0f, outVec.x);
                Vector3 edgeSpot = center + outVec * 1.48f + sideVec * ((float)(rng.NextDouble() - 0.5) * 1.0f);
                float yaw = Facing(-outVec) + rng.Next(-20, 21);

                double roll = rng.NextDouble();
                if (roll < 0.18 && book.areas[t.area].key == "sala2")
                {
                    // Cluster de cemitério junto à cerca: 1-2 lápides inclinadas + tufo seco.
                    string grave = rng.Next(4) switch
                    {
                        0 => "bits/grave_A",
                        1 => "bits/grave_A_destroyed",
                        2 => "bits/grave_B",
                        _ => "bits/gravestone"
                    };
                    var g = Model(grave, edgeSpot, propRoot, 0.95f + (float)rng.NextDouble() * 0.35f, yaw, maxFootprint: 0.95f);
                    if (g) g.transform.rotation *= Quaternion.Euler(rng.Next(-9, 10), 0f, rng.Next(-9, 10));
                    Model("polytope/PT_Generic_Shrub_01_dead", edgeSpot + sideVec * 0.65f, propRoot, 0.58f, rng.Next(360), maxFootprint: 0.85f);
                }
                else if (roll >= 0.18 && roll < 0.28 && book.areas[t.area].key is "inicio" or "bau" or "jaulas")
                {
                    // Carroça de madeira + barril ou barris + rocha facetada (como nos cantos da referência).
                    if (rng.NextDouble() < 0.42)
                    {
                        Model("hex/wheelbarrow", edgeSpot - outVec * 0.18f, propRoot, 0.98f, yaw + 35f, maxFootprint: 1.35f);
                        Model("dungeon/barrel_large", edgeSpot + sideVec * 0.85f, propRoot, 0.78f, rng.Next(360), maxFootprint: 0.82f);
                    }
                    else
                    {
                        Model("dungeon/barrel_large", edgeSpot, propRoot, 0.82f, rng.Next(360), maxFootprint: 0.88f);
                        Model("polytope/PT_Generic_Rock_01", edgeSpot + sideVec * 0.85f, propRoot, 0.92f + (float)rng.NextDouble() * 0.35f, rng.Next(360), maxFootprint: 1.25f);
                    }
                }
                else if (roll >= 0.28 && roll < 0.42 && book.areas[t.area].key is "hub" or "fosso" or "mini")
                {
                    // Pequenos cogumelos bioluminescentes azuis/roxos agrupados na base da cerca/árvore.
                    SpawnForestMushroomCluster(edgeSpot - outVec * 0.28f + sideVec * 0.25f, rng, propRoot, cyanBias: 0.62f);
                }
                else if (roll >= 0.42 && roll < 0.52 && book.areas[t.area].key is "sala1" or "sala2" or "mini")
                {
                    // Banco de cemitério ou crânio + ossinhos em escala natural pequena.
                    if (rng.NextDouble() < 0.45)
                        Model("bits/bench_decorated", edgeSpot - outVec * 0.15f, propRoot, 0.95f, yaw, maxFootprint: 1.45f);
                    else
                    {
                        Model("bits/bone_A", edgeSpot - outVec * 0.35f, propRoot, 0.24f, rng.Next(360), maxFootprint: 0.42f);
                        Model("bits/bone_B", edgeSpot - outVec * 0.30f + sideVec * 0.35f, propRoot, 0.22f, rng.Next(360), maxFootprint: 0.38f);
                    }
                }
                else if (roll >= 0.52 && roll < 0.58 && wallDir != South && book.areas[t.area].key is "inicio" or "sala2" or "jaulas")
                {
                    // Tocha de ferro quente contrastando com o azul dos círculos.
                    Vector3 lightSpot = edgeSpot - outVec * 0.18f;
                    PostLight("dungeon/torch_lit", lightSpot, propRoot, 1.95f);
                    RegisterForestLightZone(lightSpot, 4.2f);
                }
            }
        }

        void SpawnForestMushroomCluster(Vector3 basePos, System.Random rng, Transform parent, float cyanBias, float scale = 1f, bool forceGlow = false)
        {
            bool cyan = rng.NextDouble() < cyanBias;
            Color glowCol = cyan ? Ink("42E4FF") : Ink("A864FF");
            int count = rng.Next(3, 5);
            for (int k = 0; k < count; k++)
            {
                float r = (k == 0 ? 0f : 0.18f + (float)rng.NextDouble() * 0.34f) * scale;
                float a = (float)(rng.NextDouble() * Math.PI * 2.0);
                Vector3 p = basePos + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                string key = k == 0 && rng.NextDouble() < 0.35 ? "worlds/night_shrooms" : "polytope/PT_Caesars_Mushroom_01";
                var mush = Model(key, p, parent, (k == 0 ? 0.36f : 0.20f + (float)rng.NextDouble() * 0.14f) * scale, rng.Next(360), maxFootprint: 0.45f * scale);
                if (mush)
                {
                    var block = new MaterialPropertyBlock();
                    foreach (var rend in mush.GetComponentsInChildren<Renderer>())
                    {
                        rend.GetPropertyBlock(block);
                        block.SetColor("_BaseColor", glowCol * 1.45f);
                        rend.SetPropertyBlock(block);
                        rend.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
            if (forceGlow || rng.NextDouble() < 0.25)
                Glow(basePos + Vector3.up * 0.35f, glowCol, 3.2f, 1.15f, castShadows: false);
        }

        // Vinhetas sutis nos cantos de cada área e corvos pousados.
        void BuildForestStoryVignettes(Transform parent, System.Random rng)
        {
            var storyRoot = new GameObject("NarrativaFloresta").transform;
            storyRoot.SetParent(parent, false);

            foreach (var kv in constructionColliders)
            {
                Vector3 c = kv.Value.center;
                c.y = board.Height(c.x, c.z);
                if (c.y < -50f) continue;

                Model("bits/candle_melted", c + new Vector3(-1.05f, 0f, -1.25f), storyRoot, 0.32f, rng.Next(360), maxFootprint: 0.36f);
                SpawnForestMushroomCluster(c + new Vector3(1.25f, 0f, -0.95f), rng, storyRoot, cyanBias: 0.5f);
                if (rng.NextDouble() < 0.75)
                    PlacePerchedCrow(c + new Vector3(0.45f, kv.Value.size.y + 0.12f, -0.35f), rng.Next(360), storyRoot);
            }
        }

        void PlacePerchedCrow(Vector3 pos, float yaw, Transform parent)
        {
            if (Model("forest/corvo", pos, parent, .32f, yaw, maxFootprint: .46f)) return;
            if (!forestCrowMat)
            {
                forestCrowMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CorvoFloresta" };
                forestCrowMat.SetColor("_BaseColor", Ink("14171D"));
                forestCrowMat.SetFloat("_Smoothness", 0.38f);
                forestCrowMat.enableInstancing = true;
            }
            var crow = new GameObject("CorvoPousado").transform;
            crow.SetParent(parent, false);
            crow.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            void Part(PrimitiveType type, Vector3 lp, Vector3 ls, Vector3 rot)
            {
                var go = GameObject.CreatePrimitive(type);
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(crow, false);
                go.transform.localPosition = lp;
                go.transform.localScale = ls;
                go.transform.localEulerAngles = rot;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = forestCrowMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Part(PrimitiveType.Sphere, new Vector3(0f, 0.16f, 0f), new Vector3(0.20f, 0.22f, 0.34f), new Vector3(18f, 0f, 0f));
            Part(PrimitiveType.Sphere, new Vector3(0f, 0.30f, 0.14f), new Vector3(0.14f, 0.14f, 0.16f), Vector3.zero);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.29f, 0.25f), new Vector3(0.04f, 0.04f, 0.11f), new Vector3(12f, 0f, 0f));
            Part(PrimitiveType.Cube, new Vector3(0f, 0.10f, -0.22f), new Vector3(0.14f, 0.03f, 0.22f), new Vector3(-22f, 0f, 0f));
        }

        // Névoa rasteira bem sutil (espíritos brilhantes ficam concentrados apenas nos círculos rúnicos!).
        void BuildForestVfx()
        {
            var fx = new GameObject("VFXFlorestaAmaldicoada").transform;
            fx.SetParent(world, false);

            for (int i = 0; i < book.areas.Length; i++)
            {
                Vector3 c = ZoneCenter(i);
                var mist = PocketFx.Make("NevoaRasteira_" + i, fx, c + Vector3.up * 0.35f, false);
                var main = mist.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
                main.startSize = new ParticleSystem.MinMaxCurve(4.2f, 6.8f);
                main.startColor = new Color(0.36f, 0.46f, 0.56f, 0.075f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 6;
                main.prewarm = true;
                var emission = mist.emission; emission.rateOverTime = 0.6f;
                var shape = mist.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(12f, 0.25f, 12f);
                var color = mist.colorOverLifetime; color.enabled = true; color.color = PocketFx.Fade(Color.white, 1f, 0.25f, 0.7f);
                var rot = mist.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                mist.Play();
            }
        }

        void SpawnSpectralWisps(Vector3 origin, Transform parent, float radius, int maxParticles)
        {
            var ps = PocketFx.Make("EspiritosFloresta", parent, origin, true, PocketFx.Spark());
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.38f, 0.90f, 1.0f, 0.85f), new Color(0.68f, 0.48f, 1.0f, 0.80f));
            main.maxParticles = maxParticles;
            main.prewarm = true;
            var emission = ps.emission; emission.rateOverTime = maxParticles * 0.32f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = radius;
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            vel.y = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = PocketFx.Fade(Color.white, 1f, 0.22f, 0.76f);
            ps.Play();
        }

        static void DisableShadows(GameObject go)
        {
            if (!go) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
