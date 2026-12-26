using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        readonly System.Collections.Generic.Dictionary<Vector2Int, Bounds> constructionColliders = new();

        void BuildRoomStructures(Transform parent)
        {
            var kits = new (string name, string frame, string detail)[] {
                ("Nicho funerário", "dungeon/wall_half", "dungeon/candle_triple"),
                ("Palafita", "bits/arch", "bits/Wood_Plank_A"),
                ("Escora de mina", "dungeon/wall_archedwindow_gated_scaffold", "bits/Stone_Chunks_Large"),
                ("Pórtico de arenito", "worlds/ruin_arch", "worlds/ruin_column"),
                ("Posto de vigia", "dungeon/wall_cracked", "hex/weaponrack"),
                ("Abrigo em ruínas", "worlds/ruin_arch", "bits/shrine_candles"),
                ("Forja entre muralhas", "dungeon/wall_half_endcap", "worlds/lava_anvil"),
                ("Colunata de estudo", "dungeon/wall_archedwindow_open", "dungeon/pillar_decorated")
            };
            var kit = kits[selectedBook];
            var entrances = book.joins.SelectMany(join => new[] { join.a.Key, join.b.Key }).ToHashSet();
            for (int area = 0; area < book.areas.Length; area++)
            {
                int index = area;
                var cells = book.cells.Where(tile => tile.area == index && tile.c == "." &&
                        string.IsNullOrEmpty(tile.up) && !tile.bridge)
                    .OrderBy(tile => unchecked((tile.x * 73856093) ^ (tile.z * 19349663))).ToArray();
                int target = selectedBook == 0 ? 1 : Mathf.Clamp(cells.Length / 10, 3, 5);
                int placed = 0;
                foreach (var tile in cells)
                {
                    if (entrances.Contains(tile.Key)) continue;
                    var center = board.Center(tile);
                    var edges = Board.Directions.Where(d => !board.Tiles.ContainsKey(tile.Key + d)).ToArray();
                    if (edges.Length == 0) continue;
                    var outward = new Vector3(edges[0].x, 0, edges[0].y);
                    var position = center + 1.28f * outward;
                    if (items.Any(item => Distance(item.position, position) < 1.35f) ||
                        constructionColliders.Values.Any(other => Distance(other.center, position) < 2.4f))
                        continue;
                    float yaw = Vector3.SignedAngle(Vector3.forward, outward, Vector3.up);
                    var structure = new GameObject(kit.name);
                    structure.transform.SetParent(parent, false);
                    structure.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
                    var frame = Model(kit.frame, position, structure.transform, 1.65f, yaw, true, 1.65f);
                    if (!frame) { Destroy(structure); continue; }
                    Model(kit.detail, position - .16f * outward, structure.transform, .8f, yaw, true, .8f);
                    if (selectedBook == 1)
                        Model("dungeon/floor_tile_large", position + Vector3.up * .07f, structure.transform, 1.62f, yaw, true, 1.62f);
                    var blocker = structure.AddComponent<BoxCollider>();
                    blocker.center = Vector3.up * .77f;
                    blocker.size = new Vector3(1.58f, 1.55f, 1.24f);
                    constructionColliders.Add(tile.Key, blocker.bounds);
                    if (++placed == target) break;
                }
            }
        }

        bool ConstructionBlocks(Vector3 from, Vector3 to)
        {
            const float clearance = .18f;
            if (!constructionColliders.TryGetValue(Board.Key(to), out var bounds) ||
                to.y + .25f < bounds.min.y || to.y > bounds.max.y) return false;
            bool Inside(Vector3 point) => point.x > bounds.min.x - clearance && point.x < bounds.max.x + clearance &&
                point.z > bounds.min.z - clearance && point.z < bounds.max.z + clearance;
            return Inside(to) && !Inside(from);
        }
    }
}
