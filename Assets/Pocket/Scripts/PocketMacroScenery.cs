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
                        // Arestas já fechadas por cordas de ponte (board.IsEdgeBlocked) não recebem barricada extra.
                        if (!board.Connected(t.Key, nextKey, null) && !board.IsEdgeBlocked(t.Key, nextKey))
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
            if (selectedBook != 5)
            {
                foreach (var r in border.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = ShadowCastingMode.Off; // keeps the frame rate of v12
            }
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

                case 3: // Sands: temple walls and columns inside the entry precinct (z <= -12 after Z-flip), open desert dunes outside
                    bool temple = t.z <= -12;
                    if (cameraSide) { Model("worlds/sand_urn", edge - outward * .2f, parent, .9f, rng.Next(360), maxFootprint: 1.2f); break; }
                    if (temple)
                    {
                        BiomeWall(roll < .5 ? "dungeon/wall_arched" : "dungeon/wall", center, outward, parent, Ink("D8AE78"));
                        if (((t.x + t.z) & 1) == 0) NativeModel("worlds/ruin_column", edge - outward * .25f + Side(outward) * 2f, parent, 1.25f, yaw);
                        if (far) WallDecor(center, outward, parent, rng, banner: "dungeon/banner_patternA_blue", torchChance: .38);
                    }
                    else
                    {
                        Vector3 duneEdge = edge + outward * .9f;
                        duneEdge.y = board.HeightContinuous(duneEdge.x, duneEdge.z);
                        Model(roll < .45 ? "worlds/sand_palm" : roll < .78 ? "worlds/sand_obelisk" : "worlds/ruin_column",
                            duneEdge, parent, 4.4f + (float)roll2 * 1.8f, rng.Next(4) * 90, maxFootprint: 2.6f);
                        if (far && roll2 < .2) PostLight("worlds/tiki", edge - outward * .3f, parent, 1.9f);
                    }
                    break;

                case 4: // Ice: alpine snow ridges framed by ice cliffs, snowy pines, and warm trail torches
                    if (cameraSide) { Model("polytope/PT_Generic_Rock_01", edge + outward * .3f, parent, .7f, rng.Next(360), maxFootprint: 1.6f); break; }
                    Vector3 iceEdge = edge + outward * 1.25f;
                    iceEdge.y = board.HeightContinuous(iceEdge.x, iceEdge.z);
                    if (roll < .55)
                    {
                        var ice = NativeModel("worlds/cliff", iceEdge, parent, 1.35f, yaw);
                        if (ice) TintRenderers(ice, Ink("9DB6CE"));
                    }
                    if (roll < .42)
                    {
                        Vector3 spirePos = edge + outward * 1.55f + Side(outward) * 1.2f;
                        spirePos.y = board.HeightContinuous(spirePos.x, spirePos.z);
                        Model(roll < .22 ? "worlds/ice_spire" : "worlds/ice_pine", spirePos, parent, 4.8f + (float)roll2 * 2.2f, rng.Next(360), maxFootprint: 2.8f);
                    }
                    if (roll2 < .22) PostLight("dungeon/torch_lit", edge - outward * .35f, parent, 2.2f);
                    break;

                case 5: // Graves have ironwork; wild rooms are framed by woods and exposed stone.
                    bool funerary = t.area >= 0 && book.areas[t.area].key is "enigma" or "sala2";
                    if (!funerary)
                    {
                        Model("polytope/PT_Generic_Rock_01", edge + outward * .25f, parent,
                            .65f + (float)roll2 * .65f, rng.Next(360), maxFootprint: 3.6f);
                        if (!cameraSide && roll < .70)
                            Model("bits/tree_dead_large", edge + outward * 1.55f, parent,
                                4.4f + (float)roll2 * 2.3f, rng.Next(360), maxFootprint: 4.2f);
                        break;
                    }
                    if (cameraSide)
                    {
                        if (roll < 0.55) BuildForestMasonryFence(edge + outward * .22f, 4f, yaw, parent, low: true);
                        else Model(roll < 0.8 ? "polytope/PT_Generic_Shrub_01_dead" : "polytope/PT_Generic_Rock_01", edge + outward * .42f, parent, 0.78f, rng.Next(360), maxFootprint: 1.5f);
                        break;
                    }
                    // Cerca gótica contínua com pilares de pedra delimitando o cemitério da floresta.
                    BuildForestMasonryFence(edge + outward * .12f, 4f, yaw, parent);
                    if (((t.x + t.z) & 1) == 0)
                        Model("bits/fence_pillar", edge + outward * .10f + Side(outward) * 1.92f, parent, 1.85f, yaw, maxFootprint: 0.92f);
                    // Árvores mortas grossas e retorcidas atrás da cerca formando moldura densa de floresta.
                    if (roll < 0.88)
                        Model(roll < .70 ? "bits/tree_dead_large" : "polytope/PT_Fruit_Tree_01_dead",
                            edge + outward * 1.35f + Side(outward) * ((float)roll2 - .5f) * 1.1f, parent, 5.4f + (float)roll2 * 2.2f, rng.Next(360), maxFootprint: 4.2f);
                    if (roll2 < .38)
                        Model(roll < .5 ? "polytope/PT_Generic_Shrub_01_dead" : "bits/Stone_Chunks_Small", edge + outward * .42f + Side(outward) * 1.0f, parent, 0.85f, rng.Next(360), maxFootprint: 1.4f);
                    if (far && roll < .20) PostLight(roll2 < .55 ? "dungeon/torch_lit" : "bits/post_lantern", edge - outward * .32f, parent, 1.95f);
                    break;

                case 6: // Volcano: organic rocky basalt outcrops, lava spires and braziers (no boxy flat cliffs over the lava!)
                    if (cameraSide)
                    {
                        if (roll < 0.65)
                            Model(roll < 0.35 ? "hex/rock_single_D" : "bits/Stone_Chunks_Large",
                                edge + outward * (0.35f + (float)roll2 * 0.35f) + Vector3.down * 0.14f,
                                parent, 0.55f + (float)roll2 * 0.45f, rng.Next(360), maxFootprint: 2.2f);
                        break;
                    }
                    // Organic clustered basalt boulders along the curved shoreline instead of straight rectangular cliff blocks
                    {
                        float jitterSide = ((float)roll2 - 0.5f) * 1.6f;
                        float outPush = 0.55f + (float)roll * 0.75f;
                        Vector3 rockPos = edge + outward * outPush + Side(outward) * jitterSide + Vector3.down * 0.24f;
                        string rockKey = roll < 0.38 ? "hex/rock_single_D" : roll < 0.72 ? "hex/rock_single_E" : "polytope/PT_Generic_Rock_01";
                        var rock = Model(rockKey, rockPos, parent, 0.95f + (float)roll2 * 1.15f, rng.Next(360), maxFootprint: 2.6f);
                        if (rock) TintRenderers(rock, Ink("3A2625"));
                        if (roll < 0.42)
                        {
                            Vector3 buddyPos = edge + outward * (outPush + 0.45f) - Side(outward) * (jitterSide * 0.75f + 0.8f) + Vector3.down * 0.36f;
                            var buddy = Model("bits/Stone_Chunks_Large", buddyPos, parent, 0.65f + (float)roll * 0.55f, rng.Next(360), maxFootprint: 1.9f);
                            if (buddy) TintRenderers(buddy, Ink("2E1E1D"));
                        }
                    }
                    if (roll < .26) Model("worlds/lava_spire", edge + outward * (1.35f + (float)roll2 * 0.7f) + Side(outward) * 1.1f + Vector3.down * 0.25f, parent, 3.8f + (float)roll2 * 2.0f, rng.Next(360), maxFootprint: 2.4f);
                    if (roll2 < .15) PostLight("worlds/brazier", edge - outward * .35f, parent, 2.2f);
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
