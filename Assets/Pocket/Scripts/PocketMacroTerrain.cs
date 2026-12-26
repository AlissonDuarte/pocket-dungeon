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
            foreach (var group in book.joins.Where(link => link.locks is { Length: > 0 })
                .GroupBy(link => string.Join(",", link.locks)))
            {
                var strips = new MacroMesh();
                foreach (var link in group)
                {
                    Vector3 a = board.Center(link.a), b = board.Center(link.b);
                    Vector3 midpoint = (a + b) * .5f;
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 rune = midpoint + new Vector3(a.z != b.z ? i : 0, 0, a.x != b.x ? i : 0);
                        rune.y = board.Height(rune.x,rune.z) + .038f;
                        strips.Quad(rune, .17f, .17f);
                    }
                }
                var model = PublishMacro(strips, "Marcas do selo", MaterialFor(Ink("E7AA69")), world);
                macroWards.Add((model, group.First().locks));
            }
            BuildBossWard();
            UpdateMacroWards();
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
            System.Random random)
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
            if (selectedBook != 2 && !(selectedBook == 6 && tile.c is "a" or "b"))
                floor.Add(tile);

            if (tile.c == "o")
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
                terrainObstacles[tile.Key] = new Bounds(center + Vector3.up * 1.4f, new Vector3(2.55f, 2.8f, 2.55f));
            }
            if (selectedBook == 1 && tile.c == "m" && (tile.x * 19 + tile.z * 23) % 29 == 0)
            {
                Model("swamp/swamp_reeds", center + new Vector3(.55f, 0, .52f), root,
                    1.2f + (float)random.NextDouble() * .8f, random.Next(360), maxFootprint: 2.75f);
            }
            if (tile.c == "R")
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
                // Paving, column plinths and quicksand keep the temple and the
                // open desert readable from above, even without colour.
                var paving = new MacroMesh();
                var aisle = new MacroMesh();
                var quicksand = new MacroMesh();
                foreach (Tile tile in book.cells)
                {
                    Vector3 center = board.Center(tile);
                    if (tile.c == "q") quicksand.Quad(center + Vector3.up * .035f, 2.01f, 2.01f);
                    else if (tile.z >= 1)
                        (Mathf.Abs(tile.x) <= 1 ? aisle : paving).Quad(center + Vector3.up * .03f, 2.001f, 2.001f);
                    if (tile.c == "o")
                        Box("Base de coluna", center + Vector3.up * .2f, new Vector3(2.5f,.4f,2.5f), Ink("5E4634"), root);
                }
                PublishMacro(paving, "Lajes do templo", Shaded(primarySurface, .84f), root);
                PublishMacro(aisle, "Eixo central do templo", Shaded(primarySurface, .62f), root);
                PublishMacro(quicksand, "Areia movediça", Shaded(primarySurface, .7f), root);
            }

            if (selectedBook == 6)
            {
                var heat = new MacroMesh();
                foreach (Tile tile in book.cells)
                    if (tile.c is "a" or "b") heat.Tile(board.Center(tile), Vector2Int.zero);
                PublishMacro(heat,"Faixas de calor",secondarySurface,root);

                var lava = new MacroMesh();
                for (int x = left - marginX; x < right + marginX; x++)
                    for (int i = 0; i < 2; i++)
                    {
                        float y = -1.12f;
                        float u = x * Board.Cell, v = (x + 1) * Board.Cell;
                        float a = LavaAxis(x,i) * Board.Cell, b = LavaAxis(x+1,i) * Board.Cell;
                        lava.Face(new Vector3(u,y,a-8.9f),new Vector3(u,y,a+8.9f),
                            new Vector3(v,y,b+8.9f),new Vector3(v,y,b-8.9f));
                    }
                PublishMacro(lava,"Dois rios de lava",secondarySurface,root);
            }

            var landscape = new MacroMesh();
            // Bulk terrain uses one indexed surface, with material in world coordinates.
            // None of these surfaces adds a walkable tile.
            for (int x = left - marginX; x < right + marginX; x++)
                for (int z = bottom - 12; z < top + 12; z++)
                {
                    if (selectedBook == 2 && board.Tiles.ContainsKey(new Vector2Int(x,z))) continue;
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
                    if (selectedBook == 6 && Mathf.Min(Mathf.Abs(jz - LavaAxis(jx, 0)), Mathf.Abs(jz - LavaAxis(jx, 1))) < 3.0f) continue;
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
            bool close = false;
            for (int a = -1; a <= 1 && !close; a++)
                for (int b = -1; b <= 1 && !close; b++)
                    close = board.Tiles.ContainsKey(new Vector2Int(gx+a, gz+b));
            float y = selectedBook switch
            {
                1 => -.72f + gentle*.14f,
                2 => (z < -8 ? 0 : z < 6 ? 4 : 6) + 2.6f + gentle * 1.25f,
                3 => close ? -1f : -1.7f + gentle * 2.15f,
                4 => close ? -3.1f : -4.6f + gentle * 1.7f,
                5 => -.78f + gentle*.34f,
                6 => -3.4f + gentle * .43f,
                _ => -18f + gentle * 2.4f
            };
            return new Vector3(x * Board.Cell,y,z * Board.Cell);
        }

        void BuildMacroBanks(Transform root)
        {
            if (selectedBook is 1 or 5 or 6) return;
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
