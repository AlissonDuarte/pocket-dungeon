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
        readonly int boss;
        public Board(Book book)
        {
            boss = Array.FindIndex(book.areas, a => a.type == "chefe");
            Tiles = book.cells.ToDictionary(t => t.Key);
            foreach (var link in book.joins)
            {
                links[(link.a.Key,link.b.Key)] = link;
                links[(link.b.Key,link.a.Key)] = link;
            }
        }
        public static Vector2Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
        public static Vector2Int Rise(Tile t) => t.up switch {
            "n" => Vector2Int.down, "s" => Vector2Int.up, "e" => Vector2Int.right, "w" => Vector2Int.left, _ => Vector2Int.zero
        };
        public Vector3 Center(Point p) => new(p.x * Cell, Height(p.x * Cell, p.z * Cell), p.z * Cell);
        public float Height(float x, float z)
        {
            if (!Tiles.TryGetValue(Key(new Vector3(x, 0, z)), out var t)) return -100;
            var rise = Rise(t);
            float along = (x / Cell - t.x) * rise.x + (z / Cell - t.z) * rise.y;
            return (t.low + (rise == Vector2Int.zero ? 0 : along + .5f)) * Step;
        }
        public bool Connected(Vector2Int a, Vector2Int b, Func<int,bool> allowed = null)
        {
            if (!Tiles.TryGetValue(a,out var x) || !Tiles.TryGetValue(b,out var y)) return false;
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
