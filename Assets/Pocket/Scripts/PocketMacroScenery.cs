using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // v13: the Godot scenery pattern of the Crypt (tall decorated walls, torches, banners, Godot stairs)
    // carried to the open books. Only the outer border of each route gets a piece, so the approved
    // geography (Mine tunnels, Tower spiral, Marsh causeways...) stays as it is.
    // The side toward the camera stays low so the hero is never hidden.
    public sealed partial class PocketGame
    {
        void MacroBorders(Transform root)
        {
            var rng = new System.Random(9100 + selectedBook * 37); // own dice: other scenery keeps its places
            var border = new GameObject("Bordas altas do bioma").transform;
            border.SetParent(root, false);
            var blockedPairs = new System.Collections.Generic.HashSet<(Vector2Int, Vector2Int)>();
            foreach (var t in book.cells)
            {
                var center = board.Center(t);
                var rise = Board.Rise(t);
                foreach (var d in Board.Directions)
                {
                    var nextKey = t.Key + d;
                    var outward = new Vector3(d.x, 0, d.y);
                    if (board.Tiles.ContainsKey(nextKey))
                    {
                        // Dois tiles vizinhos sem passagem (ex.: divisórias de área na Floresta/Areias/Torre):
                        // nunca deixar bloqueio invisível — coloca barricada/divisória do bioma uma única vez por aresta.
                        if (!board.Connected(t.Key, nextKey, null))
                        {
                            var a = t.Key.x < nextKey.x || (t.Key.x == nextKey.x && t.Key.y < nextKey.y) ? t.Key : nextKey;
                            var b = a == t.Key ? nextKey : t.Key;
                            if (blockedPairs.Add((a, b)))
                            {
                                Vector3 mid = (center + board.Center(board.Tiles[nextKey])) * 0.5f;
                                mid.y = Mathf.Max(center.y, board.Center(board.Tiles[nextKey]).y);
                                PlaceBiomeBarricade(mid, outward, border, rng, isTemporaryLock: false);
                            }
                        }
                        continue;
                    }
                    if (t.bridge)
                    {
                        // Ponte com extremidade/lateral sem passagem fora dos vãos v16: guarda-corpo/barricada visível.
                        if (selectedBook != 1 && selectedBook != 6)
                            Model("worlds/fence", center + outward * 1.92f, border, 1.15f, Facing(outward), fitFootprint: true, maxFootprint: 3.7f);
                        continue;
                    }
                    if (rise != Vector2Int.zero)
                    {
                        if (d == rise || d == -rise) continue;
                        StairRail(t, center, outward, border);
                        continue;
                    }
                    BorderPiece(t, center, d, outward, border, rng);
                }
            }
            foreach (var r in border.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = ShadowCastingMode.Off; // keeps the frame rate of v12
        }

        // Godot stairs, as in the Crypt, for the books that climb (Mine galleries, Tower spiral).
        void MacroStairs(Tile t, Vector3 center, Transform root)
        {
            CryptStairs(t, center, root);
        }

        void StairRail(Tile t, Vector3 center, Vector3 outward, Transform parent)
        {
            var r = Board.Rise(t);
            var climb = new Vector3(r.x, 0, r.y);
            var turn = Quaternion.LookRotation(outward);
            float tilt = Mathf.Atan(.5f) * Mathf.Rad2Deg * Mathf.Sign(Vector3.Dot(turn * Vector3.right, climb));
            var spot = center + outward * 1.9f;
            spot.y = t.low * Board.Step + Board.Step / 2;
            NativeChild("worlds/fence", Holder("Corrimão", parent, spot, turn * Quaternion.Euler(0, 0, tilt), Vector3.one));
        }

        void BorderPiece(Tile t, Vector3 center, Vector2Int d, Vector3 outward, Transform parent, System.Random rng)
        {
            bool cameraSide = d == South;
            bool far = d == North;
            var edge = center + outward * 2f;
            float yaw = Facing(outward);
            double roll = rng.NextDouble(), roll2 = rng.NextDouble();
            switch (selectedBook)
            {
                case 1: // Marsh: dense twisted trees and reeds along the banks
                    if (cameraSide) { Model("swamp/swamp_reeds", edge + outward * .4f, parent, 1.3f, rng.Next(360), maxFootprint: 2.4f); break; }
                    Model(roll < .4 ? "swamp/swamp_tree_a" : roll < .7 ? "swamp/swamp_tree_b" : roll < .88 ? "bits/tree_dead_large" : "polytope/PT_Fruit_Tree_01_dead",
                        edge + outward * 1.3f, parent, 5.2f + (float)roll2 * 2.2f, rng.Next(360), maxFootprint: 4.6f);
                    Model("swamp/swamp_reeds", edge + outward * .35f + Side(outward) * 1.2f, parent, 1.2f, rng.Next(360), maxFootprint: 2f);
                    if (far && roll2 < .22) PostLight("bits/lantern_standing", edge - outward * .2f, parent, 1.9f);
                    break;

                case 2: // Mines: tall rock-and-brick gallery walls with timber props and torches
                    if (cameraSide) { Model("bits/Stone_Chunks_Large", edge + outward * .3f, parent, .9f, rng.Next(360), maxFootprint: 3.6f); break; }
                    BiomeWall(roll < .35 ? "dungeon/wall_scaffold" : roll < .55 ? "dungeon/wall_cracked" : "dungeon/wall", center, outward, parent, Ink("8A6E5C"));
                    if (far) WallDecor(center, outward, parent, rng, banner: null, torchChance: .4);
                    if (roll2 < .14) Model(roll2 < .07 ? "dungeon/crates_stacked" : "dungeon/barrel_large", edge - outward * .9f, parent, 1.3f, rng.Next(360), maxFootprint: 1.6f);
                    break;

                case 3: // Sands: temple walls and columns inside, desert columns and obelisks outside
                    bool temple = t.z >= 1;
                    if (cameraSide) { Model("worlds/sand_urn", edge - outward * .2f, parent, .9f, rng.Next(360), maxFootprint: 1.2f); break; }
                    if (temple)
                    {
                        BiomeWall(roll < .5 ? "dungeon/wall_arched" : "dungeon/wall", center, outward, parent, Ink("D8AE78"));
                        if (((t.x + t.z) & 1) == 0) NativeModel("worlds/ruin_column", edge - outward * .25f + Side(outward) * 2f, parent, 1.25f, yaw);
                        if (far) WallDecor(center, outward, parent, rng, banner: "dungeon/banner_patternA_blue", torchChance: .38);
                    }
                    else
                    {
                        Model(roll < .55 ? "worlds/ruin_column" : roll < .8 ? "worlds/sand_obelisk" : "worlds/sand_palm",
                            edge + outward * .9f, parent, 4.4f + (float)roll2 * 1.6f, rng.Next(4) * 90, maxFootprint: 2.6f);
                        var cliff = NativeModel("worlds/cliff", edge + outward * 1.6f, parent, 1.15f, yaw);
                        if (cliff) TintRenderers(cliff, Ink("B98A58"));
                        if (far && roll2 < .2) PostLight("worlds/tiki", edge - outward * .3f, parent, 1.9f);
                    }
                    break;

                case 4: // Ice: tall ice cliffs and spires; torches by the paths bring the warmth
                    if (cameraSide) { Model("polytope/PT_Generic_Rock_01", edge + outward * .3f, parent, .7f, rng.Next(360), maxFootprint: 1.6f); break; }
                    var ice = NativeModel("worlds/cliff", edge + outward * 1.2f, parent, 1.45f, yaw);
                    if (ice) TintRenderers(ice, Ink("9DB6CE"));
                    if (roll < .3) Model("worlds/ice_spire", edge + outward * 1.6f + Side(outward) * 1.4f, parent, 4.6f + (float)roll2 * 2f, rng.Next(360), maxFootprint: 2.8f);
                    if (roll2 < .24) PostLight("dungeon/torch_lit", edge - outward * .35f, parent, 2.2f);
                    break;

                case 5: // Forest: a dense wall of trees
                    if (cameraSide) { Model("polytope/PT_Generic_Shrub_01_green", edge + outward * .5f, parent, 1.1f, rng.Next(360), maxFootprint: 2.2f); break; }
                    Model(roll < .55 ? "polytope/PT_Pine_Tree_03_green" : roll < .8 ? "bits/tree_dead_large" : "polytope/PT_Pine_Tree_03_dead",
                        edge + outward * 1.2f + Side(outward) * ((float)roll2 - .5f), parent, 6.4f + (float)roll2 * 2.4f, rng.Next(360), maxFootprint: 4.4f);
                    if (roll2 < .5) Model("polytope/PT_Generic_Shrub_01_green", edge + outward * .4f + Side(outward) * 1.1f, parent, 1.2f, rng.Next(360), maxFootprint: 2f);
                    if (far && roll < .1) PostLight("worlds/tiki", edge - outward * .3f, parent, 1.8f);
                    break;

                case 6: // Volcano: basalt cliffs, lava spires and braziers
                    if (cameraSide) { Model("bits/Stone_Chunks_Large", edge + outward * .3f, parent, .8f, rng.Next(360), maxFootprint: 3.4f); break; }
                    var basalt = NativeModel("worlds/cliff", edge + outward * 1.2f, parent, 1.45f, yaw);
                    if (basalt) TintRenderers(basalt, Ink("4A3030"));
                    if (roll < .28) Model("worlds/lava_spire", edge + outward * 1.8f + Side(outward) * 1.3f, parent, 4.4f + (float)roll2 * 2f, rng.Next(360), maxFootprint: 2.8f);
                    if (roll2 < .16) PostLight("worlds/brazier", edge - outward * .35f, parent, 2.2f);
                    break;

                case 7: // Tower: library walls with shelves, banners and torches
                    if (cameraSide) { NativeModel("dungeon/barrier", center + outward * 1.8f, parent, 1, yaw); break; }
                    BiomeWall(roll < .5 ? "dungeon/wall_shelves" : roll < .75 ? "dungeon/wall_arched" : "dungeon/wall", center, outward, parent, Ink("A29ACE"));
                    if (far) WallDecor(center, outward, parent, rng, banner: "dungeon/banner_patternA_blue", torchChance: .36);
                    break;
            }
        }

        static Vector3 Side(Vector3 outward) => new(outward.z, 0, -outward.x);

        // A Godot wall at its native 4 m size, on the edge line, tinted for the biome.
        void BiomeWall(string key, Vector3 center, Vector3 outward, Transform parent, Color tint)
        {
            var holder = Holder("Muralha do bioma", parent, center + outward * 2f, Quaternion.LookRotation(-outward), Vector3.one);
            var wall = NativeChild(key, holder);
            if (wall) TintRenderers(wall, tint);
        }

        // Godot _wall_decor: a mounted torch with flame and light, otherwise a banner.
        void WallDecor(Vector3 center, Vector3 outward, Transform parent, System.Random rng, string banner, double torchChance)
        {
            var face = center + outward * 1.5f;
            float yaw = Facing(-outward);
            if (rng.NextDouble() < torchChance)
            {
                var spot = face + Vector3.up * 2.2f;
                NativeModel("dungeon/torch_mounted", spot, parent, 1, yaw);
                var flame = Primitive(PrimitiveType.Sphere, "Chama", spot + Vector3.up * .75f - outward * .42f, new Vector3(.34f, .5f, .34f), Color.white, parent);
                var glow = flame.GetComponent<Renderer>();
                glow.sharedMaterial = FlameMaterial();
                glow.shadowCastingMode = ShadowCastingMode.Off;
                torchFlameSpots.Add(spot + Vector3.up * .75f - outward * .42f);
                Torchlight(spot + Vector3.up * .95f - outward * .9f, 2.4f, 7.5f);
            }
            else if (banner != null && rng.NextDouble() < .6)
                NativeModel(banner, face + outward * .15f, parent, 1, yaw);
        }

        // A standing light (post, lantern, brazier) with a warm flicker.
        void PostLight(string key, Vector3 spot, Transform parent, float height)
        {
            spot.y = board.Height(spot.x, spot.z);
            if (spot.y < -50) return;
            if (!NativeModel(key, spot, parent, 1, 0)) return;
            torchFlameSpots.Add(spot + Vector3.up * (height * .82f));
            Torchlight(spot + Vector3.up * height, 1.8f, 6.5f);
        }
    }
}
