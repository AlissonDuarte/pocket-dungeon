using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // The Crypt's walls, stairs, pillars and torches, rebuilt with the same KayKit pieces,
    // sizes and places as the Godot room builder (room.gd: _stairs, _edges, _build_themed_wall,
    // _wall_decor_cripta, _torch). The map is already turned so north is the far side, like Godot.
    public sealed partial class PocketGame
    {
        static readonly Vector2Int North = Vector2Int.up, South = Vector2Int.down;
        readonly List<Vector3> torchSpots = new();
        static float Facing(Vector3 dir) => Vector3.SignedAngle(Vector3.forward, dir, Vector3.up);

        // A native-size piece under a holder that already carries the place, turn and stretch.
        GameObject NativeChild(string key, Transform holder)
        {
            if (!models.TryGetValue(key, out var asset)) models[key] = asset = Resources.Load<GameObject>("Pocket/Models/" + key);
            if (!asset) return null;
            var result = Instantiate(asset, holder, false);
            result.name = asset.name;
            result.transform.localPosition = asset.transform.localPosition;
            result.transform.localRotation = asset.transform.localRotation;
            result.transform.localScale = asset.transform.localScale;
            ApplyModelSurfaces(key, result.GetComponentsInChildren<Renderer>());
            return result;
        }

        Transform Holder(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.SetPositionAndRotation(position, rotation);
            holder.localScale = scale;
            return holder;
        }

        // Godot: holder turned toward the climb, "stairs" at z=-TILE/2, scale (0.8, 0.5, 1).
        void CryptStairs(Tile t, Vector3 center, Transform parent)
        {
            var r = Board.Rise(t);
            var climb = new Vector3(r.x, 0, r.y);
            float floorY = t.low * Board.Step;
            var holder = Holder("Escada", parent, new Vector3(center.x, floorY, center.z) + climb * (Board.Cell / 2),
                Quaternion.LookRotation(-climb), new Vector3(.8f, (Board.Step + .06f) / 5.1f, 1f));
            NativeChild("dungeon/stairs", holder);
        }

        // Light posts in the corridors between rooms (Godot: tiki + flame light on 52% of flat links).
        void CryptLinkPost(Tile t, Vector3 center, Transform parent, System.Random rng)
        {
            if (!string.IsNullOrEmpty(t.up) || rng.NextDouble() >= .52) return;
            bool runsNorthSouth = board.Connected(t.Key, t.Key + North) || board.Connected(t.Key, t.Key + South);
            var spot = center + (runsNorthSouth ? new Vector3(1.55f, 0, 0) : new Vector3(0, 0, 1.55f));
            NativeModel("worlds/tiki", spot, parent, 1, 0);
            torchFlameSpots.Add(spot + Vector3.up * 2.25f);
            Torchlight(spot + Vector3.up * 2.55f, 1.9f, 6.5f);
        }

        // One side of a Crypt cell that does not open to its neighbour.
        void CryptEdge(Tile t, Vector3 center, Vector2Int d, Transform parent, System.Random rng)
        {
            var outward = new Vector3(d.x, 0, d.y);
            var other = t.Key + d;
            bool hasNeighbour = board.Tiles.TryGetValue(other, out var next);

            if (!hasNeighbour)
            {
                var rock = NativeModel("worlds/cliff", center + outward * 1.9f + Vector3.down * (string.IsNullOrEmpty(t.up) ? .3f : 0),
                    parent, 1, Facing(outward));
                if (rock) TintRenderers(rock, Ink(theme.cliff));
            }
            if (!string.IsNullOrEmpty(t.up))
            {
                var r = Board.Rise(t);
                if (d == r || d == -r) return;
            }

            if (t.area < 0)
            {
                if (hasNeighbour && next.area >= 0 && d != North) return; // the room's wall already closes this side

                // Corridors: a wooden rail, tilted to follow the stairs.
                var spot = center + outward * 1.9f;
                var turn = Quaternion.LookRotation(outward);
                if (!string.IsNullOrEmpty(t.up))
                {
                    var r = Board.Rise(t);
                    var climb = new Vector3(r.x, 0, r.y);
                    float tilt = Mathf.Atan(.5f) * Mathf.Rad2Deg * Mathf.Sign(Vector3.Dot(turn * Vector3.right, climb));
                    spot.y = t.low * Board.Step + Board.Step / 2;
                    turn *= Quaternion.Euler(0, 0, tilt);
                }
                NativeChild("worlds/fence", Holder("Corrimão", parent, spot, turn, Vector3.one));
                return;
            }

            // A wall between two cells is built once, on the line between them.
            if (hasNeighbour)
            {
                if (next.area < 0 && d == South)
                {
                    NativeModel("dungeon/barrier", center + outward * 1.8f, parent, 1, Facing(outward));
                    return;
                }
                if (next.area >= 0 && (d == South || d == Vector2Int.left)) return;
                bool lowSide = d != North && (board.Tiles.ContainsKey(other + North) || !board.Tiles.ContainsKey(t.Key + South));
                CryptWall(t, center, outward, 2f, parent, rng, d == North, lowSide);
                return;
            }

            if (d == South)
            {
                NativeModel("dungeon/barrier", center + outward * 1.8f, parent, 1, Facing(outward));
                return;
            }
            bool low = d != North && (board.Tiles.ContainsKey(other + North) || !board.Tiles.ContainsKey(t.Key + South));
            CryptWall(t, center, outward, 2.5f, parent, rng, d == North, low);
        }

        void CryptWall(Tile t, Vector3 center, Vector3 outward, float reach, Transform parent, System.Random rng, bool north, bool low)
        {
            string key = rng.Next(4) == 3 ? "dungeon/wall_cracked" : "dungeon/wall";
            // The rng draws stay in the same order as v14, so the torches and banners keep their places.
            bool torch = north && rng.NextDouble() < .45;
            bool banner = north && !torch && rng.NextDouble() < .6;
            // v15: broken walls, gated windows and shelves picked by a position hash.
            int variety = Hash(t.Key.x * 4 + Mathf.RoundToInt(outward.x), t.Key.y * 4 + Mathf.RoundToInt(outward.z));
            if (low) { if (variety % 5 == 1) key = "dungeon/wall_broken"; }
            else if (!north)
                key = (variety % 9) switch { 1 => "dungeon/wall_broken", 4 => "dungeon/wall_archedwindow_gated", 7 => "dungeon/wall_shelves", _ => key };
            else if (torch) { if (variety % 3 == 1) key = "dungeon/wall_cracked"; }
            else if (variety % 4 == 1) { key = "dungeon/wall_archedwindow_gated"; banner = false; }
            else if (variety % 4 == 3 && !banner) key = "dungeon/wall_broken";
            else if (variety % 4 == 2) key = "dungeon/wall_cracked";
            var holder = Holder("Muralha", parent, center + outward * reach, Quaternion.LookRotation(-outward),
                new Vector3(1, low ? .4f : 1, 1));
            NativeChild(key, holder);
            if (!north) return;
            // Godot _wall_decor_cripta: torch (45%) or banner (60% of the rest) on the far wall.
            var face = center + outward * (reach - .5f);
            if (torch)
            {
                var spot = face + Vector3.up * 2.2f;
                NativeModel("dungeon/torch_mounted", spot, parent, 1, 180);
                var flame = Primitive(PrimitiveType.Sphere, "Chama", spot + new Vector3(0, .75f, -.42f), new Vector3(.34f, .5f, .34f), Color.white, parent);
                var glow = flame.GetComponent<Renderer>();
                glow.sharedMaterial = FlameMaterial();
                glow.shadowCastingMode = ShadowCastingMode.Off;
                torchFlameSpots.Add(spot + new Vector3(0, .75f, -.42f));
                Torchlight(spot + new Vector3(0, .95f, -.9f), 2.6f, 7.5f);
            }
            else if (banner)
                NativeModel("dungeon/banner_patternA_blue", face + outward * .15f, parent, 1, 180);
        }

        Material flameMaterial;
        Material FlameMaterial()
        {
            if (flameMaterial) return flameMaterial;
            flameMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var hot = Color.Lerp(TorchColor(), new Color(1, .85f, .3f), .35f);
            flameMaterial.color = hot * 1.25f;
            flameMaterial.SetColor("_BaseColor", hot * 1.25f);
            flameMaterial.enableInstancing = true;
            return flameMaterial;
        }

        // Open-air books: a lit post at two corners of every area, in the biome's own flame colour.
        void MacroTorchPosts(Transform parent)
        {
            string post = book.theme == "torre" || book.theme == "gelo" ? "dungeon/torch_lit" : selectedBook == 5 ? "bits/post_lantern" : "worlds/tiki";
            var corners = new[] { new Vector3(3.4f, 0, 3.4f), new Vector3(-3.4f, 0, -3.4f) };
            for (int i = 0; i < book.areas.Length; i++)
            {
                if (selectedBook == 5 && book.areas[i].key is not ("inicio" or "bau" or "jaulas" or "preparo" or "tesouro")) continue;
                var anchor = book.areas[i].anchor;
                if (anchor == null) continue;
                foreach (var c in corners)
                {
                    var spot = board.Center(anchor) + c;
                    if (!board.Tiles.TryGetValue(Board.Key(spot), out var tile) || tile.c == "o" || !string.IsNullOrEmpty(tile.up)) continue;
                    spot.y = board.Height(spot.x, spot.z);
                    if (torchSpots.Exists(o => (Flat(o - spot)).sqrMagnitude < 7.2f * 7.2f)) continue;
                    var model = NativeModel(post, spot, parent, 1, 0);
                    if (!model) continue;
                    torchFlameSpots.Add(spot + Vector3.up * 2.25f);
                    Torchlight(spot + Vector3.up * 2.55f, 1.7f, 6.5f);
                    if (selectedBook == 5) break;
                }
            }
        }

        // Warm torch light. Like Godot's _maybe_accent_light, lights keep 7 m apart so the scene stays fast.
        void Torchlight(Vector3 p, float intensity, float range)
        {
            foreach (var other in torchSpots)
                if ((other - p).sqrMagnitude < 7.2f * 7.2f) return;
            torchSpots.Add(p);
            var light = new GameObject("Tocha", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(world);
            light.transform.position = p;
            light.type = LightType.Point;
            light.color = TorchColor();
            light.range = range * TorchReach;
            light.intensity = intensity * TorchBoost;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            PocketDungeon.Art.TorchFlicker.Add(light);
        }

        // v13: the owner asked for yellow-orange light in every book, so the biome flame only tints it.
        Color TorchColor() => Color.Lerp(Ink(theme?.flame ?? "FFA24D"), Ink("FFA24D"), .85f);

        // v13: the scene is dark, so torches are the light that stands out.
        const float TorchBoost = 1.9f, TorchReach = 1.25f;

        // A small warm lantern on the traveller keeps the hero, nearby enemies and warnings readable in the dark.
        void HeroLantern(Transform body)
        {
            var light = new GameObject("Lanterna do viajante", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(body, false);
            light.transform.localPosition = new Vector3(0, 3.4f, -1.2f);
            light.type = LightType.Point;
            light.color = Ink("FFC58A");
            light.range = 8.5f;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
        }

        // Keeps the hero a body's width away from Crypt walls, rails and barriers.
        Vector3 KeepOffCryptWalls(Vector3 p)
        {
            if (HasMacroTerrain || selectedBook != 0 || board == null) return p;
            var key = Board.Key(p);
            if (!board.Tiles.TryGetValue(key, out var t)) return p;
            float cx = key.x * Board.Cell, cz = key.y * Board.Cell;
            foreach (var d in Board.Directions)
            {
                if (board.Connected(key, key + d)) continue;
                if (!string.IsNullOrEmpty(t.up)) { var r = Board.Rise(t); if (d == r || d == -r) continue; }
                bool has = board.Tiles.TryGetValue(key + d, out var n);
                float limit = t.area < 0 ? (has && n.area >= 0 && d != North ? 1.12f : 1.6f)
                    : !has ? (d == South ? 1.45f : 1.62f)
                    : n.area < 0 && d == South ? 1.45f : 1.12f;
                if (d.x > 0) p.x = Mathf.Min(p.x, cx + limit);
                if (d.x < 0) p.x = Mathf.Max(p.x, cx - limit);
                if (d.y > 0) p.z = Mathf.Min(p.z, cz + limit);
                if (d.y < 0) p.z = Mathf.Max(p.z, cz - limit);
            }
            return p;
        }
    }
}
