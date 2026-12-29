using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    [Serializable] public class AtlasData { public Book[] books; public Foe[] enemies, bosses; public Theme[] themes; public GearNames[] gear; }
    [Serializable] public class GearNames { public string[] arma, armadura, amuleto; }
    [Serializable] public class Point { public int x, z; public Vector2Int Key => new(x, z); }
    [Serializable] public class Tile : Point { public string c, up; public int low, area; public bool bridge; }
    [Serializable] public class Link { public Point a, b; public int gate; public int[] locks; }
    [Serializable] public class Wave { public string[] kinds; }
    [Serializable] public class Zone
    {
        public string key, name, type, pillar;
        public Wave[] waves;
        public Point entry, anchor;
        public int parent, plates;
        public bool optional, spikes, rocks, race, dark, darts, cold;
        public float hold;
    }
    [Serializable] public class Quest { public int source, pedestal, opens; public string item; }
    [Serializable] public class Shortcut { public int source, destination; }
    [Serializable] public class Book
    {
        public string theme, boss, title;
        public float hp, dmg;
        public bool macro;
        public Tile[] cells;
        public Link[] joins;
        public Zone[] areas;
        public Quest[] quests;
        public Shortcut[] jumps;
    }
    [Serializable] public class Foe
    {
        public string id, title, model, attack, touch, color;
        public float hp, dmg, speed, reach, windup, rest, scale, radius;
        public int gold;
        public bool fly, heavy, elite, trail;
        public string[] near, far, p2, p3;
        public Wave[] helpers;
    }
    [Serializable] public class Prop { public string model; public float scale; }
    [Serializable] public class ZoneProps { public string zone; public Prop[] props; }
    [Serializable] public class Theme
    {
        public string id, tint, sky, sun, flame, cliff, pillar, arch, style, wall_mode, ambient;
        public string[] floor, walls;
        public Prop[] props, edge_props, rim_deco, ground_deco, hub_pillars, trees, vista_far;
        public ZoneProps[] zoneProps;
        public string beacon_item,beacon_color;
        public float sun_energy, ambient_energy;
    }

    public sealed class Board
    {
        public const float Cell = 4, Step = 2;
        public static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        public readonly Dictionary<Vector2Int, Tile> Tiles;
        readonly Dictionary<(Vector2Int, Vector2Int), Link> links = new();
        readonly HashSet<(Vector2Int, Vector2Int)> blockedEdges = new();
        readonly int boss;
        public readonly string Theme;
        public Board(Book book)
        {
            Theme = book.theme ?? "";
            boss = Array.FindIndex(book.areas, a => a.type == "chefe");
            Tiles = book.cells.ToDictionary(t => t.Key);
            foreach (var link in book.joins)
            {
                links[(link.a.Key,link.b.Key)] = link;
                links[(link.b.Key,link.a.Key)] = link;
            }
        }
        static (Vector2Int, Vector2Int) OrderedEdge(Vector2Int a, Vector2Int b) =>
            a.x < b.x || (a.x == b.x && a.y < b.y) ? (a, b) : (b, a);
        public void BlockEdge(Vector2Int a, Vector2Int b) => blockedEdges.Add(OrderedEdge(a, b));
        public bool IsEdgeBlocked(Vector2Int a, Vector2Int b) => blockedEdges.Contains(OrderedEdge(a, b));
        public static Vector2Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
        public static Vector2Int Rise(Tile t) => t.up switch {
            "n" => Vector2Int.down, "s" => Vector2Int.up, "e" => Vector2Int.right, "w" => Vector2Int.left, _ => Vector2Int.zero
        };
        public bool HasDunes => Theme == "areias" || Theme == "gelo";

        public static float Smooth01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        // Smooth bilinear sampling of a tile-type mask (e.g. "q" quicksand troughs or "i" frozen lake basin)
        // over a 1.5-tile neighborhood so dunes slope down gently into basins with zero hard edges.
        float SmoothTileMask(float x, float z, string cellType)
        {
            float gx = x / Cell;
            float gz = z / Cell;
            int cx = Mathf.FloorToInt(gx);
            int cz = Mathf.FloorToInt(gz);
            float fx = gx - cx;
            float fz = gz - cz;
            float Sample(int ix, int iz)
            {
                float sum = 0f, wSum = 0f;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        float w = (dx == 0 && dz == 0) ? 2.4f : (dx == 0 || dz == 0) ? 1.1f : 0.6f;
                        if (Tiles.TryGetValue(new Vector2Int(ix + dx, iz + dz), out var n) && n.c == cellType)
                            sum += w;
                        wSum += w;
                    }
                return sum / wSum;
            }
            float m00 = Sample(cx, cz);
            float m10 = Sample(cx + 1, cz);
            float m01 = Sample(cx, cz + 1);
            float m11 = Sample(cx + 1, cz + 1);
            return Mathf.Lerp(Mathf.Lerp(m00, m10, fx), Mathf.Lerp(m01, m11, fx), fz);
        }

        /// <summary>
        /// Continuous 3D dune/drift relief for Sands ("areias") and Ice ("gelo"):
        /// gives clear bases/troughs, climbing slopes, and sunlit wind-carved crests.
        /// </summary>
        public float DuneHeight(float x, float z)
        {
            if (Theme == "areias")
            {
                // Transverse wind-sculpted desert sand dunes (~32m ridge spacing so base, slope, crest & slipface
                // are all clearly visible and felt on-screen while traversing the desert!).
                float wx = x * 0.140f + z * 0.082f;
                float warp = 1.35f * Mathf.Sin(z * 0.048f - x * 0.032f) + 0.65f * Mathf.Cos(x * 0.036f + z * 0.042f);
                float phase = wx + warp;
                // Asymmetric barchan dune profile: gentle sunlit windward slope, crisp wind-carved crest, steeper leeward slipface!
                float asym = Mathf.Sin(phase + 0.42f * Mathf.Sin(phase));
                float ridge = 1f - Mathf.Sqrt(asym * asym + 0.035f); // smooth peaked crest at 0..1
                float primaryDune = Mathf.Pow(Mathf.Clamp01(ridge), 1.15f);
                float crossDune = 0.5f + 0.5f * Mathf.Cos(x * 0.062f - z * 0.095f + 0.9f * Mathf.Sin(x * 0.035f));
                float macroSwell = 0.5f + 0.5f * Mathf.Sin(x * 0.022f + z * 0.018f);
                float h = primaryDune * 3.15f + crossDune * 1.15f + macroSwell * 0.65f;

                // After Z-flip, the sandstone temple precinct sits at z <= -48m; sand still drifts softly into its courtyard,
                // then rises to full sweeping dunes across the open desert (z > -44m).
                float desertMask = Mathf.Lerp(0.22f, 1.0f, Smooth01(-58f, -38f, z));
                // Quicksand pools naturally in the low inter-dune basins.
                float qMask = SmoothTileMask(x, z, "q");
                return h * desertMask * (1f - qMask * 0.88f);
            }
            if (Theme == "gelo")
            {
                // Distinct arctic katabatic snowdrifts & sculpted glacial ridges (~36m spacing) surrounding the sunken frozen lake.
                float gx = x * 0.118f - z * 0.128f;
                float warp = 1.25f * Mathf.Sin(x * 0.042f + z * 0.046f) + 0.55f * Mathf.Cos(z * 0.052f - x * 0.030f);
                float phase = gx + warp;
                float asym = Mathf.Sin(phase - 0.36f * Mathf.Sin(phase));
                float ridge = 1f - Mathf.Sqrt(asym * asym + 0.045f);
                float snowDrift = Mathf.Pow(Mathf.Clamp01(ridge), 1.10f);
                float glacialHill = 0.5f + 0.5f * Mathf.Cos(x * 0.055f + z * 0.078f + 0.8f * Mathf.Sin(z * 0.032f));
                float alpineSwell = 0.5f + 0.5f * Mathf.Sin(x * 0.024f - z * 0.020f);
                float h = snowDrift * 3.05f + glacialHill * 1.25f + alpineSwell * 0.70f;

                // Snow dunes slope smoothly down to the flat mirror-ice frozen lake basin (y = 0).
                float iceMask = SmoothTileMask(x, z, "i");
                return h * (1f - Smooth01(0.08f, 0.78f, iceMask));
            }
            return 0f;
        }

        public float HeightContinuous(float x, float z) => HasDunes ? DuneHeight(x, z) : 0f;

        public Vector3 NormalAt(float x, float z)
        {
            if (!HasDunes) return Vector3.up;
            const float e = 0.40f;
            float hx = DuneHeight(x + e, z) - DuneHeight(x - e, z);
            float hz = DuneHeight(x, z + e) - DuneHeight(x, z - e);
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        public Vector3 Center(Point p) => new(p.x * Cell, Height(p.x * Cell, p.z * Cell), p.z * Cell);
        public float Height(float x, float z)
        {
            if (!Tiles.TryGetValue(Key(new Vector3(x, 0, z)), out var t)) return -100;
            var rise = Rise(t);
            float along = (x / Cell - t.x) * rise.x + (z / Cell - t.z) * rise.y;
            float baseY = (t.low + (rise == Vector2Int.zero ? 0 : along + .5f)) * Step;
            return HasDunes && rise == Vector2Int.zero ? baseY + DuneHeight(x, z) : baseY;
        }
        public bool Connected(Vector2Int a, Vector2Int b, Func<int,bool> allowed = null)
        {
            if (!Tiles.TryGetValue(a,out var x) || !Tiles.TryGetValue(b,out var y)) return false;
            if (blockedEdges.Contains(OrderedEdge(a, b))) return false;
            if (links.TryGetValue((a,b),out var link))
            {
                if (allowed == null) return true;
                // Every entrance to the boss answers to the book's mandatory mission.
                if (x.area != y.area && y.area == boss && !allowed(boss)) return false;
                if (link.locks != null && link.locks.Length > 0)
                {
                    foreach (int gate in link.locks)
                        if (!allowed(gate)) return false;
                    return true;
                }
                return link.gate < 0 || allowed(link.gate);
            }
            if (x.area != y.area || x.area < 0) return false;
            var d = b-a;
            float edgeX = x.low + Edge(Rise(x),d), edgeY = y.low + Edge(Rise(y),-d);
            return Mathf.Abs(edgeX-edgeY) <= .51f;
        }
        static float Edge(Vector2Int rise,Vector2Int d) => rise == Vector2Int.zero ? 0 : rise == d ? 1 : rise == -d ? 0 : .5f;
    }
}
