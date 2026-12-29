using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        readonly Dictionary<Vector2Int, Bounds> constructionColliders = new();

        readonly struct StructurePiece
        {
            public readonly string model;
            public readonly Vector3 offset;
            public readonly float height, width, angle;
            public StructurePiece(string model, float x, float y, float z, float height, float width, float angle = 0)
            {
                this.model = model;
                offset = new Vector3(x, y, z);
                this.height = height;
                this.width = width;
                this.angle = angle;
            }
        }

        static StructurePiece Piece(string model, float x, float y, float z, float height, float width, float angle = 0)
            => new(model, x, y, z, height, width, angle);

        static readonly (string name, StructurePiece[] pieces)[][] StructureKits = {
            new[] { ("Nicho funerário", new[] { Piece("dungeon/wall_half",0,0,.64f,1.35f,2.5f), Piece("bits/coffin_decorated",0,0,-.33f,.55f,1.55f), Piece("dungeon/candle_triple",.78f,0,-.49f,.45f,.55f) }) },
            new[] {
                // v15: swamp kits are stilt decks, tents and camp props instead of medieval hex miniatures.
                ("Palafita", new[] { Piece("bits/post",-1.12f,0,1.02f,.78f,.3f), Piece("bits/post",1.12f,0,1.02f,.78f,.3f), Piece("bits/post",-1.12f,0,-.82f,.78f,.3f), Piece("bits/post",1.12f,0,-.82f,.78f,.3f), Piece("dungeon/floor_wood_large",0,.5f,.1f,.2f,2.6f), Piece("worlds/tent",0,.66f,.32f,1.75f,2.05f), Piece("swamp/cauldron",.82f,.66f,-.7f,.5f,.55f), Piece("bits/Wood_Plank_A",0,.12f,-1.55f,.13f,1.2f) }),
                ("Trapiche", new[] { Piece("bits/post",-1.05f,0,.95f,.7f,.3f), Piece("bits/post",1.05f,0,.95f,.7f,.3f), Piece("dungeon/floor_wood_large_dark",0,.32f,.15f,.18f,2.55f), Piece("bits/Wood_Log_A",-.55f,.5f,.62f,.5f,.6f,90), Piece("swamp/flask",.62f,.5f,.55f,.38f,.3f), Piece("bits/post_lantern",-.98f,.1f,-.72f,1.5f,.55f) }),
                ("Abrigo dos juncos", new[] { Piece("worlds/campfire",0,0,-.1f,.62f,1.05f), Piece("swamp/swamp_stump",-.95f,0,.45f,.62f,.8f), Piece("worlds/signpost",.95f,0,.55f,1.35f,.75f), Piece("swamp/swamp_reeds",-.7f,0,-.85f,1.1f,.9f), Piece("bits/Wood_Planks_Stack_Medium",.6f,0,-.88f,.43f,1.1f) }) },
            new[] {
                ("Andaime e trilho", new[] { Piece("hex/building_scaffolding",0,0,.34f,3.15f,2.60f), Piece("hex/wheelbarrow",.39f,.04f,-.67f,.68f,1.12f,25) }),
                ("Casa dos mineiros", new[] { Piece("hex/building_mine_red",0,0,.15f,2.75f,2.78f), Piece("bits/Stone_Chunks_Large",.84f,0,-.85f,.54f,.91f), Piece("bits/lantern_standing",-.82f,0,-.91f,.6f,.56f) }),
                ("Escoras da galeria", new[] { Piece("dungeon/wall_open_scaffold",0,0,.44f,2.73f,2.72f), Piece("polytope/PT_Ore_Rock_01",-.66f,0,-.36f,.9f,1.25f), Piece("dungeon/barrel_small",.82f,0,-.69f,.57f,.56f) }) },
            new[] {
                ("Tenda do oásis", new[] { Piece("hex/building_market_yellow",0,0,.13f,2.89f,2.76f), Piece("bits/Textiles_Stack_Large_Colored",.47f,0,-.76f,.64f,1.12f), Piece("worlds/sand_urn",-.92f,0,-.74f,.65f,.52f) }),
                ("Obelisco partido", new[] { Piece("worlds/sand_obelisk",-.26f,0,.28f,2.86f,1.14f), Piece("worlds/ruin_column",.61f,0,.18f,1.28f,.74f), Piece("dungeon/wall_broken",.13f,0,-.65f,.69f,2.52f) }),
                ("Pórtico enterrado", new[] { Piece("worlds/ruin_arch",0,0,.42f,2.6f,2.7f), Piece("worlds/sand_urn",.77f,0,-.68f,.86f,.82f), Piece("bits/Stone_Bricks_Stack_Medium",-.77f,0,-.69f,.58f,.93f) }) },
            new[] {
                ("Torre de vigia caída", new[] { Piece("hex/building_destroyed",0,0,.16f,2.52f,2.85f), Piece("hex/ladder",.78f,.04f,-.57f,.84f,1.11f,90), Piece("bits/Wood_Log_Stack",-.98f,0,-.54f,.77f,.83f) }),
                ("Barraca de inverno", new[] { Piece("hex/building_home_A_green",0,0,.24f,2.73f,2.68f), Piece("worlds/ice_spire",.81f,0,-.65f,1.05f,.58f), Piece("hex/flag_blue",-.83f,0,-.94f,2.05f,.72f) }),
                ("Muro de gelo", new[] { Piece("dungeon/wall_half_endcap",0,0,.47f,1.42f,2.76f), Piece("worlds/ice_spire",-.7f,0,-.19f,2.02f,.92f), Piece("worlds/ice_spire",.67f,0,-.39f,1.49f,.83f) }) },
            new[] {
                ("Mausoléu", new[] { Piece("bits/crypt",0,0,.25f,2.78f,2.73f), Piece("bits/shrine_candles",.73f,0,-.72f,.73f,.92f), Piece("bits/gravestone",-.81f,0,-.89f,.91f,.86f) }),
                ("Portão do cemitério", new[] { Piece("bits/arch",0,0,.45f,2.68f,2.45f), Piece("bits/fence_broken",-.59f,0,-.43f,1.14f,1.51f,90), Piece("bits/fence_pillar",.93f,0,-.67f,1.3f,.58f) }),
                ("Poço de pedra", new[] { Piece("dungeon/wall_half_endcap",0,0,.51f,1.12f,2.32f), Piece("dungeon/wall_half_endcap",0,0,-.51f,1.12f,2.32f,180), Piece("dungeon/wall_open_scaffold",0,.21f,.01f,2.34f,2.05f), Piece("hex/bucket_water",.67f,.45f,-.72f,.43f,.52f) }) },
            new[] {
                ("Forja", new[] { Piece("hex/building_blacksmith_red",0,0,.28f,2.9f,2.69f), Piece("worlds/lava_anvil",.59f,0,-.72f,.95f,1.05f), Piece("bits/Iron_Bars_Stack_Medium",-.73f,0,-.9f,.44f,1.01f) }),
                ("Altar das brasas", new[] { Piece("dungeon/wall_half_endcap",0,0,.61f,1.66f,2.77f), Piece("worlds/brazier",0,.05f,-.37f,1.85f,1.23f), Piece("worlds/lava_spire",-.86f,0,-.49f,1.4f,.71f) }),
                ("Muralha rachada", new[] { Piece("dungeon/wall_broken",0,0,.44f,2.16f,2.7f), Piece("worlds/lava_spire",.76f,0,-.55f,1.83f,1.05f), Piece("bits/Parts_Pile_Medium",-.65f,0,-.66f,.61f,.87f) }) },
            new[] {
                ("Colunata", new[] { Piece("dungeon/wall_archedwindow_open",0,0,.46f,3.2f,2.68f), Piece("dungeon/pillar_decorated",-.91f,0,-.65f,2.19f,.84f), Piece("dungeon/pillar_decorated",.91f,0,-.65f,2.19f,.84f) }),
                ("Estantes do cartógrafo", new[] { Piece("dungeon/shelf_large",0,0,.49f,2.95f,2.78f,180), Piece("worlds/tower_books",.73f,0,-.72f,.79f,.8f), Piece("dungeon/shelf_small_candles",-.87f,0,-.49f,1.08f,1.03f,90) }),
                ("Observatório", new[] { Piece("worlds/ruin_arch",0,0,.53f,3.09f,2.7f), Piece("worlds/tower_globe",0,0,-.49f,1.68f,1.33f), Piece("dungeon/candle_triple",-.9f,0,-.74f,.62f,.58f) }) },
        };

        void BuildRoomStructures(Transform parent)
        {
            var kits = StructureKits[selectedBook];
            var doors = StructureDoorLinks().SelectMany(link => new[] { (inside: link.a.Key, outside: link.b.Key), (inside: link.b.Key, outside: link.a.Key) });
            for (int area = 0; area < book.areas.Length; area++)
            {
                if (selectedBook == 5 && book.areas[area].key != "sala2") continue;
                int index = area;
                var center = ZoneCenter(index);
                var tiles = book.cells.Where(tile => tile.area == index && tile.c != "o").ToArray();
                var roomDoors = doors.Where(door => board.Tiles[door.inside].area == index && board.Tiles[door.outside].area != index).ToArray();
                var routes = BuildDoorRoutes(tiles, roomDoors.Select(door => door.inside).Distinct(), Board.Key(center));
                var candidates = tiles.Where(tile => tile.c == "." && !tile.bridge && string.IsNullOrEmpty(tile.up))
                    .Select(tile => (tile, point: board.Center(tile)))
                    .Where(option => Distance(option.point, center) >= 3.9f &&
                        items.All(item => Distance(item.position, option.point) >= 2.9f) &&
                        roomDoors.All(door => !InDoorApproach(option.tile.Key, door.inside, door.outside)))
                    .OrderBy(option => Mathf.Abs(Distance(option.point, center) - 7.1f) + (option.point.z < center.z ? .65f : 0))
                    .ToArray();

                int target = selectedBook is 0 or 5 ? 1 : tiles.Length >= 23 ? 3 : 2;
                var placed = new List<Vector3>();
                var used = new HashSet<Vector2Int>();
                foreach (float clearance in new[] { Board.Cell * 1.5f, Board.Cell * .55f })
                {
                    foreach (var option in candidates)
                    {
                        if (placed.Count >= target) break;
                        if (used.Contains(option.tile.Key)) continue;
                        // Pull the footprint toward the action while keeping the protected route open.
                        Vector3 inward = Flat(center - option.point).normalized;
                        Vector3 position = option.point + inward * 1.27f;
                        if (!Fits(position)) position = option.point;
                        if (!Fits(position)) continue;
                        if (HasMacroTerrain && !KeepsMacroRoutesOpen(option.tile.Key, position)) continue;

                        var kit = kits[(placed.Count + (index <= 1 ? 0 : index)) % kits.Length];
                        CreateStructure(parent, position, option.tile.Key, kit);
                        placed.Add(position);
                        used.Add(option.tile.Key);

                        bool Fits(Vector3 point) => routes.All(route => Distance(route, point) >= clearance + 1.48f) &&
                            Distance(center, point) >= 3.75f &&
                            placed.All(other => Distance(other, point) >= 4.05f) &&
                            items.All(item => Distance(item.position, point) >= 2.9f);
                    }
                }
            }
        }

        static bool InDoorApproach(Vector2Int tile, Vector2Int door, Vector2Int outside)
        {
            Vector2Int inward = door - outside;
            Vector2Int offset = tile - door;
            int depth = offset.x * inward.x + offset.y * inward.y;
            int side = offset.x * inward.y - offset.y * inward.x;
            return depth >= 0 && depth <= 1 && Mathf.Abs(side) <= 1;
        }

        List<Vector3> BuildDoorRoutes(Tile[] tiles, IEnumerable<Vector2Int> doors, Vector2Int center)
        {
            var room = tiles.Select(tile => tile.Key).ToHashSet();
            var routes = new List<Vector3>();
            foreach (var door in doors)
            {
                var queue = new Queue<Vector2Int>();
                var previous = new Dictionary<Vector2Int, Vector2Int> { [door] = door };
                queue.Enqueue(door);
                while (queue.Count > 0 && !previous.ContainsKey(center))
                {
                    Vector2Int key = queue.Dequeue();
                    foreach (var direction in Board.Directions)
                    {
                        Vector2Int next = key + direction;
                        if (!room.Contains(next) || !board.Connected(key, next) || !previous.TryAdd(next, key)) continue;
                        queue.Enqueue(next);
                    }
                }
                if (!previous.ContainsKey(center)) continue;
                for (var key = center; key != door; key = previous[key])
                {
                    Vector3 point = board.Center(board.Tiles[key]);
                    routes.Add(point);
                    routes.Add((point + board.Center(board.Tiles[previous[key]])) * .5f);
                }
                routes.Add(board.Center(board.Tiles[door]));
            }
            return routes;
        }

        bool KeepsMacroRoutesOpen(Vector2Int key, Vector3 point)
        {
            var bounds = new Bounds(point + Vector3.up * 1.19f, new Vector3(2.7f, 2.38f, 2.54f));
            constructionColliders[key] = bounds;
            var spawn = book.areas[0].anchor.Key;
            var reachable = MacroWalkable(spawn, null);
            bool open = book.areas.All(zone => reachable.Contains(zone.anchor.Key)) &&
                items.All(item => reachable.Contains(Board.Key(item.position)));
            constructionColliders.Remove(key);
            return open;
        }

        void CreateStructure(Transform parent, Vector3 point, Vector2Int key, (string name, StructurePiece[] pieces) kit)
        {
            var root = new GameObject(kit.name);
            root.transform.SetParent(parent, false);
            root.transform.position = point;
            removableStructures.Add((key, point, root));
            foreach (var piece in kit.pieces)
            {
                Vector3 piecePos = point + piece.offset;
                if (board.HasDunes) piecePos.y = board.HeightContinuous(piecePos.x, piecePos.z) + piece.offset.y;
                Model(piece.model, piecePos, root.transform, piece.height, piece.angle, maxFootprint: piece.width);
            }
            if (kit.name == "Andaime e trilho")
            {
                foreach (float x in new[] { -.42f, .42f })
                    Box("Trilho de ferro", point + new Vector3(x, .1f, -.25f), new Vector3(.1f, .14f, 2.72f), Ink("7C8790"), root.transform);
                for (int i = 0; i < 4; i++)
                    Box("Dormente", point + new Vector3(0, .048f, -.25f + (i - 1.5f) * .63f),
                        new Vector3(1.2f, .10f, .22f), Ink("644833"), root.transform);
            }
            var collider = root.AddComponent<BoxCollider>();
            collider.center = Vector3.up * 1.19f;
            collider.size = new Vector3(2.7f, 2.38f, 2.54f);
            constructionColliders[key] = new Bounds(point + collider.center, collider.size);
        }

        bool ConstructionBlocks(Vector3 from, Vector3 to, float radius = .24f)
        {
            var delta = to - from;
            float distance = delta.magnitude;
            if (distance < .001f) return false;
            var start = Board.Key(from);
            var end = Board.Key(to);
            var ray = new Ray(from + Vector3.up * .28f, delta / distance);
            if (selectedBook == 5 && ForestWallBlocks(ray, distance, radius)) return true;
            if (BridgeRailBlocks(ray, distance, radius)) return true;
            for (int x = Mathf.Min(start.x, end.x) - 1; x <= Mathf.Max(start.x, end.x) + 1; x++)
                for (int z = Mathf.Min(start.y, end.y) - 1; z <= Mathf.Max(start.y, end.y) + 1; z++)
                {
                    var key = new Vector2Int(x, z);
                    if (!constructionColliders.TryGetValue(key, out var bounds) &&
                        !terrainObstacles.TryGetValue(key, out bounds)) continue;
                    bounds.Expand(new Vector3(radius * 2f, 0, radius * 2f));
                    if (bounds.Contains(ray.origin))
                    {
                        if (bounds.Contains(to + Vector3.up * .28f) &&
                            Distance(to, bounds.center) <= Distance(from, bounds.center)) return true;
                        continue;
                    }
                    if (bounds.IntersectRay(ray, out float hit) && hit <= distance) return true;
                }
            return false;
        }

        Vector3 SteerAroundConstruction(Vector3 from, Vector3 goal)
        {
            // Replan on a local one-metre grid when an obstacle interrupts pursuit.
            Vector2Int start = new(Mathf.RoundToInt(from.x), Mathf.RoundToInt(from.z));
            Vector2Int end = new(Mathf.RoundToInt(goal.x), Mathf.RoundToInt(goal.z));
            var best = start;
            int bestDistance = (start - end).sqrMagnitude;
            var queue = new Queue<Vector2Int>();
            var previous = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            queue.Enqueue(start);

            Vector3 WorldPoint(Vector2Int point)
                => point == start ? from : new Vector3(point.x, board.Height(point.x, point.y), point.y);

            while (queue.Count > 0 && previous.Count < 520)
            {
                var cell = queue.Dequeue();
                var p = WorldPoint(cell);
                if (p.y > -99 && (cell - end).sqrMagnitude < bestDistance)
                {
                    best = cell;
                    bestDistance = (cell - end).sqrMagnitude;
                    if (bestDistance <= 1) break;
                }
                foreach (var direction in Board.Directions)
                {
                    var next = cell + direction;
                    if (previous.ContainsKey(next) || (next - start).sqrMagnitude > 144) continue;
                    var position = WorldPoint(next);
                    var a = Board.Key(p);
                    var b = Board.Key(position);
                    if (!board.Tiles.TryGetValue(b, out var tile) || tile.c == "o" ||
                        (a != b && !CanCross(a, b)) || ConstructionBlocks(p, position, .31f)) continue;
                    previous.Add(next, cell);
                    queue.Enqueue(next);
                }
            }
            if (best == start) return from;
            while (previous[best] != start) best = previous[best];
            return WorldPoint(best);
        }
    }
}
