using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        readonly Dictionary<Vector2Int, Bounds> terrainObstacles = new();
        readonly List<Mesh> macroMeshes = new();
        readonly List<Material> macroMaterials = new();
        readonly List<(GameObject model, int[] locks)> macroWards = new();
        bool HasMacroTerrain => book != null && book.macro;

        void ClearMacroTerrain()
        {
            terrainObstacles.Clear();
            macroWards.Clear();
            foreach (Mesh mesh in macroMeshes) Destroy(mesh);
            macroMeshes.Clear();
            foreach (Material material in macroMaterials) Destroy(material);
            macroMaterials.Clear();
        }

        IEnumerable<Link> StructureDoorLinks()
        {
            if (!HasMacroTerrain) return book.joins;
            // Protect a principal path for each pair of regions while leaving room
            // for furnishings along long, open boundaries.
            return book.joins.GroupBy(link =>
            {
                int a = board.Tiles[link.a.Key].area, b = board.Tiles[link.b.Key].area;
                return (Mathf.Min(a,b), Mathf.Max(a,b));
            }).Select(group => group.OrderByDescending(link => link.gate >= 0).ThenBy(link =>
            {
                var a = board.Tiles[link.a.Key];
                var b = board.Tiles[link.b.Key];
                return (a.Key - book.areas[a.area].anchor.Key).sqrMagnitude +
                    (b.Key - book.areas[b.area].anchor.Key).sqrMagnitude;
            }).First());
        }

        void BuildMacroWards()
        {
            var rng = new System.Random(6200 + selectedBook * 53);
            foreach (var group in book.joins.Where(link => link.locks is { Length: > 0 })
                .GroupBy(link => string.Join(",", link.locks)))
            {
                var holder = new GameObject("Barricada_" + group.Key);
                holder.transform.SetParent(world, false);
                var strips = new MacroMesh();
                foreach (var link in group)
                {
                    // O stamp do portao ja fecha esta aresta com uma ala de muro (contrato de stamps).
                    if (stampCoveredEdges.Contains(EdgeKey(link.a.Key, link.b.Key))) continue;
                    visibleLockEdges.Add(EdgeKey(link.a.Key, link.b.Key));
                    Vector3 a = board.Center(link.a), b = board.Center(link.b);
                    Vector3 midpoint = (a + b) * .5f;
                    Vector3 dir = Flat(b - a).normalized;
                    if (dir.sqrMagnitude < .01f) dir = Vector3.forward;
                    midpoint.y = Mathf.Max(board.Height(a.x, a.z), board.Height(b.x, b.z));
                    if (board.Tiles.TryGetValue(link.a.Key, out var ta) && ta.bridge) midpoint.y = Mathf.Max(midpoint.y, BridgeHeightAt(midpoint));
                    else if (board.Tiles.TryGetValue(link.b.Key, out var tb) && tb.bridge) midpoint.y = Mathf.Max(midpoint.y, BridgeHeightAt(midpoint));

                    PlaceBiomeBarricade(midpoint, dir, holder.transform, rng, isTemporaryLock: true);

                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 rune = midpoint + new Vector3(a.z != b.z ? i : 0, 0, a.x != b.x ? i : 0);
                        rune.y = midpoint.y + .042f;
                        strips.Quad(rune, .17f, .17f);
                    }
                }
                if (holder.transform.childCount == 0) { Destroy(holder); continue; }
                var runes = PublishMacro(strips, "Marcas do selo", MaterialFor(Ink("E7AA69")), holder.transform);
                if (runes) runes.transform.SetParent(holder.transform, true);
                macroWards.Add((holder, group.First().locks));
            }
            BuildBossWard();
            UpdateMacroWards();
        }

        // Barricada física condizente com o bioma (zero bloqueio invisível em pontes, caminhos ou divisórias).
        void PlaceBiomeBarricade(Vector3 pos, Vector3 normalDir, Transform parent, System.Random rng, bool isTemporaryLock)
        {
            Vector3 tangent = new Vector3(-normalDir.z, 0f, normalDir.x);
            float yaw = Mathf.Atan2(normalDir.x, normalDir.z) * Mathf.Rad2Deg;
            float jitter = ((float)rng.NextDouble() - .5f) * 16f;
            switch (selectedBook)
            {
                case 1: // Pântano: raízes retorcidas, tronco caído e baús/caixotes velhos empilhados
                {
                    var log = Model("bits/tree_dead_large", pos + tangent * -.35f + Vector3.up * .38f, parent, 2.55f, yaw + 90f, maxFootprint: 3.4f);
                    if (log) log.transform.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(78f, 0f, 12f);
                    Model(rng.NextDouble() < .55 ? "dungeon/crates_stacked" : "dungeon/barrel_large",
                        pos + tangent * .95f, parent, 1.35f, yaw + jitter, maxFootprint: 1.55f);
                    Model("swamp/swamp_reeds", pos - tangent * 1.15f, parent, 1.45f, rng.Next(360), maxFootprint: 1.5f);
                    if (isTemporaryLock)
                        Model("dungeon/chest", pos + tangent * -.15f + Vector3.up * .12f, parent, 1.05f, yaw + 18f, maxFootprint: 1.25f);
                    break;
                }
                case 2: // Minas: barricada de madeira, caixotes de minério e entulho de pedra
                {
                    Model("dungeon/crates_stacked", pos - tangent * .95f, parent, 1.45f, yaw + jitter, maxFootprint: 1.65f);
                    Model("bits/Stone_Chunks_Large", pos + tangent * .85f, parent, 1.25f, rng.Next(360), maxFootprint: 1.75f);
                    Model("worlds/fence", pos, parent, 1.25f, yaw, fitFootprint: true, maxFootprint: 3.7f);
                    break;
                }
                case 3: // Areias: coluna tombada, urnas antigas e barreira de pedra
                {
                    var col = Model("worlds/ruin_column", pos + Vector3.up * .48f, parent, 2.8f, yaw + 90f, maxFootprint: 3.4f);
                    if (col) col.transform.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(84f, 0f, 0f);
                    Model("worlds/sand_urn", pos + tangent * 1.2f, parent, 1.1f, rng.Next(360), maxFootprint: 1.2f);
                    Model("worlds/sand_urn", pos - tangent * 1.1f, parent, .95f, rng.Next(360), maxFootprint: 1.1f);
                    break;
                }
                case 4: // Gelo: cristais de gelo e blocos congelados
                {
                    Model("worlds/ice_spire", pos - tangent * .8f, parent, 2.3f, rng.Next(360), maxFootprint: 1.7f);
                    Model("worlds/ice_spire", pos + tangent * .85f, parent, 1.95f, rng.Next(360), maxFootprint: 1.5f);
                    Model("polytope/PT_Generic_Rock_01", pos, parent, 1.15f, rng.Next(360), maxFootprint: 1.6f);
                    break;
                }
                case 5: // Floresta: tronco caído e sebe fechada de arbustos/raízes
                {
                    var trunk = Model("bits/tree_dead_large", pos + Vector3.up * .42f, parent, 2.7f, yaw + 90f, maxFootprint: 3.5f);
                    if (trunk) trunk.transform.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(82f, 0f, 0f);
                    Model("polytope/PT_Generic_Shrub_01_green", pos - tangent * 1.15f, parent, 1.55f, rng.Next(360), maxFootprint: 1.9f);
                    Model("polytope/PT_Generic_Shrub_01_green", pos + tangent * 1.15f, parent, 1.45f, rng.Next(360), maxFootprint: 1.8f);
                    break;
                }
                case 6: // Vulcão: espinhos de basalto/lava e grade de ferro
                {
                    Model("worlds/lava_spire", pos - tangent * .95f, parent, 2.2f, rng.Next(360), maxFootprint: 1.6f);
                    Model("worlds/lava_spire", pos + tangent * .95f, parent, 2.0f, rng.Next(360), maxFootprint: 1.5f);
                    var bar = NativeModel("dungeon/barrier", pos, parent, 1.0f, yaw);
                    if (bar) TintRenderers(bar, Ink("3B2828"));
                    break;
                }
                default: // Torre (7): estantes tombadas e barreira arcana
                {
                    var bar = NativeModel("dungeon/barrier", pos, parent, 1.0f, yaw);
                    if (bar) TintRenderers(bar, Ink("7B68B8"));
                    Model("dungeon/crates_stacked", pos + tangent * 1.1f, parent, 1.25f, yaw + 15f, maxFootprint: 1.4f);
                    break;
                }
            }
        }

        void UpdateMacroWards()
        {
            foreach (var ward in macroWards)
            {
                bool visible = ward.locks.Any(gate => !GateOpen(gate));
                if (ward.model.activeSelf != visible) ward.model.SetActive(visible);
            }
        }

        void AddMacroTile(Tile tile, Vector3 center, Transform root, List<Tile> floor,
            System.Random random, bool forestLandmark)
        {
            if (tile.bridge && (selectedBook == 1 || selectedBook == 6)) return; // v16: suspension bridges are built in BuildV16Bridges.
            if (tile.bridge)
            {
                // The lava has north/south crossings; the marsh has two winding
                // causeways and a cross-path, including adjacent marsh tiles.
                bool alongX = selectedBook != 6 && Board.Directions.Count(d =>
                    d.x != 0 && board.Tiles.TryGetValue(tile.Key + d, out var t) && t.bridge) >
                    Board.Directions.Count(d =>
                    d.y != 0 && board.Tiles.TryGetValue(tile.Key + d, out var t) && t.bridge);
                var tint = Ink(selectedBook == 6 ? "59473E" : "92734F");
                for (int i = -2; i <= 2; i++)
                {
                    float offset = i * .8f;
                    Box("Tablado", center + new Vector3(alongX ? offset : 0, -.12f, alongX ? 0 : offset),
                        alongX ? new Vector3(.76f,.25f,4.05f) : new Vector3(4.05f,.25f,.76f), tint, root);
                }
                return;
            }
            if (Board.Rise(tile) != Vector2Int.zero)
            {
                // v13: the Godot stairs of the Crypt, in the Mine galleries and the Tower spiral.
                if (selectedBook is 2 or 7) MacroStairs(tile, center, root);
                return;
            }
            if (selectedBook != 2)
                floor.Add(tile);

            if (tile.c == "o")
                terrainObstacles[tile.Key] = new Bounds(center + Vector3.up * 1.4f, new Vector3(2.55f, 2.8f, 2.55f));
            if (tile.c == "o" && !forestLandmark)
            {
                string model = selectedBook == 5 ? (random.Next(4) == 0 ?
                    ForestVeg[random.Next(3)] : "polytope/PT_Pine_Tree_03_green") :
                    selectedBook == 7 ? "dungeon/shelf_large" : "worlds/ruin_column";
                float height = selectedBook == 5 ? 4.8f + (float)random.NextDouble() * 3.1f : 3.25f;
                Vector3 place = center;
                if (selectedBook == 5)
                    place += new Vector3(((float)random.NextDouble() - .5f) * 1.9f, 0, ((float)random.NextDouble() - .5f) * 1.9f);
                Model(model, place, root, height, selectedBook == 5 ? random.Next(360) : 90, maxFootprint: 3.75f);
                if (selectedBook == 5 && random.NextDouble() < .42)
                {
                    Vector3 buddy = center + new Vector3(((float)random.NextDouble() - .5f) * 2.4f, 0, ((float)random.NextDouble() - .5f) * 2.4f);
                    Model(ForestVeg[random.Next(3)], buddy, root, 2.6f + (float)random.NextDouble() * 2.2f, random.Next(360), maxFootprint: 2.6f);
                }
            }
            if (selectedBook == 1 && tile.c == "m" && (tile.x * 19 + tile.z * 23) % 29 == 0)
            {
                Model("swamp/swamp_reeds", center + new Vector3(.55f, 0, .52f), root,
                    1.2f + (float)random.NextDouble() * .8f, random.Next(360), maxFootprint: 2.75f);
            }
            if (tile.c == "R" && selectedBook != 5)
                PlaceDecal(selectedBook == 7 ? "decal_torre_astrolabio" : "decal_heroi_anel",
                    center + Vector3.up * .02f, 4.6f, 0f, new Color(1, .92f, .72f, .8f), root);
        }

        void BuildMacroTerrain(System.Random random, Transform root)
        {
            int left = book.cells.Min(t => t.x), right = book.cells.Max(t => t.x);
            int bottom = book.cells.Min(t => t.z), top = book.cells.Max(t => t.z);
            int marginX = Mathf.Max(10, Mathf.CeilToInt((top-bottom+8) * .89f - (right-left) * .5f) + 2);
            mapBounds[0] = new Vector3(left * Board.Cell, 0, bottom * Board.Cell);
            mapBounds[1] = new Vector3(right * Board.Cell, 0, top * Board.Cell);

            if (selectedBook == 2)
            {
                var tunnels = new MacroMesh();
                var rail = new MacroMesh();
                var sleepers = new MacroMesh();
                foreach (Tile tile in book.cells)
                {
                    tunnels.Tile(board.Center(tile), Board.Rise(tile));
                    if (tile.z != 0) continue;
                    Vector3 center = board.Center(tile);
                    foreach (float side in new[] { -.64f, .64f })
                        rail.Quad(center + new Vector3(0,.065f,side), 2.01f,.055f);
                    for (int i = -1; i <= 1; i++)
                        sleepers.Quad(center + new Vector3(i * 1.29f,.039f,0), .11f,.86f);
                }
                PublishMacro(tunnels, "Leito contínuo das galerias", primarySurface, root);
                PublishMacro(rail, "Trilho atravessando a mina", MaterialFor(Ink("939AA0")), root);
                PublishMacro(sleepers, "Dormentes do trilho", MaterialFor(Ink("725239")), root);
            }

            if (selectedBook == 3)
            {
                // Column plinths follow the 3D sand dune surface; seamless sand, quicksand & ruins render via ContinuousFloor.
                foreach (Tile tile in book.cells)
                {
                    if (tile.c == "o")
                        Box("Base de coluna", board.Center(tile) + Vector3.up * .2f, new Vector3(2.5f,.4f,2.5f), Ink("5E4634"), root);
                }
            }

            if (selectedBook == 6)
            {
                BuildVolcanoLavaAndBanks(left, right, marginX, root);
            }

            var landscape = new MacroMesh();
            // Bulk terrain uses one indexed surface, with material in world coordinates.
            // None of these surfaces adds a walkable tile.
            for (int x = left - marginX; x < right + marginX; x++)
                for (int z = bottom - 12; z < top + 12; z++)
                {
                    if ((selectedBook is 2 or 3 or 4) && board.Tiles.ContainsKey(new Vector2Int(x,z))) continue;
                    landscape.Face(BackPoint(x-.5f,z-.5f),BackPoint(x-.5f,z+.5f),
                        BackPoint(x+.5f,z+.5f),BackPoint(x+.5f,z-.5f));
                }
            Material outer = selectedBook switch
            {
                1 => MaterialFor(Ink("37554B")), 2 or 3 => secondarySurface,
                4 or 5 or 6 => primarySurface, _ => MaterialFor(Ink("242743"))
            };
            if (selectedBook == 2) outer = Shaded(outer, .5f); // gallery mesh reads against the rock
            PublishMacro(landscape, "Geografia fora das rotas", outer, root);
            BuildMacroBanks(root);
            if (selectedBook == 1) BuildSwampDepthBanksAndDeepWater(left, right, bottom, top, marginX, root);
            BuildBiomeLandmarks(random, root);

            int step = selectedBook == 5 ? 2 : 3;
            for (int x = left - 8; x <= right + 8; x += step)
                for (int z = bottom - 8; z <= top + 8; z += step)
                {
                    float jx = x + ((float)random.NextDouble() - .5f) * (step * .88f);
                    float jz = z + ((float)random.NextDouble() - .5f) * (step * .88f);
                    int rx = Mathf.RoundToInt(jx), rz = Mathf.RoundToInt(jz);
                    if (board.Tiles.ContainsKey(new Vector2Int(rx, rz)) ||
                        Board.Directions.Any(d => board.Tiles.ContainsKey(new Vector2Int(rx, rz) + d)) ||
                        random.NextDouble() > (selectedBook == 5 ? .78 : .47)) continue;
                    string model = selectedBook switch
                    {
                        1 => SwampVeg[random.Next(4)],
                        2 => "bits/Stone_Chunks_Large",
                        3 => "worlds/ruin_column",
                        4 => random.Next(3) == 0 ? "worlds/ice_spire" : "polytope/PT_Pine_Tree_03_green",
                        5 => ForestVeg[random.Next(3)],
                        6 => "worlds/lava_spire",
                        _ => random.Next(2) == 0 ? "hex/cloud_big" : "hex/cloud_small"
                    };
                    if (selectedBook == 6 && Mathf.Min(Mathf.Abs(jz + LavaAxis(jx, 0)), Mathf.Abs(jz + LavaAxis(jx, 1))) < 3.0f) continue;
                    float size = selectedBook == 7 ? 2f : selectedBook == 3 ? 1.9f : selectedBook == 5 ? 3.8f : 4.4f;
                    Model(model, BackPoint(jx, jz), root, size + (float)random.NextDouble() * 2.4f, random.Next(360), maxFootprint: selectedBook == 7 ? 8f : 5.4f);
                }
        }

        Material Shaded(Material source, float value)
        {
            var material = new Material(source);
            material.color *= new Color(value, value, value, 1);
            macroMaterials.Add(material);
            return material;
        }

        static float LavaAxis(float x, int river) => river == 0 ?
            7 + 2.3f * Mathf.Sin(x*.115f) : -8 + 2.6f * Mathf.Sin(x*.109f+.8f);

        Vector3 BackPoint(float x, float z)
        {
            float gentle = Mathf.Sin(x*.65f+z*.27f)*.8f + Mathf.Cos(z*.56f-x*.31f)*.65f;
            int gx = Mathf.RoundToInt(x), gz = Mathf.RoundToInt(z);
            if (selectedBook is 3 or 4)
            {
                // Seamless continuation of playable 3D dunes out into towering desert dunes / glacial snow ridges.
                float wx = x * Board.Cell, wz = z * Board.Cell;
                float baseDune = board.HeightContinuous(wx, wz) - 0.05f;
                float minDist = 6f;
                for (int a = -4; a <= 4; a++)
                    for (int b = -4; b <= 4; b++)
                    {
                        if (!board.Tiles.ContainsKey(new Vector2Int(gx + a, gz + b))) continue;
                        float dx = (gx + a) - x, dz = (gz + b) - z;
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d < minDist) minDist = d;
                    }
                float rimT = Board.Smooth01(0.8f, 4.8f, minDist);
                float horizonWave = selectedBook == 3
                    ? Mathf.Pow(0.5f + 0.5f * Mathf.Sin(wx * 0.032f + wz * 0.025f + Mathf.Sin(wz * 0.02f) * 1.4f), 1.3f) * 7.5f
                    : Mathf.Pow(0.5f + 0.5f * Mathf.Sin(wx * 0.026f - wz * 0.031f + Mathf.Cos(wx * 0.019f) * 1.3f), 1.2f) * 8.5f;
                // Keep camera-south foreground slightly lower so dunes never block the isometric camera view.
                float southDrop = z < 0 ? Mathf.Lerp(1f, 0.45f, Board.Smooth01(-14f, -38f, z)) : 1f;
                return new Vector3(wx, baseDune + rimT * (horizonWave * southDrop + 0.8f), wz);
            }
            bool close = false;
            for (int a = -1; a <= 1 && !close; a++)
                for (int b = -1; b <= 1 && !close; b++)
                    close = board.Tiles.ContainsKey(new Vector2Int(gx+a, gz+b));
            float y = selectedBook switch
            {
                1 => -.72f + gentle*.14f,
                2 => (z < -8 ? 0 : z < 6 ? 4 : 6) + 2.6f + gentle * 1.25f,
                5 => -.78f + gentle*.34f,
                6 => -3.4f + gentle * .43f,
                _ => -18f + gentle * 2.4f
            };
            return new Vector3(x * Board.Cell,y,z * Board.Cell);
        }

        void BuildMacroBanks(Transform root)
        {
            if (selectedBook is 1 or 3 or 4 or 5 or 6) return;
            var banks = new MacroMesh();
            foreach (var tile in book.cells)
            {
                Vector3 center = board.Center(tile);
                foreach (var side in Board.Directions)
                {
                    var next = tile.Key + side;
                    if (board.Connected(tile.Key,next)) continue;
                    if (board.Tiles.TryGetValue(next,out Tile neighbor) && (selectedBook != 7 || neighbor.low >= tile.low)) continue;
                    Vector3 wall = center + new Vector3(side.x,0,side.y)*2;
                    Vector3 half = new Vector3(side.y,0,-side.x)*2.01f;
                    Vector3 a = wall-half, b = wall+half;
                    if (selectedBook == 2)
                    {
                        var topA = BackPoint(a.x/4,a.z/4);
                        var topB = BackPoint(b.x/4,b.z/4);
                        banks.Face(a-Vector3.up*.08f,topA,topB,b-Vector3.up*.08f);
                    }
                    else if (selectedBook == 3 && tile.z >= 1 && side.y != -1)
                    {
                        // A raised temple perimeter ends at the open courtyard.
                        Vector3 rise = Vector3.up * (tile.z >= 18 ? 2.8f : 1.8f);
                        Vector3 lip = new Vector3(side.x,0,side.y) * .48f;
                        banks.Face(a-Vector3.up*.9f,a+rise,b+rise,b-Vector3.up*.9f);
                        banks.Face(a+rise,a+rise+lip,b+rise+lip,b+rise);
                        banks.Face(b+lip,b+rise+lip,a+rise+lip,a+lip);
                    }
                    else
                    {
                        float depth = selectedBook == 7 ? 3.9f : selectedBook == 4 ? 3.15f : .9f;
                        banks.Face(a-Vector3.up*depth,a,b,b-Vector3.up*depth);
                    }
                }
            }
            PublishMacro(banks, "Cortes e paredões do terreno", selectedBook == 2 ? secondarySurface : primarySurface, root);
        }

        // Pântano: curvas de declive nas margens + lâmina de água profunda mais escura fora das rotas caminháveis.
        void BuildSwampDepthBanksAndDeepWater(int left, int right, int bottom, int top, int marginX, Transform root)
        {
            // 1) Curva de declive em 3 degraus suaves (margem úmida -> talude escuro -> leito submerso)
            var upperBank = new MacroMesh();
            var lowerBank = new MacroMesh();
            foreach (var tile in book.cells)
            {
                if (tile.bridge) continue;
                Vector3 center = board.Center(tile);
                foreach (var side in Board.Directions)
                {
                    if (board.Tiles.ContainsKey(tile.Key + side)) continue;
                    Vector3 outDir = new Vector3(side.x, 0f, side.y);
                    Vector3 edgeMid = center + outDir * 2.0f;
                    Vector3 half = new Vector3(side.y, 0f, -side.x) * 2.02f;
                    Vector3 a0 = edgeMid - half + Vector3.up * 0.01f;
                    Vector3 b0 = edgeMid + half + Vector3.up * 0.01f;
                    Vector3 a1 = a0 + outDir * 0.85f + Vector3.down * 0.28f;
                    Vector3 b1 = b0 + outDir * 0.85f + Vector3.down * 0.28f;
                    Vector3 a2 = a0 + outDir * 2.15f + Vector3.down * 0.92f;
                    Vector3 b2 = b0 + outDir * 2.15f + Vector3.down * 0.92f;
                    upperBank.Face(a1, a0, b0, b1);
                    lowerBank.Face(a2, a1, b1, b2);
                }
            }
            PublishMacro(upperBank, "Margem inclinada do pantano", Shaded(primarySurface ? primarySurface : MaterialFor(Ink("4E4234")), .68f), root);
            PublishMacro(lowerBank, "Talude submerso do pantano", MaterialFor(Ink("192A26")), root);

            // 2) Água não atravessável com gradiente real de profundidade (clara na rasura, escura no fundo)
            var verts = new List<Vector3>();
            var colors = new List<Color32>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Color32 shallowCol = new Color32(46, 92, 74, 190);
            Color32 midCol     = new Color32(18, 52, 48, 232);
            Color32 deepCol    = new Color32(8, 25, 24, 248);

            float DistToWalkable(int gx, int gz)
            {
                if (board.Tiles.ContainsKey(new Vector2Int(gx, gz))) return 0f;
                int best = 4;
                for (int dz = -3; dz <= 3; dz++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        int d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
                        if (d < best && board.Tiles.ContainsKey(new Vector2Int(gx + dx, gz + dz))) best = d;
                    }
                return best;
            }

            Color32 DepthColor(float d) => d <= 1f ? shallowCol : d <= 2f ? midCol : deepCol;

            int minX = left - marginX, maxX = right + marginX;
            int minZ = bottom - 10, maxZ = top + 10;
            for (int x = minX; x < maxX; x++)
                for (int z = minZ; z < maxZ; z++)
                {
                    if (board.Tiles.ContainsKey(new Vector2Int(x, z))) continue;
                    int idx = verts.Count;
                    float y = -0.15f;
                    Vector3[] pts = {
                        new Vector3((x - .5f) * Board.Cell, y, (z - .5f) * Board.Cell),
                        new Vector3((x - .5f) * Board.Cell, y, (z + .5f) * Board.Cell),
                        new Vector3((x + .5f) * Board.Cell, y, (z + .5f) * Board.Cell),
                        new Vector3((x + .5f) * Board.Cell, y, (z - .5f) * Board.Cell),
                    };
                    float d0 = DistToWalkable(x, z);
                    for (int k = 0; k < 4; k++)
                    {
                        verts.Add(pts[k]);
                        uvs.Add(new Vector2(pts[k].x, pts[k].z) * 0.12f);
                        colors.Add(DepthColor(d0));
                    }
                    tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                    tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
                }

            if (verts.Count == 0) return;
            var mesh = new Mesh { name = "AguaProfundaPantano", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            macroMeshes.Add(mesh);

            var mat = new Material(PocketFx.Mat(false, null, "DeepSwampWater")) { name = "AguaProfundaPantanoMat" };
            mat.SetColor("_BaseColor", Color.white);
            macroMaterials.Add(mat);

            var go = new GameObject("Agua profunda do pantano", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Vulcão: rios largos de magma líquido e borbulhante + costa orgânica curva de basalto (zero quadrados!) + bolhas 3D estourando.
        void BuildVolcanoLavaAndBanks(int left, int right, int marginX, Transform root)
        {
            const float lavaY = -0.62f;
            var lavaShader = Resources.Load<Shader>("Pocket/PocketLava");
            Texture crustTex = primarySurface ? primarySurface.GetTexture("_BaseMap") : null;
            Texture crustNrm = primarySurface ? primarySurface.GetTexture("_BumpMap") : null;

            Material MakeLavaMat(string matName, float crust, float speed, float glow, float scale, float bubbles)
            {
                if (!lavaShader) return secondarySurface;
                var m = new Material(lavaShader) { name = matName };
                if (crustTex) m.SetTexture("_BaseMap", crustTex);
                m.SetFloat("_CrustCoverage", crust);
                m.SetFloat("_FlowSpeed", speed);
                m.SetFloat("_GlowStrength", glow);
                m.SetFloat("_Scale", scale);
                m.SetFloat("_BubbleIntensity", bubbles);
                macroMaterials.Add(m);
                return m;
            }

            // Rich molten magma with balanced dark basalt slag islands (~34% crust) and organic simmering bubbles
            Material riverMat = MakeLavaMat("LavaRioMat", crust: 0.34f, speed: 0.16f, glow: 1.04f, scale: 0.28f, bubbles: 0.68f);

            // 1) Two wide, organically undulating deep molten magma rivers covering every bay & cove under the curved basalt shore
            {
                var verts = new List<Vector3>();
                var cols = new List<Color32>();
                var tris = new List<int>();
                float[] crossFracs = { -1.0f, -0.68f, -0.34f, 0f, 0.34f, 0.68f, 1.0f };
                byte[] crossHeat = { 135, 210, 248, 255, 248, 210, 135 };
                float RiverHalfWidth(float gx, int river) =>
                    13.2f + 2.5f * Mathf.Sin(gx * 0.21f + river * 2.3f) + 1.35f * Mathf.Cos(gx * 0.39f - river * 1.4f);

                for (int i = 0; i < 2; i++)
                {
                    for (int x = left - marginX; x < right + marginX; x++)
                    {
                        float u = x * Board.Cell, v = (x + 1) * Board.Cell;
                        float a = -LavaAxis(x, i) * Board.Cell, b = -LavaAxis(x + 1, i) * Board.Cell;
                        float hwA = RiverHalfWidth(x, i), hwB = RiverHalfWidth(x + 1, i);
                        for (int s = 0; s < crossFracs.Length - 1; s++)
                        {
                            int idx = verts.Count;
                            float oA0 = crossFracs[s] * hwA, oA1 = crossFracs[s + 1] * hwA;
                            float oB0 = crossFracs[s] * hwB, oB1 = crossFracs[s + 1] * hwB;
                            verts.Add(new Vector3(u, lavaY, a + oA0)); cols.Add(new Color32(crossHeat[s], 255, 255, 255));
                            verts.Add(new Vector3(u, lavaY, a + oA1)); cols.Add(new Color32(crossHeat[s + 1], 255, 255, 255));
                            verts.Add(new Vector3(v, lavaY, b + oB1)); cols.Add(new Color32(crossHeat[s + 1], 255, 255, 255));
                            verts.Add(new Vector3(v, lavaY, b + oB0)); cols.Add(new Color32(crossHeat[s], 255, 255, 255));
                            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
                        }
                    }
                }
                var riverMesh = new Mesh { name = "Dois rios de lava", indexFormat = IndexFormat.UInt32 };
                riverMesh.SetVertices(verts);
                riverMesh.SetColors(cols);
                riverMesh.SetTriangles(tris, 0);
                riverMesh.RecalculateNormals();
                macroMeshes.Add(riverMesh);
                var riverGo = new GameObject("Dois rios de lava", typeof(MeshFilter), typeof(MeshRenderer));
                riverGo.transform.SetParent(root, false);
                riverGo.GetComponent<MeshFilter>().sharedMesh = riverMesh;
                var rr = riverGo.GetComponent<MeshRenderer>();
                rr.sharedMaterial = riverMat;
                rr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 2) Continuous Organic SDF Volcanic Basalt Coastline:
            // Replaces rigid 90-degree tile edges & concave corners with smooth rounded coves and rocky headlands!
            var landSet = new HashSet<Vector2Int>();
            var hotSet = new HashSet<Vector2Int>();
            var bridgeSet = new HashSet<Vector2Int>();
            foreach (var tile in book.cells)
            {
                if (tile.bridge) bridgeSet.Add(tile.Key);
                else
                {
                    landSet.Add(tile.Key);
                    if (tile.c is "a" or "b") hotSet.Add(tile.Key);
                }
            }

            static float SmoothMin(float a, float b, float k)
            {
                float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
                return Mathf.Min(a, b) - h * h * k * 0.25f;
            }

            float ShoreNoise(float wx, float wz) =>
                0.56f * Mathf.Sin(wx * 0.31f + wz * 0.27f)
                + 0.34f * Mathf.Cos(wx * 0.67f - wz * 0.59f + 1.3f)
                + 0.18f * Mathf.Sin(wx * 1.19f + wz * 1.07f - 0.8f);

            void EvalLandSdf(float wx, float wz, out float exactDist, out float smoothDist, out float hotNear, out float bridgeDist)
            {
                int gx = Mathf.RoundToInt(wx / Board.Cell);
                int gz = Mathf.RoundToInt(wz / Board.Cell);
                exactDist = 12f;
                smoothDist = 12f;
                bridgeDist = 12f;
                float hotMin = 12f;
                for (int dz = -2; dz <= 2; dz++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        var key = new Vector2Int(gx + dx, gz + dz);
                        float cx = key.x * Board.Cell, cz = key.y * Board.Cell;
                        float qx = Mathf.Max(0f, Mathf.Abs(wx - cx) - 2f);
                        float qz = Mathf.Max(0f, Mathf.Abs(wz - cz) - 2f);
                        float d = Mathf.Sqrt(qx * qx + qz * qz);
                        if (landSet.Contains(key))
                        {
                            if (d < exactDist) exactDist = d;
                            smoothDist = SmoothMin(smoothDist, d, 1.85f);
                            if (hotSet.Contains(key) && d < hotMin) hotMin = d;
                        }
                        else if (bridgeSet.Contains(key))
                        {
                            if (d < bridgeDist) bridgeDist = d;
                        }
                    }
                hotNear = Mathf.Clamp01(1f - hotMin / 2.2f);
            }

            {
                // Build a 1.0m continuous coastline grid ONLY around border tiles (compact, seamless, zero cracks)
                const float step = 1.0f;
                var activeCells = new HashSet<Vector2Int>();
                foreach (var key in landSet)
                {
                    bool isBorder = false;
                    for (int dz = -1; dz <= 1 && !isBorder; dz++)
                        for (int dx = -1; dx <= 1 && !isBorder; dx++)
                            if (!landSet.Contains(new Vector2Int(key.x + dx, key.y + dz))) isBorder = true;
                    if (!isBorder) continue;
                    int baseX = Mathf.FloorToInt((key.x * Board.Cell - 4.5f) / step);
                    int endX = Mathf.CeilToInt((key.x * Board.Cell + 4.5f) / step);
                    int baseZ = Mathf.FloorToInt((key.y * Board.Cell - 4.5f) / step);
                    int endZ = Mathf.CeilToInt((key.y * Board.Cell + 4.5f) / step);
                    for (int iz = baseZ; iz <= endZ; iz++)
                        for (int ix = baseX; ix <= endX; ix++)
                            activeCells.Add(new Vector2Int(ix, iz));
                }

                var vertMap = new Dictionary<Vector2Int, int>(activeCells.Count * 2);
                var verts = new List<Vector3>(activeCells.Count * 2);
                var cols = new List<Color32>(activeCells.Count * 2);
                var tris = new List<int>(activeCells.Count * 6);

                int GetShoreVert(int ix, int iz)
                {
                    var gk = new Vector2Int(ix, iz);
                    if (vertMap.TryGetValue(gk, out int existing)) return existing;
                    float wx = ix * step, wz = iz * step;
                    EvalLandSdf(wx, wz, out float exactD, out float smoothD, out float hotNear, out float bridgeD);
                    float n = ShoreNoise(wx, wz);

                    // Keep bridges spanning over open glowing lava (dip rock cleanly underneath bridge planks)
                    float bridgeCarve = Mathf.Clamp01(1f - bridgeD / 1.05f) * Mathf.Clamp01((exactD - 0.12f) / 0.70f);

                    float y;
                    if (exactD <= 0.01f)
                    {
                        // Flush just below walkable ContinuousFloor (-0.048) without leaving a visible step shadow
                        y = -0.052f;
                    }
                    else
                    {
                        // Smooth curved shelf extends organically 0.35m..1.55m past the grid edge, rounding all 90-deg corners
                        float organicD = Mathf.Max(0f, smoothD + n * 0.62f);
                        float shelfWidth = 0.85f + n * 0.35f;
                        float tSlope = Mathf.Clamp01((organicD - shelfWidth * 0.25f) / Mathf.Max(0.55f, shelfWidth + 1.15f));
                        float curve = tSlope * tSlope * (3f - 2f * tSlope);
                        y = Mathf.Lerp(-0.050f, -1.32f, curve) + n * 0.06f * (1f - curve);
                        y = Mathf.Lerp(y, -1.38f, bridgeCarve);
                    }

                    int idx = verts.Count;
                    verts.Add(new Vector3(wx, y, wz));
                    cols.Add(new Color32((byte)Mathf.RoundToInt(hotNear * 255f), 255, 255, 255));
                    vertMap[gk] = idx;
                    return idx;
                }

                foreach (var c in activeCells)
                {
                    float wx = (c.x + 0.5f) * step, wz = (c.y + 0.5f) * step;
                    EvalLandSdf(wx, wz, out float exactD, out float smoothD, out _, out _);
                    // Skip quads far inside solid floor or far out in deep lava
                    if (exactD <= 0.001f && smoothD <= 0.001f) continue;
                    if (smoothD > 3.6f) continue;

                    int v00 = GetShoreVert(c.x, c.y);
                    int v01 = GetShoreVert(c.x, c.y + 1);
                    int v11 = GetShoreVert(c.x + 1, c.y + 1);
                    int v10 = GetShoreVert(c.x + 1, c.y);
                    tris.Add(v00); tris.Add(v01); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v10);
                }

                if (verts.Count > 0)
                {
                    var shoreMesh = new Mesh { name = "Costa organica de basalto", indexFormat = IndexFormat.UInt32 };
                    shoreMesh.SetVertices(verts);
                    shoreMesh.SetColors(cols);
                    shoreMesh.SetTriangles(tris, 0);
                    shoreMesh.RecalculateNormals();
                    macroMeshes.Add(shoreMesh);

                    Material shoreMat;
                    var shoreShader = Resources.Load<Shader>("Pocket/PocketLavaShore");
                    if (shoreShader)
                    {
                        shoreMat = new Material(shoreShader) { name = "CostaBasaltoLavaMat" };
                        if (crustTex) shoreMat.SetTexture("_BaseMap", crustTex);
                        if (crustNrm) shoreMat.SetTexture("_BumpMap", crustNrm);
                        shoreMat.SetFloat("_LavaLevel", lavaY);
                        shoreMat.SetFloat("_ShoreGlow", 1.15f);
                        macroMaterials.Add(shoreMat);
                    }
                    else
                    {
                        shoreMat = primarySurface ? Shaded(primarySurface, 0.60f) : MaterialFor(Ink("271B19"));
                    }

                    var shoreGo = new GameObject("Costa organica de basalto", typeof(MeshFilter), typeof(MeshRenderer));
                    shoreGo.transform.SetParent(root, false);
                    shoreGo.GetComponent<MeshFilter>().sharedMesh = shoreMesh;
                    var sr = shoreGo.GetComponent<MeshRenderer>();
                    sr.sharedMaterial = shoreMat;
                    sr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // 3) 3D Swelling & Popping Molten Lava Bubbles + Expanding Rings + Molten Droplets across the visible lava rivers!
            {
                var bRng = new System.Random(6607);
                var bubbleSpots = new List<Vector3>();
                for (int rIdx = 0; rIdx < 2; rIdx++)
                {
                    for (float wx = (left - 3) * Board.Cell; wx <= (right + 3) * Board.Cell; wx += 2.65f)
                    {
                        float axisZ = -LavaAxis(wx / Board.Cell, rIdx) * Board.Cell;
                        for (int k = 0; k < 4; k++)
                        {
                            float px = wx + ((float)bRng.NextDouble() - 0.5f) * 2.4f;
                            float pz = axisZ + ((float)bRng.NextDouble() - 0.5f) * 18.0f;
                            EvalLandSdf(px, pz, out float exactD, out float smoothD, out _, out float bridgeD);
                            float n = ShoreNoise(px, pz);
                            float organicD = smoothD + n * 0.62f;
                            // Spawn strictly in open molten lava (clear of rocky shore & bridge decks)
                            if (exactD < 1.35f || organicD < 1.45f || bridgeD < 1.35f) continue;
                            // Keep bubbles closer to the playable shore & bridges where the player actually sees them
                            if (exactD > 13.5f && bRng.NextDouble() > 0.25) continue;
                            // Avoid overlapping bubbles
                            bool tooClose = false;
                            for (int j = Mathf.Max(0, bubbleSpots.Count - 28); j < bubbleSpots.Count; j++)
                            {
                                float ddx = bubbleSpots[j].x - px, ddz = bubbleSpots[j].z - pz;
                                if (ddx * ddx + ddz * ddz < 2.25f) { tooClose = true; break; }
                            }
                            if (!tooClose) bubbleSpots.Add(new Vector3(px, lavaY + 0.01f, pz));
                        }
                    }
                }
                if (bubbleSpots.Count > 0)
                {
                    var bubGo = new GameObject("Bolhas de lava 3D");
                    bubGo.transform.SetParent(root, false);
                    var comp = bubGo.AddComponent<PocketVolcanoBubbles>();
                    comp.Initialize(bubbleSpots, bRng);
                }
            }

            // 4) Warm fiery magma underglow lights near the bridges so lava illuminates basalt ledges & bridges.
            int glowCount = 0;
            foreach (var bridgeGroup in book.cells.Where(t => t.bridge).GroupBy(t => t.x))
            {
                if (glowCount >= 6) break;
                var mid = bridgeGroup.OrderBy(t => t.z).ElementAt(bridgeGroup.Count() / 2);
                Vector3 lp = board.Center(mid) + Vector3.up * 0.35f;
                Glow(lp, Ink("FF5514"), 14.5f, 2.5f, castShadows: false);
                glowCount++;
            }
        }

        // Marcos geográficos e cenários próprios por ecossistema (quebra áreas vazias sem bloquear rotas).
        void BuildBiomeLandmarks(System.Random random, Transform root)
        {
            var holder = new GameObject("MarcosDoEcossistema").transform;
            holder.SetParent(root, false);
            for (int areaId = 0; areaId < book.areas.Length; areaId++)
            {
                var area = book.areas[areaId];
                if (area == null) continue;
                var edgeTiles = book.cells.Where(t => t.area == areaId && !t.bridge && t.c == "." &&
                    Board.Directions.Any(d => !board.Tiles.ContainsKey(t.Key + d)) &&
                    !Board.Directions.Any(d => board.Tiles.ContainsKey(t.Key + d) && !board.Connected(t.Key, t.Key + d))).ToList();
                int quota = Mathf.Min(4, Mathf.Max(1, edgeTiles.Count / 6));
                for (int q = 0; q < quota && edgeTiles.Count > 0; q++)
                {
                    var t = edgeTiles[random.Next(edgeTiles.Count)];
                    edgeTiles.Remove(t);
                    Vector2Int outDir = Board.Directions.FirstOrDefault(d => !board.Tiles.ContainsKey(t.Key + d) && d != South);
                    if (outDir == Vector2Int.zero) continue;
                    Vector3 outVec = new Vector3(outDir.x, 0f, outDir.y);
                    Vector3 spot = board.Center(t) + outVec * 1.65f;
                    float yaw = Mathf.Atan2(-outVec.x, -outVec.z) * Mathf.Rad2Deg;
                    switch (selectedBook)
                    {
                        case 1: // Pântano: raízes, barris encalhados e lanternas de brejo
                            Model(q % 2 == 0 ? "dungeon/barrel_large" : "swamp/swamp_reeds", spot, holder, 1.3f, random.Next(360), maxFootprint: 1.5f);
                            break;
                        case 2: // Minas: pilhas de caixotes de minério e escoras de madeira
                            Model(q % 2 == 0 ? "dungeon/crates_stacked" : "bits/Wood_Plank_A", spot, holder, 1.35f, yaw, maxFootprint: 1.6f);
                            break;
                        case 3: // Areias: obeliscos de borda, palmeiras e urnas do templo
                            Model(q % 2 == 0 ? "worlds/sand_obelisk" : "worlds/sand_palm", spot + outVec * 0.9f, holder, 3.8f, yaw, maxFootprint: 2.2f);
                            break;
                        case 4: // Gelo: aglomerados de gelo e braseiros aquecendo o trajeto
                            Model(q % 2 == 0 ? "worlds/ice_spire" : "worlds/brazier", spot + outVec * 0.5f, holder, q % 2 == 0 ? 3.2f : 1.7f, yaw, maxFootprint: 1.9f);
                            break;
                        case 5: // Floresta: pedras musgosas e arbustos densos nas clareiras
                            Model(q % 2 == 0 ? "polytope/PT_Generic_Rock_01" : "polytope/PT_Generic_Shrub_01_green", spot + outVec * 0.4f, holder, 1.55f, random.Next(360), maxFootprint: 1.9f);
                            break;
                        case 6: // Vulcão: braseiros de ferro e espirais vulcânicas
                            Model(q % 2 == 0 ? "worlds/brazier" : "worlds/lava_spire", spot + outVec * 0.6f, holder, q % 2 == 0 ? 1.85f : 3.4f, yaw, maxFootprint: 2.0f);
                            break;
                        case 7: // Torre: estantes e pedestais arcanos nas bordas da espiral
                            Model(q % 2 == 0 ? "dungeon/shelf_small_candles" : "worlds/pedestal", spot + outVec * 0.3f, holder, 1.55f, yaw, maxFootprint: 1.5f);
                            break;
                    }
                }
            }
        }

        // Large surfaces are cut into 24 m pieces: in Forward each renderer takes only its
        // 8 nearest lights, so one book-wide mesh would ignore almost every torch.
        const float LightChunk = 24f;
        GameObject PublishMacro(MacroMesh batch, string name, Material material, Transform root)
        {
            if (batch.vertices.Count == 0 || !material) return null;
            var holder = new GameObject(name);
            holder.transform.SetParent(root,false);
            var pieces = new Dictionary<Vector2Int, List<int>>();
            for (int face = 0; face < batch.vertices.Count / 4; face++)
            {
                Vector3 mid = (batch.vertices[face*4] + batch.vertices[face*4+2]) * .5f;
                var key = new Vector2Int(Mathf.FloorToInt(mid.x / LightChunk), Mathf.FloorToInt(mid.z / LightChunk));
                if (!pieces.TryGetValue(key, out var list)) pieces[key] = list = new List<int>();
                list.Add(face);
            }
            foreach (var piece in pieces)
            {
                var vertices = new List<Vector3>(piece.Value.Count * 4);
                var uv = new List<Vector2>(piece.Value.Count * 4);
                var triangles = new List<int>(piece.Value.Count * 6);
                foreach (int face in piece.Value)
                {
                    int first = vertices.Count;
                    for (int j = 0; j < 4; j++) { vertices.Add(batch.vertices[face*4+j]); uv.Add(batch.uv[face*4+j]); }
                    for (int j = 0; j < 6; j++) triangles.Add(batch.triangles[face*6+j] - face*4 + first);
                }
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                macroMeshes.Add(mesh);
                var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(holder.transform,false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
            return holder;
        }

        sealed class MacroMesh
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Vector2> uv = new();
            public readonly List<int> triangles = new();

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                Vector3 normal = Vector3.Cross(b-a,c-a);
                bool steep = Mathf.Abs(normal.y) < normal.magnitude * .45f;
                for (int j = i; j < i+4; j++)
                {
                    Vector3 p = vertices[j];
                    uv.Add(new Vector2(steep ? p.x+p.z : p.x, steep ? p.y : p.z) * .14f);
                }
                triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
                triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
            }

            public void Quad(Vector3 p, float x, float z) => Face(
                p+new Vector3(-x,0,-z), p+new Vector3(-x,0,z), p+new Vector3(x,0,z), p+new Vector3(x,0,-z));

            public void Tile(Vector3 center, Vector2Int rise)
            {
                Vector3 Corner(int x,int z) => center + new Vector3(x*2.001f,(rise.x*x + rise.y*z) - .046f,z*2.001f);
                Face(Corner(-1,-1),Corner(-1,1),Corner(1,1),Corner(1,-1));
            }
        }
    }
}
