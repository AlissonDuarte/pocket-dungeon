using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    public enum GroundClass { Wilderness, Path, Ruin }

    /// <summary>
    /// Contratos de layout por bioma (dados, nao codigo por mapa):
    /// 1) Biome Ground Ratio: cada celula 4x4 m vira Wilderness / Path / Ruin (proporcao no FloorPreset).
    /// 2) Stamps: estrutura nunca sai sozinha (portao = alas de muro + entulho + vegetacao, so em socket valido).
    /// 3) Densidade em 3 camadas: Macro (moldura da borda), Meso (1 cluster por bloco 8x8 m de mata), Micro (scatter sem colisor).
    /// O MapLayoutValidator confere tudo depois da geracao.
    /// </summary>
    public sealed partial class PocketGame
    {
        sealed class MapStamp
        {
            public string kind;
            public Vector3 position;
            public int gate = -1;
            public int wings;
            public bool socketOk;
            public bool architectural;
        }

        readonly Dictionary<Vector2Int, GroundClass> groundClasses = new();
        readonly List<Vector2Int> groundPathTargets = new();
        readonly List<MapStamp> mapStamps = new();
        readonly HashSet<(Vector2Int, Vector2Int)> stampCoveredEdges = new();
        readonly HashSet<(Vector2Int, Vector2Int)> visibleLockEdges = new();
        readonly HashSet<(Vector2Int, Vector2Int)> framedBorderEdges = new();
        readonly Dictionary<Vector2Int, string> mesoBlocks = new(); // bloco -> "cluster" ou motivo da isencao
        readonly List<Vector3> mesoClusterSpots = new();
        int microScatterCount;
        Vector2Int groundStart;

        bool UsesMapContracts => book != null && Contract?.ground != null;

        static (Vector2Int, Vector2Int) EdgeKey(Vector2Int a, Vector2Int b) =>
            a.x < b.x || (a.x == b.x && a.y < b.y) ? (a, b) : (b, a);

        void ClearMapContracts()
        {
            groundClasses.Clear(); groundPathTargets.Clear(); mapStamps.Clear();
            stampCoveredEdges.Clear(); visibleLockEdges.Clear(); framedBorderEdges.Clear();
            mesoBlocks.Clear(); mesoClusterSpots.Clear(); microScatterCount = 0;
        }

        bool GroundWalkable(Tile t) => t != null && t.c != "o" && !t.bridge;

        GroundClass GroundOf(Vector2Int key) =>
            groundClasses.TryGetValue(key, out var c) ? c : GroundClass.Wilderness;

        // ---------------------------------------------------------------- 1) Biome Ground Ratio
        void ClassifyGround()
        {
            if (!UsesMapContracts) return;
            var contract = Contract;
            var ratio = contract.ground;
            var walk = book.cells.Where(GroundWalkable).ToList();
            foreach (var t in walk) groundClasses[t.Key] = GroundClass.Wilderness;

            // Ruin: so onde existe construcao real (areas/ancoras do contrato, celulas "R", portoes).
            void Ruin(Vector2Int key) { if (board.Tiles.TryGetValue(key, out var t) && GroundWalkable(t) && !BlocksDressing(t)) groundClasses[key] = GroundClass.Ruin; }
            var ruinAreas = contract.ruinAreas.Select(k => System.Array.FindIndex(book.areas, a => a.key == k)).Where(i => i >= 0).ToHashSet();
            foreach (var t in walk)
            {
                if (ruinAreas.Contains(t.area)) Ruin(t.Key);
                if (t.c == "R") for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) Ruin(t.Key + new Vector2Int(x, z));
            }
            foreach (var (key, sqr) in contract.ruinAnchors)
            {
                int area = System.Array.FindIndex(book.areas, a => a.key == key);
                if (area < 0) continue;
                var anchor = book.areas[area].anchor.Key;
                foreach (var t in walk.Where(t => t.area == area && (t.Key - anchor).sqrMagnitude <= sqr)) Ruin(t.Key);
            }
            foreach (var link in book.joins.Where(l => l.gate >= 0)) { Ruin(link.a.Key); Ruin(link.b.Key); }

            // Path: rede minima que liga a entrada, as quests, os portoes e o chefe/tesouro.
            int start = System.Array.FindIndex(book.areas, a => a.type == "inicio");
            groundStart = book.areas[Mathf.Max(0, start)].entry.Key;
            var targets = new List<Vector2Int>();
            foreach (var q in book.quests ?? new Quest[0])
                foreach (int i in new[] { q.source, q.pedestal })
                    if (i >= 0 && i < book.areas.Length) targets.Add(book.areas[i].anchor.Key);
            foreach (var link in book.joins.Where(l => l.gate >= 0)) { targets.Add(link.a.Key); targets.Add(link.b.Key); }
            for (int i = 0; i < book.areas.Length; i++)
                if (book.areas[i].type is "chefe" or "tesouro" or "mini") targets.Add(book.areas[i].anchor.Key);
            targets = targets.Distinct().Where(k => board.Tiles.TryGetValue(k, out var t) && GroundWalkable(t)).ToList();
            groundPathTargets.AddRange(targets);

            var tree = new HashSet<Vector2Int> { groundStart };
            var pending = new HashSet<Vector2Int>(targets);
            pending.Remove(groundStart);
            while (pending.Count > 0)
            {
                // BFS a partir de toda a rede atual ate o alvo mais proximo.
                var parent = new Dictionary<Vector2Int, Vector2Int>();
                var queue = new Queue<Vector2Int>();
                foreach (var k in tree) { parent[k] = k; queue.Enqueue(k); }
                Vector2Int? hit = null;
                if (contract.hazardCells.Length > 0)
                {
                    // Com agua/lava: Dijkstra que prefere chao seco (custo 6 por celula de perigo).
                    var cost = new Dictionary<Vector2Int, int>();
                    var open = new SortedSet<(int c, int x, int y)>();
                    foreach (var k in tree) { cost[k] = 0; open.Add((0, k.x, k.y)); }
                    while (open.Count > 0)
                    {
                        var top = open.Min; open.Remove(top);
                        var cur = new Vector2Int(top.x, top.y);
                        if (top.c > cost[cur]) continue;
                        if (pending.Contains(cur)) { hit = cur; break; }
                        foreach (var d in Board.Directions)
                        {
                            var next = cur + d;
                            if (!board.Tiles.TryGetValue(next, out var nt) || !(GroundWalkable(nt) || nt.bridge) || !board.Connected(cur, next)) continue;
                            int nc = top.c + (IsHazardCell(nt) ? 6 : 1);
                            if (cost.TryGetValue(next, out var old) && old <= nc) continue;
                            cost[next] = nc; parent[next] = cur; open.Add((nc, next.x, next.y));
                        }
                    }
                    queue.Clear();
                }
                while (queue.Count > 0 && hit == null)
                {
                    var cur = queue.Dequeue();
                    foreach (var d in Board.Directions)
                    {
                        var next = cur + d;
                        if (parent.ContainsKey(next) || !board.Tiles.TryGetValue(next, out var nt) || !GroundWalkable(nt) ||
                            !board.Connected(cur, next)) continue;
                        parent[next] = cur;
                        if (pending.Contains(next)) { hit = next; break; }
                        queue.Enqueue(next);
                    }
                }
                if (hit == null) { Debug.LogWarning("POCKET GROUND alvos sem rota: " + pending.Count); break; }
                for (var k = hit.Value; !tree.Contains(k); k = parent[k]) tree.Add(k);
                pending.Remove(hit.Value);
            }
            foreach (var k in tree)
                if (groundClasses.ContainsKey(k) && GroundOf(k) != GroundClass.Ruin) groundClasses[k] = GroundClass.Path;

            // Alarga a trilha (vizinhos mais "encaixados" primeiro) ate a meta do preset.
            int total = walk.Count;
            int goal = Mathf.RoundToInt(total * ratio.pathTarget);
            int Count(GroundClass c) => groundClasses.Values.Count(v => v == c);
            int guard = 0;
            while (Count(GroundClass.Path) < goal && guard++ < 24)
            {
                var ring = walk.Where(t => GroundOf(t.Key) == GroundClass.Wilderness && !BlocksDressing(t) &&
                        Board.Directions.Any(d => GroundOf(t.Key + d) == GroundClass.Path && board.Connected(t.Key, t.Key + d)))
                    .OrderByDescending(t => Board.Directions.Count(d => GroundOf(t.Key + d) != GroundClass.Wilderness))
                    .ThenBy(t => (t.x * 73856093) ^ (t.z * 19349663))
                    .ToList();
                Debug.Log($"POCKET GROUND anel={guard} candidatos={ring.Count} trilha={Count(GroundClass.Path)}/{goal}");
                if (ring.Count == 0) break;
                foreach (var t in ring)
                {
                    if (Count(GroundClass.Path) >= goal) break;
                    groundClasses[t.Key] = GroundClass.Path;
                }
            }
            Debug.Log($"POCKET GROUND wilderness={Count(GroundClass.Wilderness)} path={Count(GroundClass.Path)} ruin={Count(GroundClass.Ruin)} total={total}");
        }

        /// <summary>Peso de pedra por vertice: Wilderness 0, Path .85, Ruin 1 (bilinear entre centros de celula).</summary>
        float GroundStoneWeight(Vector3 position)
        {
            float x = position.x / Board.Cell, z = position.z / Board.Cell;
            int left = Mathf.FloorToInt(x), bottom = Mathf.FloorToInt(z);
            float W(int a, int b) => groundClasses.TryGetValue(new Vector2Int(a, b), out var c)
                ? c == GroundClass.Ruin ? 1f : c == GroundClass.Path ? .85f : 0f : 0f;
            return Mathf.Lerp(Mathf.Lerp(W(left, bottom), W(left + 1, bottom), x - left),
                Mathf.Lerp(W(left, bottom + 1), W(left + 1, bottom + 1), x - left), z - bottom);
        }

        // ---------------------------------------------------------------- 2) Stamps
        bool IsSeamEdge(Vector2Int a, Vector2Int b, int gate)
        {
            var link = book.joins.FirstOrDefault(l => EdgeKey(l.a.Key, l.b.Key) == EdgeKey(a, b));
            return link != null && (link.gate == gate || (link.locks != null && link.locks.Contains(gate)));
        }

        bool IsSolidEdge(Vector2Int a, Vector2Int b)
        {
            bool ha = board.Tiles.TryGetValue(a, out var ta), hb = board.Tiles.TryGetValue(b, out var tb);
            if (!ha && !hb) return false;
            if (!ha || !hb) return true;
            return ta.c == "o" || tb.c == "o" || !board.Connected(a, b);
        }

        /// <summary>
        /// Stamp_PortaoRuina: portao + 2 alas de muro quebrado + entulho + vegetacao de base.
        /// Socket: cada lado do portao precisa encostar numa aresta fechada (linha do selo, parede, mata ou borda).
        /// Sem socket valido vira Stamp_SeloRaizes (barreira natural, sem arquitetura solta).
        /// Devolve o objeto que fecha a passagem enquanto o selo estiver ativo.
        /// </summary>
        GameObject BuildForestGateStamp(Link link, Vector3 p, Vector3 side, float yaw, Transform root)
        {
            var kit = Contract.gate;
            var A = link.a.Key; var B = link.b.Key;
            var stamp = new MapStamp { kind = "Stamp_PortaoRuina", position = p, gate = link.gate };
            var holder = new GameObject($"Stamp_PortaoRuina_{link.gate}").transform;
            holder.SetParent(root, false);
            var wardWalls = new GameObject($"Stamp_PortaoRuina_{link.gate}_alas").transform;
            wardWalls.SetParent(world, false);
            var rng = new System.Random(7300 + link.gate * 31);
            visibleLockEdges.Add(EdgeKey(A, B));
            stampCoveredEdges.Add(EdgeKey(A, B));

            Vector3 CornerWorld(Vector2Int c2)
            {
                var w = new Vector3(c2.x * Board.Cell * .5f, 0f, c2.y * Board.Cell * .5f);
                w.y = board.Center(link.a).y;
                return w;
            }

            void Rubble(Vector3 at, Transform parent)
            {
                var r = Model(rng.Next(2) == 0 ? kit.rubbleA : kit.rubbleB,
                    at, parent, .45f + (float)rng.NextDouble() * .25f, rng.Next(360), maxFootprint: 1.3f);
                if (r) ApplyKitCamaleao(r, KitPart.Rocha);
                var f = Model(kit.rubbleVeg, at + new Vector3((float)rng.NextDouble() - .5f, 0f, (float)rng.NextDouble() - .5f),
                    parent, .55f, rng.Next(360), maxFootprint: 1.1f);
                if (f) ApplyKitCamaleao(f, KitPart.Vegetacao);
            }

            Vector2Int d = B - A, t = new(-d.y, d.x), m2 = A + B;
            int sides = 0;
            foreach (int sgn in new[] { -1, 1 })
            {
                var corner = m2 + t * sgn;
                var prev = EdgeKey(A, B);
                Vector2Int heading = t * (sgn * 2);
                int segments = 0;
                for (int step = 0; step < 2; step++)
                {
                    // As 4 arestas que tocam este canto (coordenadas dobradas: canto = impar, impar).
                    var cells = new[] {
                        new Vector2Int((corner.x - 1) / 2, (corner.y - 1) / 2), new Vector2Int((corner.x + 1) / 2, (corner.y - 1) / 2),
                        new Vector2Int((corner.x - 1) / 2, (corner.y + 1) / 2), new Vector2Int((corner.x + 1) / 2, (corner.y + 1) / 2) };
                    var edges = new[] { (cells[0], cells[1]), (cells[2], cells[3]), (cells[0], cells[2]), (cells[1], cells[3]) };
                    (Vector2Int, Vector2Int)? best = null; bool bestSeam = false; int bestScore = int.MinValue; Vector2Int bestOther = default;
                    foreach (var (P, Q) in edges)
                    {
                        if (EdgeKey(P, Q) == prev) continue;
                        bool seam = IsSeamEdge(P, Q, link.gate);
                        if (!seam && !IsSolidEdge(P, Q)) continue;
                        Vector2Int em2 = P + Q, et = new(-(Q - P).y, (Q - P).x);
                        var other = em2 + et == corner ? em2 - et : em2 + et;
                        var dir = other - corner;
                        int score = (seam ? 10 : 0) + (dir == heading ? 5 : 0);
                        if (score > bestScore) { bestScore = score; best = (P, Q); bestSeam = seam; bestOther = other; }
                    }
                    if (best == null) break;
                    var (bp, bq) = best.Value;
                    Vector3 c0 = CornerWorld(corner), c1 = CornerWorld(bestOther);
                    Vector3 mid = (c0 + c1) * .5f, segDir = Flat(c1 - c0).normalized;
                    float wallYaw = Facing(segDir) - 90f;
                    if (bestSeam)
                    {
                        // Ala do selo: muro inteiro enquanto o selo vale; ao abrir, sobra o entulho da ponta.
                        var wall = FitModel(kit.wall, mid, wardWalls, kit.wardWallSize, wallYaw);
                        if (wall) { wall.name = "Ala de muro do selo"; ApplyKitCamaleao(wall, KitPart.Rocha); }
                        stampCoveredEdges.Add(EdgeKey(bp, bq));
                        visibleLockEdges.Add(EdgeKey(bp, bq));
                    }
                    else
                    {
                        var wall = FitModel(kit.wall, mid, holder, kit.brokenWallSize, wallYaw);
                        if (wall) { wall.name = "Ala de muro quebrado"; ApplyKitCamaleao(wall, KitPart.Rocha); }
                    }
                    Rubble(c1 + Vector3.up * .01f, holder);
                    segments++;
                    prev = EdgeKey(bp, bq);
                    heading = bestOther - corner;
                    corner = bestOther;
                }
                if (segments > 0) sides++;
            }
            stamp.wings = sides;
            stamp.socketOk = sides == 2;
            if (wardWalls.childCount > 0) macroWards.Add((wardWalls.gameObject, new[] { link.gate }));
            else Destroy(wardWalls.gameObject);

            GameObject barrier;
            if (stamp.socketOk)
            {
                stamp.architectural = true;
                if (link.gate == 9 && kit.archGate9 != null) FitModel(kit.archGate9, p, holder, kit.archGate9Size, yaw);
                else FitModel(kit.arch, p, holder, kit.archSize, yaw);
                barrier = FitModel(kit.barrier, p, world, kit.barrierSize, yaw);
                if (barrier && selectedBook != 5) ApplyKitCamaleao(barrier, KitPart.Resto);
            }
            else
            {
                stamp.kind = "Stamp_SeloRaizes";
                barrier = FitModel(kit.seal, p, world, kit.sealSize, yaw);
                if (barrier) ApplyKitCamaleao(barrier, KitPart.Resto);
            }
            // Vegetacao de base e entulho nos pes do portao (fora do vao de passagem).
            Vector3 across = new Vector3(side.z, 0f, -side.x);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 foot = p + across * (s * 2.55f);
                Rubble(foot + side * .7f, holder);
                var root2 = Model(kit.footRoot, foot - side * .6f, holder, .22f, rng.Next(360), maxFootprint: 1.6f);
                if (root2) ApplyKitCamaleao(root2, KitPart.Resto);
                var bush = Model(kit.footBush, foot + side * .2f, holder, .6f, rng.Next(360), maxFootprint: 1.1f);
                if (bush) ApplyKitCamaleao(bush, KitPart.Vegetacao);
            }
            foreach (var col in holder.GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (var col in wardWalls ? wardWalls.GetComponentsInChildren<Collider>(true) : new Collider[0]) Destroy(col);
            mapStamps.Add(stamp);
            return barrier;
        }

        // ---------------------------------------------------------------- 3) Densidade em 3 camadas
        void BuildForestDensityLayers(Transform parent, List<Vector3> circleCenters, Dictionary<int, Tile> sites)
        {
            if (!UsesMapContracts) return;
            var rng = new System.Random(8811);
            var keepClear = new List<(Vector3 at, float radius)>();
            for (int i = 0; i < book.areas.Length; i++)
            {
                keepClear.Add((ZoneCenter(i), 3.2f));
                keepClear.Add((board.Center(book.areas[i].entry), 2.6f));
            }
            foreach (var c in circleCenters) keepClear.Add((c, 3.4f));
            foreach (var s in sites.Values) keepClear.Add((board.Center(s), 3.8f));
            foreach (var link in book.joins.Where(l => l.gate >= 0))
                keepClear.Add(((board.Center(link.a) + board.Center(link.b)) * .5f, 3.6f));
            foreach (var j in book.jumps) keepClear.Add((ZoneCenter(j.source) + new Vector3(1.45f, 0, -1.45f), 2f));
            bool Clear(Vector3 at, float extra = 0f) => keepClear.All(k => Distance(k.at, at) > k.radius + extra);

            Transform Group(string name) { var g = new GameObject(name).transform; g.SetParent(parent, false); return g; }
            var macro = Group("Densidade_Macro_Moldura");
            var meso = Group("Densidade_Meso_Clusters");
            var micro = Group("Densidade_Micro_Scatter");

            GameObject Put(string key, Vector3 at, Transform p, float h, float fp, KitPart part, bool shadows = false)
            {
                at.y = board.Height(at.x, at.z);
                if (at.y < -50f || !groundClasses.ContainsKey(Board.Key(at))) return null;
                var go = Model(key, at, p, h, rng.Next(360), maxFootprint: fp);
                if (!go) return null;
                ApplyKitCamaleao(go, part);
                if (!shadows) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Vector3 Jitter(float s) => new(R(-s, s), 0f, R(-s, s));

            // Macro: toda aresta de borda ganha base densa (arbusto/rocha) + copa verde atras nas bordas altas.
            foreach (var t in book.cells.Where(c => !c.bridge))
            {
                var center = board.Center(t);
                bool funerary = t.area >= 0 && book.areas[t.area].key is "enigma" or "sala2";
                foreach (var d in Board.Directions)
                {
                    if (board.Tiles.ContainsKey(t.Key + d)) continue;
                    var outward = new Vector3(d.x, 0, d.y);
                    var edge = center + outward * 2f;
                    framedBorderEdges.Add(EdgeKey(t.Key, t.Key + d));
                    bool cameraSide = d == South;
                    var at = edge + outward * .55f + Side(outward) * R(-1.3f, 1.3f);
                    at.y = center.y;
                    var shrub = Model(cameraSide ? "polytope/PT_Generic_Shrub_01_dead" : (rng.Next(3) == 0 ? "forest/moita_seca" : "polytope/PT_Generic_Shrub_01_green"),
                        at, macro, cameraSide ? R(.6f, .9f) : R(1.1f, 1.6f), rng.Next(360), maxFootprint: 1.9f);
                    if (shrub) ApplyKitCamaleao(shrub, KitPart.Vegetacao);
                    if (!cameraSide && !funerary && rng.NextDouble() < .55)
                    {
                        var back = edge + outward * R(2.4f, 3.4f) + Side(outward) * R(-1.6f, 1.6f);
                        back.y = center.y - .3f;
                        var tree = Model(rng.Next(3) == 0 ? "polytope/PT_Pine_Tree_03_dead" : "polytope/PT_Pine_Tree_03_green",
                            back, macro, R(5.2f, 7.4f), rng.Next(360), maxFootprint: 4.2f);
                        if (tree) ApplyKitCamaleao(tree, KitPart.Vegetacao);
                    }
                    if (rng.NextDouble() < .35)
                    {
                        var rockAt = edge + outward * .25f + Side(outward) * R(-1.6f, 1.6f);
                        rockAt.y = center.y;
                        var rock = Model("hex/rock_single_" + "ABCDE"[rng.Next(5)], rockAt, macro, R(.4f, .75f), rng.Next(360), maxFootprint: 1.2f);
                        if (rock) ApplyKitCamaleao(rock, KitPart.Rocha);
                    }
                }
            }

            // Meso: 1 cluster por bloco 8x8 m (2x2 celulas) de mata fora da arena do chefe; nunca na trilha.
            int bossArea = System.Array.FindIndex(book.areas, a => a.type == "chefe");
            var blocks = book.cells.Where(GroundWalkable).GroupBy(t => new Vector2Int(Mathf.FloorToInt(t.x / 2f), Mathf.FloorToInt(t.z / 2f)));
            foreach (var block in blocks)
            {
                var wild = block.Where(t => GroundOf(t.Key) == GroundClass.Wilderness && t.area != bossArea).ToList();
                if (wild.Count < 2) continue;
                bool nearWoods = block.Any(t => Board.Directions.Any(d => !board.Tiles.TryGetValue(t.Key + d, out var n) || n.c == "o"));
                Vector3? spot = null;
                foreach (var cell in wild.OrderBy(_ => rng.Next()))
                {
                    for (int tries = 0; tries < 4 && spot == null; tries++)
                    {
                        var at = board.Center(cell) + Jitter(1.25f);
                        if (!groundClasses.TryGetValue(Board.Key(at), out var gc) || gc != GroundClass.Wilderness || constructionColliders.ContainsKey(Board.Key(at))) continue;
                        if (!Clear(at, .4f) || mesoClusterSpots.Any(m => Distance(m, at) < 4.2f)) continue;
                        spot = at;
                    }
                    if (spot != null) break;
                }
                if (spot == null) { mesoBlocks[block.Key] = "isento: area de interacao"; continue; }
                var s = spot.Value;
                mesoClusterSpots.Add(s);
                mesoBlocks[block.Key] = "cluster";
                var g = new GameObject("Cluster").transform; g.SetParent(meso, false);
                int kind = nearWoods && rng.NextDouble() < .35 ? 5 : rng.Next(5);
                switch (kind)
                {
                    case 0: // tronco caido com samambaia
                        Put(rng.Next(2) == 0 ? "polytope/PT_Pine_Tree_03_logs" : "bits/Wood_Log_A", s, g, R(.45f, .65f), 2.8f, KitPart.Resto, true);
                        Put("forest/samambaia", s + Jitter(1f), g, R(.5f, .7f), 1.2f, KitPart.Vegetacao);
                        Put("worlds/night_shrooms", s + Jitter(.8f), g, R(.25f, .35f), .6f, KitPart.Vegetacao);
                        break;
                    case 1: // toco com cogumelos e raiz
                        Put(rng.Next(2) == 0 ? "polytope/PT_Pine_Tree_03_stump" : "polytope/PT_Fruit_Tree_01_stump", s, g, R(.55f, .8f), 1.3f, KitPart.Resto, true);
                        Put("worlds/night_shrooms", s + Jitter(.9f), g, R(.25f, .38f), .6f, KitPart.Vegetacao);
                        Put("forest/raiz_rasteira", s + Jitter(.6f), g, R(.18f, .26f), 2.2f, KitPart.Resto);
                        break;
                    case 2: // pedras com musgo
                        Put(rng.Next(2) == 0 ? "polytope/PT_River_Rock_Pile_02" : "hex/rock_single_" + "ABCDE"[rng.Next(5)], s, g, R(.5f, .85f), 1.8f, KitPart.Rocha, true);
                        Put("hex/rock_single_" + "ABCDE"[rng.Next(5)], s + Jitter(1.1f), g, R(.3f, .5f), .9f, KitPart.Rocha);
                        Put("forest/samambaia", s + Jitter(1f), g, R(.45f, .65f), 1.1f, KitPart.Vegetacao);
                        break;
                    case 3: // moita fechada
                        Put("polytope/PT_Generic_Shrub_01_green", s, g, R(.8f, 1.15f), 1.5f, KitPart.Vegetacao, true);
                        Put("forest/moita_seca", s + Jitter(1f), g, R(.5f, .7f), 1.1f, KitPart.Vegetacao);
                        Put("polytope/PT_Grass_02", s + Jitter(1f), g, R(.35f, .5f), .8f, KitPart.Vegetacao);
                        break;
                    case 4: // tronco oco com fungos
                        Put("forest/tronco_oco", s, g, R(.7f, .95f), 2.6f, KitPart.Resto, true);
                        Put("forest/fungos_prateleira", s + Jitter(.7f), g, R(.3f, .42f), .8f, KitPart.Resto);
                        Put("forest/tapete_musgo", s + Jitter(.6f), g, .06f, 1.8f, KitPart.Vegetacao);
                        break;
                    default: // arvore morta media (so encostada na mata/borda) com cogumelos
                        Put(rng.Next(2) == 0 ? "bits/tree_dead_medium" : "bits/tree_dead_small", s, g, R(2.6f, 3.6f), 2.2f, KitPart.Resto, true);
                        Put("worlds/night_shrooms", s + Jitter(.9f), g, R(.25f, .35f), .6f, KitPart.Vegetacao);
                        Put("forest/raiz_rasteira", s + Jitter(.5f), g, R(.2f, .28f), 2.4f, KitPart.Resto);
                        break;
                }
            }

            // Micro: scatter rasteiro sem colisor em toda celula de mata (inclusive arena do chefe).
            string[] microKeys = { "polytope/PT_Grass_02", "forest/samambaia", "forest/raiz_rasteira", "bits/Stone_Chunks_Small", "forest/tapete_musgo" };
            foreach (var t in book.cells.Where(GroundWalkable))
            {
                if (GroundOf(t.Key) != GroundClass.Wilderness) continue;
                for (int i = 0; i < 3; i++)
                {
                    var at = board.Center(t) + Jitter(1.75f);
                    if (GroundOf(Board.Key(at)) != GroundClass.Wilderness || !Clear(at, -1.4f)) continue;
                    int k = rng.Next(microKeys.Length);
                    float h = k switch { 0 => R(.5f, .8f), 1 => R(.6f, .9f), 2 => R(.2f, .3f), 3 => R(.18f, .28f), _ => .06f };
                    float fp = k switch { 0 => 1.3f, 1 => 1.5f, 2 => 2.2f, 4 => 2.2f, _ => 1.1f };
                    if (Put(microKeys[k], at, micro, h, fp, k is 2 or 3 ? (k == 3 ? KitPart.Rocha : KitPart.Resto) : KitPart.Vegetacao)) microScatterCount++;
                }
            }
            Debug.Log($"POCKET DENSITY macro={framedBorderEdges.Count} meso={mesoClusterSpots.Count}/{mesoBlocks.Count} micro={microScatterCount}");
        }
    }
}
