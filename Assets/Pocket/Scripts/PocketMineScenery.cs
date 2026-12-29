using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void BuildMineScenery(Transform root)
        {
            if (selectedBook != 2) return;
            var holder = new GameObject("CenarioMinasGoblins").transform;
            holder.SetParent(root, false);
            var rng = new System.Random(2297);

            BuildMineGroundAndPlanks(holder, rng);
            BuildMineRailsAndSupports(holder, rng);
            BuildMineScaffoldingAndGolemPost(holder, rng);
            BuildMineWorkStationsAndPiles(holder, rng);
            BuildMineCrystalsAndWarmLights(holder, rng);
            BuildMineGoblinClusters(holder, rng);
            BuildMineVfx();

            foreach (var col in holder.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(col);

            SpawnMineExplosiveBarrels(rng);
        }

        // Camada 1: Quebra repetição do chão com terra/fuligem, poças escuras e passarelas de madeira irregulares (zero colisão).
        void BuildMineGroundAndPlanks(Transform parent, System.Random rng)
        {
            var groundRoot = new GameObject("ChaoEPassarelasMina").transform;
            groundRoot.SetParent(parent, false);

            Color sootTint = new Color(0.11f, 0.09f, 0.08f, 0.72f);
            Color crackTint = new Color(0.32f, 0.28f, 0.25f, 0.56f);
            int decalBudget = 320;
            int rockPatchBudget = 160;
            int scatterBudget = 240;

            foreach (var t in book.cells)
            {
                if (t.c != "." || t.bridge || !string.IsNullOrEmpty(t.up)) continue;
                Vector3 c = board.Center(t);
                double roll = rng.NextDouble();
                if (decalBudget > 0 && roll < 0.20)
                {
                    Vector3 pos = c + new Vector3(((float)rng.NextDouble() - 0.5f) * 1.4f, 0.016f, ((float)rng.NextDouble() - 0.5f) * 1.4f);
                    PlaceDecal("decal_pantano_lama", pos, 2.9f + (float)rng.NextDouble() * 1.8f, rng.Next(360), sootTint, groundRoot);
                    decalBudget--;
                }
                else if (decalBudget > 0 && roll < 0.30)
                {
                    Vector3 pos = c + new Vector3(((float)rng.NextDouble() - 0.5f) * 1.2f, 0.018f, ((float)rng.NextDouble() - 0.5f) * 1.2f);
                    PlaceDecal("decal_rachadura_pedra", pos, 2.4f + (float)rng.NextDouble() * 1.3f, rng.Next(360), crackTint, groundRoot);
                    decalBudget--;
                }
                else if (decalBudget > 0 && roll < 0.38)
                {
                    Vector3 pos = c + new Vector3(((float)rng.NextDouble() - 0.5f) * 1.3f, 0.017f, ((float)rng.NextDouble() - 0.5f) * 1.3f);
                    SpawnMinePuddle(pos, rng, groundRoot);
                    decalBudget--;
                }

                // Quebra 3D real no chão: placas de terra rochosa, lajes quebradas e grades de drenagem (zero colisão).
                if (rockPatchBudget > 0 && rng.NextDouble() < 0.22)
                {
                    string tileKey = rng.Next(5) switch
                    {
                        0 => "dungeon/floor_dirt_large_rocky",
                        1 => "dungeon/floor_tile_large_rocks",
                        2 => "dungeon/floor_tile_small_broken_A",
                        3 => "dungeon/floor_tile_small_broken_B",
                        _ => "dungeon/floor_tile_grate"
                    };
                    Vector3 rp = c + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.9f, 0.032f, ((float)rng.NextDouble() - 0.5f) * 0.9f);
                    var patch = Model(tileKey, rp, groundRoot, 0.14f, rng.Next(4) * 90f, fitFootprint: true, maxFootprint: tileKey.Contains("large") ? 3.55f : 2.15f);
                    if (patch)
                    {
                        var ls = patch.transform.localScale;
                        patch.transform.localScale = new Vector3(ls.x, Mathf.Clamp(ls.y, 0.07f, 0.14f), ls.z);
                        TintRenderers(patch, tileKey.Contains("grate") ? Ink("4B5058") : Ink("6E5847"));
                        DisableShadows(patch);
                        rockPatchBudget--;
                    }
                }

                // Pedrinhas, pepitas soltas e engrenagens rasas espalhadas pelo chão de trabalho (zero colisão).
                if (scatterBudget > 0 && rng.NextDouble() < 0.34)
                {
                    string bitKey = rng.Next(6) switch
                    {
                        0 => "bits/Stone_Chunks_Small",
                        1 => "bits/Iron_Nuggets",
                        2 => "bits/Gold_Nuggets",
                        3 => "bits/Copper_Nuggets",
                        4 => "bits/Silver_Nuggets",
                        _ => "bits/Parts_Cog"
                    };
                    Vector3 sp = c + new Vector3(((float)rng.NextDouble() - 0.5f) * 2.5f, 0.01f, ((float)rng.NextDouble() - 0.5f) * 2.5f);
                    var bit = Model(bitKey, sp, groundRoot, 0.28f + (float)rng.NextDouble() * 0.22f, rng.Next(360), maxFootprint: 0.62f);
                    if (bit) DisableShadows(bit);
                    scatterBudget--;
                }
            }

            // Passarelas de tábuas gastas ligando a linha do trilho (z==0) ao centro das salas.
            int plankBudget = 160;
            var placed = new HashSet<Vector2Int>();
            Color woodTint = Ink("7D5E43");

            void LayPlankRun(Vector3 from, Vector3 to)
            {
                if (plankBudget <= 0) return;
                Vector3 delta = Flat(to - from);
                float dist = delta.magnitude;
                if (dist < 2.2f || dist > 22f) return;
                Vector3 dir = delta / dist;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                int steps = Mathf.Max(2, Mathf.RoundToInt(dist / 1.9f));
                for (int i = 0; i <= steps && plankBudget > 0; i++)
                {
                    Vector3 p = Vector3.Lerp(from, to, i / (float)steps);
                    if (!board.Tiles.TryGetValue(Board.Key(p), out var tile) || tile.c == "o" || tile.bridge || !string.IsNullOrEmpty(tile.up)) continue;
                    var key = new Vector2Int(Mathf.RoundToInt(p.x * 0.7f), Mathf.RoundToInt(p.z * 0.7f));
                    if (!placed.Add(key)) continue;
                    p.y = board.Height(p.x, p.z) + 0.055f;
                    string plankKey = rng.Next(3) switch
                    {
                        0 => "bits/Wood_Plank_A",
                        1 => "bits/Wood_Plank_B",
                        _ => "bits/Wood_Plank_C"
                    };
                    float jitterYaw = yaw + 90f + ((float)rng.NextDouble() - 0.5f) * 18f;
                    var plank = Model(plankKey, p, groundRoot, 0.16f, jitterYaw, fitFootprint: true, maxFootprint: 2.15f);
                    if (plank)
                    {
                        var ls = plank.transform.localScale;
                        plank.transform.localScale = new Vector3(ls.x, Mathf.Clamp(ls.y, 0.08f, 0.16f), ls.z);
                        TintRenderers(plank, woodTint * (0.88f + (float)rng.NextDouble() * 0.24f));
                        DisableShadows(plank);
                        plankBudget--;
                    }
                }
            }

            for (int areaId = 0; areaId < book.areas.Length && plankBudget > 0; areaId++)
            {
                Vector3 center = ZoneCenter(areaId);
                var railTile = book.cells.FirstOrDefault(t => t.area == areaId && t.z == 0 && !t.bridge);
                if (railTile != null)
                    LayPlankRun(board.Center(railTile), center);

                foreach (var link in book.joins)
                {
                    if (!board.Tiles.TryGetValue(link.a.Key, out var ta) || !board.Tiles.TryGetValue(link.b.Key, out var tb)) continue;
                    if (ta.area == areaId || tb.area == areaId)
                    {
                        Vector3 mid = (board.Center(link.a) + board.Center(link.b)) * 0.5f;
                        LayPlankRun(center, mid);
                        break;
                    }
                }
            }
        }

        void SpawnMinePuddle(Vector3 pos, System.Random rng, Transform parent)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "PocaMina";
            DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, rng.Next(360), 0f));
            quad.transform.localScale = new Vector3(1.1f + (float)rng.NextDouble() * 1.1f, 0.8f + (float)rng.NextDouble() * 0.85f, 1f);
            var r = quad.GetComponent<Renderer>();
            if (!materials.TryGetValue("mine_puddle_mat", out var mat))
            {
                mat = new Material(PocketFx.Mat(false, PocketFx.SoftDot(), "MinePuddle")) { name = "MinePuddleMat" };
                mat.SetColor("_BaseColor", new Color(0.11f, 0.18f, 0.24f, 0.78f));
                materials["mine_puddle_mat"] = mat;
            }
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // Camada 2: Propósito aos trilhos (carrinhos tombados, minérios, picaretas) e vigas de madeira nas paredes.
        void BuildMineRailsAndSupports(Transform parent, System.Random rng)
        {
            var mineRoot = new GameObject("TrilhosESustentacaoMina").transform;
            mineRoot.SetParent(parent, false);

            // Carrinhos de mina tombados com minérios espalhados em pontos laterais ao trilho (z==0).
            var railCells = book.cells.Where(t => t.z == 0 && !t.bridge && string.IsNullOrEmpty(t.up)).ToList();
            int tippedCarts = 0;
            for (int i = 0; i < railCells.Count && tippedCarts < 5; i += Math.Max(3, railCells.Count / 5))
            {
                var t = railCells[i];
                Vector3 c = board.Center(t);
                // Empurra o carrinho tombado para a lateral do trilho para não bloquear a passagem.
                Vector3 sideOff = new Vector3(0f, 0f, (tippedCarts % 2 == 0 ? 1.55f : -1.55f));
                Vector3 spot = c + sideOff;
                var cart = Model("hex/wheelbarrow", spot + Vector3.up * 0.16f, mineRoot, 1.05f, rng.Next(360), maxFootprint: 1.45f);
                if (cart) cart.transform.rotation *= Quaternion.Euler(58f, 0f, 22f);

                // Minérios e pedregulhos derramados ao redor.
                for (int k = 0; k < 3; k++)
                {
                    Vector3 orePos = spot + new Vector3(((float)rng.NextDouble() - 0.5f) * 1.4f, 0f, ((float)rng.NextDouble() - 0.5f) * 1.2f);
                    string oreKey = k == 0 ? "polytope/PT_Ore_Rock_01_split" : k == 1 ? "bits/Iron_Nuggets" : "bits/Gold_Nuggets";
                    Model(oreKey, orePos, mineRoot, 0.42f + (float)rng.NextDouble() * 0.3f, rng.Next(360), maxFootprint: 0.78f);
                }
                // Ferramenta/picareta cravada na rocha de minério.
                var tool = Model(tippedCarts % 2 == 0 ? "weapons/hammer_A" : "weapons/axe_A",
                    spot + new Vector3(0.65f, 0.35f, -0.35f), mineRoot, 0.95f, rng.Next(360), maxFootprint: 0.85f);
                if (tool) tool.transform.rotation *= Quaternion.Euler(142f, 0f, 18f);
                tippedCarts++;
            }

            // Vigas e pilares de madeira encostados nas paredes norte/laterais + pilhas de pedregulhos.
            int beamBudget = 75;
            foreach (var t in book.cells)
            {
                if (beamBudget <= 0) break;
                if (t.c != "." || t.bridge || !string.IsNullOrEmpty(t.up)) continue;
                Vector3 center = board.Center(t);
                foreach (var d in Board.Directions)
                {
                    if (d == South || board.Connected(t.Key, t.Key + d)) continue;
                    if (((t.x + t.z) & 1) != 0 || rng.NextDouble() > 0.36) continue;
                    Vector3 outVec = new Vector3(d.x, 0f, d.y);
                    Vector3 sideVec = new Vector3(-outVec.z, 0f, outVec.x);
                    Vector3 wallSpot = center + outVec * 1.72f;
                    float yaw = Facing(-outVec);

                    Model("bits/post", wallSpot, mineRoot, 2.85f, yaw, maxFootprint: 0.65f);
                    if (rng.NextDouble() < 0.48)
                    {
                        Model("bits/lantern_hanging", wallSpot - outVec * 0.25f + Vector3.up * 2.05f, mineRoot, 0.55f, yaw, maxFootprint: 0.5f);
                        Glow(wallSpot - outVec * 0.35f + Vector3.up * 2.0f, Ink("FF963E"), 7.5f, 2.4f, castShadows: false);
                        torchFlameSpots.Add(wallSpot - outVec * 0.25f + Vector3.up * 1.98f);
                    }
                    if (rng.NextDouble() < 0.45)
                    {
                        Model("bits/Stone_Chunks_Small", wallSpot - outVec * 0.25f + sideVec * 0.72f, mineRoot, 0.55f, rng.Next(360), maxFootprint: 0.9f);
                    }
                    beamBudget--;
                    break;
                }
            }
        }

        // Camada 2.5: Verticalidade Polygon Dungeon — andaimes altos, passarelas elevadas, pórticos de escada e Altar do Posto do Golem.
        void BuildMineScaffoldingAndGolemPost(Transform parent, System.Random rng)
        {
            var vertRoot = new GameObject("VerticalidadeAndaimesMina").transform;
            vertRoot.SetParent(parent, false);
            Color timberDark = Ink("5A3E2B");
            Color timberMid = Ink("745138");
            Color ironDark = Ink("3B3F46");
            Color goldOre = Ink("FFD24A");
            Color cyanCrystal = Ink("38E4FF");

            // 1) Pórticos pesados de madeira emoldurando as escadas de pedra (ressalta os desníveis).
            int stairFrames = 0;
            foreach (var t in book.cells)
            {
                if (string.IsNullOrEmpty(t.up) || stairFrames >= 24) continue;
                Vector3 c = board.Center(t);
                var rise = Board.Rise(t);
                Vector3 climb = new Vector3(rise.x, 0f, rise.y);
                Vector3 side = new Vector3(-climb.z, 0f, climb.x);
                float yaw = Facing(climb);
                float h = 3.25f;

                Box("VigaEscadaE", c + side * 1.88f + Vector3.up * (h * 0.5f), new Vector3(0.30f, h, 0.30f), timberDark, vertRoot);
                Box("VigaEscadaD", c - side * 1.88f + Vector3.up * (h * 0.5f), new Vector3(0.30f, h, 0.30f), timberDark, vertRoot);
                var lintel = Box("TravessaEscada", c + Vector3.up * h, new Vector3(4.15f, 0.28f, 0.34f), timberMid, vertRoot);
                lintel.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (stairFrames % 2 == 0)
                {
                    Model("bits/lantern_hanging", c + Vector3.up * (h - 0.55f), vertRoot, 0.52f, yaw, maxFootprint: 0.45f);
                    Glow(c + Vector3.up * (h - 0.65f), Ink("FF9B3D"), 7.2f, 2.3f, castShadows: false);
                }
                stairFrames++;
            }

            // 2) Andaimes elevados e passarelas de madeira nas bordas norte/laterais (sem bloquear piso jogável).
            int scaffoldCount = 0;
            for (int areaId = 0; areaId < book.areas.Length && scaffoldCount < 18; areaId++)
            {
                bool isShowcase = areaId is 1 or 5 or 7 or 9;
                int areaQuota = isShowcase ? 4 : 2;
                var northEdges = book.cells.Where(t => t.area == areaId && t.c == "." && !t.bridge && string.IsNullOrEmpty(t.up)
                    && !board.Connected(t.Key, t.Key + North)).ToList();
                if (northEdges.Count == 0) continue;

                int step = Math.Max(2, northEdges.Count / Math.Max(1, areaQuota));
                for (int i = 0; i < northEdges.Count && areaQuota > 0 && scaffoldCount < 18; i += step)
                {
                    var t = northEdges[i];
                    Vector3 basePos = board.Center(t) + Vector3.forward * 2.55f;
                    float deckH = 3.1f + (scaffoldCount % 2) * 0.9f;

                    // Pilares verticais do andaime + plataforma elevada + corrimão + viga diagonal.
                    Box("PilarAndaimeE", basePos + new Vector3(-1.65f, deckH * 0.5f, 0f), new Vector3(0.28f, deckH, 0.28f), timberDark, vertRoot);
                    Box("PilarAndaimeD", basePos + new Vector3(1.65f, deckH * 0.5f, 0f), new Vector3(0.28f, deckH, 0.28f), timberDark, vertRoot);
                    Box("TabladoAndaime", basePos + new Vector3(0f, deckH, 0.2f), new Vector3(3.9f, 0.24f, 1.85f), timberMid, vertRoot);
                    Box("CorrimaoAndaime", basePos + new Vector3(0f, deckH + 0.85f, -0.62f), new Vector3(3.85f, 0.14f, 0.14f), timberDark, vertRoot);
                    var brace = Box("MaoFrancesa", basePos + new Vector3(0f, deckH * 0.55f, -0.15f), new Vector3(3.5f, 0.16f, 0.16f), timberDark, vertRoot);
                    brace.transform.rotation = Quaternion.Euler(0f, 0f, 32f);

                    // Carga de minério/caixote/vagonete sobre o andaime elevado + luz quente/fria.
                    Vector3 deckTop = basePos + new Vector3(0f, deckH + 0.14f, 0.15f);
                    if (scaffoldCount % 3 == 0)
                    {
                        var cart = Model("hex/wheelbarrow", deckTop, vertRoot, 0.95f, 90f, maxFootprint: 1.35f);
                        if (cart) TintRenderers(cart, ironDark);
                        var ore = Model("worlds/crystal", deckTop + Vector3.up * 0.45f, vertRoot, 0.72f, rng.Next(360), maxFootprint: 0.65f);
                        if (ore) TintRenderers(ore, goldOre * 1.6f);
                    }
                    else
                    {
                        Model("dungeon/crates_stacked", deckTop + new Vector3(-0.75f, 0f, 0f), vertRoot, 1.0f, rng.Next(360), maxFootprint: 1.15f);
                        Model("bits/Fuel_B_Barrels", deckTop + new Vector3(0.85f, 0f, 0f), vertRoot, 0.85f, rng.Next(360), maxFootprint: 0.9f);
                    }

                    // Cesta / gaiola pendurada na lateral do andaime.
                    if (scaffoldCount % 2 == 0)
                    {
                        Vector3 hang = basePos + new Vector3(1.55f, deckH - 0.95f, -0.55f);
                        Box("CorrenteCesta", hang + Vector3.up * 0.55f, new Vector3(0.08f, 0.95f, 0.08f), ironDark, vertRoot);
                        Model("bits/lantern_hanging", hang, vertRoot, 0.65f, 0f, maxFootprint: 0.55f);
                        Glow(hang, Ink("FF9436"), 8.0f, 2.5f, castShadows: false);
                    }
                    scaffoldCount++;
                }
            }

            // 3) Posto do Golem (área 5): pedestal rúnico no platô elevado (low==3), 4 pilares com braseiros, cristais ciano+ouro e feixe de luz do teto.
            int golemArea = Array.FindIndex(book.areas, a => a.key == "mini");
            if (golemArea >= 0)
            {
                var highTiles = book.cells.Where(t => t.area == golemArea && t.c == "." && string.IsNullOrEmpty(t.up) && t.low == 3).ToList();
                if (highTiles.Count == 0)
                    highTiles = book.cells.Where(t => t.area == golemArea && t.c == "." && string.IsNullOrEmpty(t.up)).ToList();
                if (highTiles.Count > 0)
                {
                    Vector3 avg = Vector3.zero;
                    foreach (var ht in highTiles) avg += board.Center(ht);
                    avg /= highTiles.Count;
                    var bestTile = highTiles.OrderBy(ht => (board.Center(ht) - avg).sqrMagnitude).First();
                    Vector3 altar = board.Center(bestTile);

                    // Runas gravadas no piso do pedestal (zero colisão).
                    PlaceDecal("decal_torre_astrolabio", altar + Vector3.up * 0.045f, 5.2f, 0f, new Color(0.28f, 0.86f, 1.0f, 0.90f), vertRoot);
                    PlaceDecal("decal_heroi_anel", altar + Vector3.up * 0.052f, 4.1f, 0f, new Color(1.0f, 0.78f, 0.28f, 0.88f), vertRoot);

                    // 4 pilares de pedra com braseiros acesos e cristais ciano/dourados em anel externo (sem bloquear centro).
                    for (int k = 0; k < 4; k++)
                    {
                        float ang = (k * 90f + 45f) * Mathf.Deg2Rad;
                        Vector3 pPos = altar + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 3.55f;
                        if (!board.Tiles.ContainsKey(Board.Key(pPos))) continue;
                        pPos.y = board.Height(pPos.x, pPos.z);
                        Model("dungeon/pillar", pPos, vertRoot, 3.4f, k * 90f, maxFootprint: 1.05f);
                        Model("worlds/brazier", pPos + Vector3.up * 2.55f, vertRoot, 0.88f, k * 90f, maxFootprint: 0.85f);
                        Glow(pPos + Vector3.up * 3.35f, Ink("FF8B2E"), 9.5f, 3.1f, castShadows: false);
                        torchFlameSpots.Add(pPos + Vector3.up * 3.15f);

                        // Aglomerado de cristais ciano + dourado brotando na base de cada pilar.
                        Color cCol = k % 2 == 0 ? cyanCrystal : goldOre;
                        var cr = Model("worlds/crystal", pPos + new Vector3(-Mathf.Cos(ang) * 0.65f, 0f, -Mathf.Sin(ang) * 0.65f),
                            vertRoot, 1.05f, k * 75f, maxFootprint: 0.7f);
                        if (cr)
                        {
                            var blk = new MaterialPropertyBlock();
                            foreach (var rend in cr.GetComponentsInChildren<Renderer>())
                            {
                                rend.GetPropertyBlock(blk);
                                blk.SetColor("_BaseColor", cCol * 1.9f);
                                rend.SetPropertyBlock(blk);
                                rend.shadowCastingMode = ShadowCastingMode.Off;
                            }
                        }
                    }

                    // Feixe de luz volumétrico suave descendo da grade do teto da caverna.
                    SpawnMineVolumetricShaft(altar, vertRoot);
                    Glow(altar + Vector3.up * 3.6f, new Color(0.76f, 0.92f, 1.0f), 14f, 3.2f, castShadows: false);
                }
            }
        }

        void SpawnMineVolumetricShaft(Vector3 groundCenter, Transform parent)
        {
            var go = new GameObject("FeixeLuzCaverna", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.position = groundCenter + Vector3.up * 0.08f;
            go.transform.rotation = Quaternion.Euler(10f, -18f, 0f);

            const int segs = 20;
            const float rBot = 3.2f, rTop = 1.15f, h = 13.5f;
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                verts[i * 2] = new Vector3(cs * rBot, 0f, sn * rBot);
                verts[i * 2 + 1] = new Vector3(cs * rTop, h, sn * rTop);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                if (i == segs) continue;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 3;
                tris[k + 3] = v; tris[k + 4] = v + 3; tris[k + 5] = v + 2;
            }
            var mesh = new Mesh { name = "FeixeLuzCavernaMesh", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            macroMeshes.Add(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(PocketFx.Mat(true, CurtainTexture(), "feixe_luz_caverna_mat"));
            mat.SetColor("_BaseColor", new Color(0.68f, 0.88f, 1.0f, 0.24f));
            macroMaterials.Add(mat);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // Camada 2.8: Estações densas de mineração — carrinhos de mão, pilhas de minérios/pedras/lingotes e materiais de construção.
        void BuildMineWorkStationsAndPiles(Transform parent, System.Random rng)
        {
            var workRoot = new GameObject("EstacoesMineracaoEConstrucao").transform;
            workRoot.SetParent(parent, false);

            for (int areaId = 0; areaId < book.areas.Length; areaId++)
            {
                var roomTiles = book.cells.Where(t => t.area == areaId && t.c == "." && !t.bridge && string.IsNullOrEmpty(t.up)
                    && !constructionColliders.ContainsKey(t.Key)).ToList();
                if (roomTiles.Count < 6) continue;

                Vector3 zc = ZoneCenter(areaId);
                // Prioriza posições bem visíveis na câmera ao redor do centro (entre 3.6m e 10.5m) sem bloquear o centro exato nem escadas.
                var spots = roomTiles
                    .Where(t => { float d = Distance(board.Center(t), zc); return d >= 3.4f && d <= 11.5f; })
                    .OrderBy(_ => rng.NextDouble())
                    .ToList();
                if (spots.Count == 0) spots = roomTiles.OrderBy(_ => rng.NextDouble()).ToList();

                var used = new List<Vector3>();
                int stationQuota = areaId is 1 or 4 or 5 or 7 or 9 ? 7 : 5;
                int built = 0;

                foreach (var t in spots)
                {
                    if (built >= stationQuota) break;
                    Vector3 p = board.Center(t);
                    if (used.Any(u => Distance(u, p) < 4.2f)) continue;
                    // Não sobrepõe exatamente o trilho central (z==0) para manter a leitura do trilho limpa.
                    if (t.z == 0 && built % 2 == 0) continue;
                    used.Add(p);

                    float yaw = rng.Next(360);
                    Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    Vector3 right = new Vector3(-fwd.z, 0f, fwd.x);
                    int kind = built % 4;

                    if (kind == 0)
                    {
                        // Estação 1: Carrinho de mão + pilhas pesadas de minério, pedras e lingotes de ouro/ferro.
                        Model("hex/wheelbarrow", p, workRoot, 1.15f, yaw, maxFootprint: 1.45f);
                        Model("polytope/PT_Ore_Rock_01", p + right * 1.1f + fwd * 0.4f, workRoot, 1.05f, rng.Next(360), maxFootprint: 1.45f);
                        Model("polytope/PT_Ore_Rock_01_split", p - right * 0.95f + fwd * 0.55f, workRoot, 0.85f, rng.Next(360), maxFootprint: 1.25f);
                        Model("polytope/PT_River_Rock_Pile_02", p + fwd * 1.15f, workRoot, 0.95f, rng.Next(360), maxFootprint: 1.4f);
                        Model(rng.Next(2) == 0 ? "bits/Gold_Bars_Stack_Large" : "bits/Iron_Bars_Stack_Large",
                            p + right * 0.75f - fwd * 0.85f, workRoot, 0.78f, yaw + 25f, maxFootprint: 1.1f);
                        Model("bits/Gold_Nuggets", p - right * 0.65f - fwd * 0.65f, workRoot, 0.52f, rng.Next(360), maxFootprint: 0.8f);
                        Model("bits/Copper_Nuggets", p + right * 0.15f + fwd * 0.95f, workRoot, 0.48f, rng.Next(360), maxFootprint: 0.75f);
                    }
                    else if (kind == 1)
                    {
                        // Estação 2: Materiais de construção — palete coberto, pilhas de tijolos, tábuas, toras e escada de mão.
                        Model(rng.Next(2) == 0 ? "bits/Pallet_Wood_Covered_A" : "bits/Pallet_Wood_Covered_B",
                            p, workRoot, 1.15f, yaw, maxFootprint: 1.55f);
                        Model(rng.Next(2) == 0 ? "bits/Stone_Bricks_Stack_Large" : "bits/Stone_Bricks_Stack_Medium",
                            p + right * 1.25f, workRoot, 0.92f, yaw + 15f, maxFootprint: 1.25f);
                        Model("bits/Wood_Planks_Stack_Medium", p - right * 1.15f + fwd * 0.35f, workRoot, 0.85f, yaw - 20f, maxFootprint: 1.35f);
                        Model("bits/Wood_Log_Stack", p + fwd * 1.1f - right * 0.25f, workRoot, 0.82f, yaw + 90f, maxFootprint: 1.3f);
                        var lad = Model("hex/ladder", p + right * 0.35f - fwd * 0.95f, workRoot, 1.55f, yaw + 40f, maxFootprint: 1.2f);
                        if (lad) lad.transform.rotation *= Quaternion.Euler(78f, 0f, 0f);
                    }
                    else if (kind == 2)
                    {
                        // Estação 3: Oficina mecânica — pilhas de engrenagens/peças, caixotes longos, carrinho de mão e balde d'água.
                        Model("bits/Parts_Pile_Large", p, workRoot, 1.0f, yaw, maxFootprint: 1.45f);
                        Model("bits/Parts_Pile_Medium", p + right * 1.05f - fwd * 0.45f, workRoot, 0.82f, rng.Next(360), maxFootprint: 1.15f);
                        Model("hex/wheelbarrow", p - right * 1.05f + fwd * 0.45f, workRoot, 1.1f, yaw + 125f, maxFootprint: 1.4f);
                        Model("hex/crate_long_A", p + fwd * 1.05f, workRoot, 0.95f, yaw + 10f, maxFootprint: 1.35f);
                        Model("hex/bucket_water", p - fwd * 0.85f + right * 0.35f, workRoot, 0.58f, rng.Next(360), maxFootprint: 0.72f);
                        Model("bits/Copper_Bars_Stack_Medium", p - fwd * 0.75f - right * 0.65f, workRoot, 0.68f, yaw, maxFootprint: 0.95f);
                    }
                    else
                    {
                        // Estação 4: Entulho pesado de escavação + andaime compacto + depósito de madeira/ferramentas.
                        Model("hex/building_scaffolding", p + fwd * 0.65f, workRoot, 2.25f, yaw, maxFootprint: 1.95f);
                        Model("bits/Stone_Chunks_Large", p - right * 1.05f - fwd * 0.35f, workRoot, 1.1f, rng.Next(360), maxFootprint: 1.45f);
                        Model("hex/resource_lumber", p + right * 1.15f - fwd * 0.35f, workRoot, 0.95f, yaw + 30f, maxFootprint: 1.35f);
                        Model("bits/Iron_Nuggets", p - fwd * 0.95f, workRoot, 0.55f, rng.Next(360), maxFootprint: 0.82f);
                        Model("bits/Fuel_A_Jerrycan", p + right * 0.45f - fwd * 0.9f, workRoot, 0.52f, rng.Next(360), maxFootprint: 0.65f);
                    }
                    built++;
                }
            }
        }

        // Camada 3: Contraste Quente (braseiros/tochas) vs Frio (aglomerados de cristais azuis/ciano nas rochas e cantos).
        void BuildMineCrystalsAndWarmLights(Transform parent, System.Random rng)
        {
            var lightRoot = new GameObject("CristaisEBraseirosMina").transform;
            lightRoot.SetParent(parent, false);
            int crystalClusters = 0;
            int braziers = 0;

            foreach (var t in book.cells)
            {
                if (t.c != "." || t.bridge || !string.IsNullOrEmpty(t.up)) continue;
                Vector3 center = board.Center(t);
                Vector2Int edgeDir = Board.Directions.FirstOrDefault(d => !board.Connected(t.Key, t.Key + d));
                if (edgeDir == Vector2Int.zero) continue;

                Vector3 outVec = new Vector3(edgeDir.x, 0f, edgeDir.y);
                Vector3 sideVec = new Vector3(-outVec.z, 0f, outVec.x);
                Vector3 spot = center + outVec * 1.55f + sideVec * ((float)(rng.NextDouble() - 0.5) * 0.9f);

                double roll = rng.NextDouble();
                if (roll < 0.14 && crystalClusters < 28)
                {
                    // Aglomerado de cristais bioluminescentes azuis/ciano saindo de rochas.
                    Color crystalCol = rng.NextDouble() < 0.65 ? Ink("38D8FF") : Ink("5A96FF");
                    Model("polytope/PT_Ore_Rock_01", spot + outVec * 0.1f, lightRoot, 0.78f, rng.Next(360), maxFootprint: 1.15f);
                    int count = rng.Next(2, 5);
                    for (int k = 0; k < count; k++)
                    {
                        float ang = k * 95f + rng.Next(-25, 26);
                        Vector3 cp = spot + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, Mathf.Sin(ang * Mathf.Deg2Rad)) * (k == 0 ? 0.1f : 0.42f);
                        var cr = Model("worlds/crystal", cp, lightRoot, k == 0 ? 1.15f : 0.65f + (float)rng.NextDouble() * 0.35f, ang, maxFootprint: 0.72f);
                        if (cr)
                        {
                            cr.transform.rotation *= Quaternion.Euler(rng.Next(-22, 23), 0f, rng.Next(-22, 23));
                            var block = new MaterialPropertyBlock();
                            foreach (var rend in cr.GetComponentsInChildren<Renderer>())
                            {
                                rend.GetPropertyBlock(block);
                                block.SetColor("_BaseColor", crystalCol * 1.8f);
                                rend.SetPropertyBlock(block);
                                rend.shadowCastingMode = ShadowCastingMode.Off;
                            }
                        }
                    }
                    if (crystalClusters % 2 == 0)
                        Glow(spot + Vector3.up * 0.9f, crystalCol, 7.2f, 2.5f, castShadows: false);
                    crystalClusters++;
                }
                else if (roll < 0.20 && edgeDir != South && braziers < 16)
                {
                    // Braseiro quente perto das paredes/vigas para contraste laranja x azul.
                    Model("worlds/brazier", spot - outVec * 0.15f, lightRoot, 1.15f, rng.Next(360), maxFootprint: 1.0f);
                    Glow(spot - outVec * 0.15f + Vector3.up * 1.4f, Ink("FF8A30"), 8.5f, 2.9f, castShadows: false);
                    torchFlameSpots.Add(spot - outVec * 0.15f + Vector3.up * 1.25f);
                    braziers++;
                }
            }
        }

        // Camada 4: "Galeria dos Goblins" — caixotes, barris de pólvora, tendas improvisadas, fogueiras apagadas e ossos nas bordas.
        void BuildMineGoblinClusters(Transform parent, System.Random rng)
        {
            var goblinRoot = new GameObject("GaleriaDosGoblins").transform;
            goblinRoot.SetParent(parent, false);
            int clusterBudget = 45;

            for (int areaId = 0; areaId < book.areas.Length && clusterBudget > 0; areaId++)
            {
                var edgeCells = book.cells.Where(t => t.area == areaId && t.c == "." && !t.bridge && string.IsNullOrEmpty(t.up) &&
                    Board.Directions.Any(d => d != South && !board.Connected(t.Key, t.Key + d)) &&
                    !constructionColliders.ContainsKey(t.Key)).ToList();

                int quota = Math.Min(4, Math.Max(2, edgeCells.Count / 8));
                for (int q = 0; q < quota && edgeCells.Count > 0 && clusterBudget > 0; q++)
                {
                    var t = edgeCells[rng.Next(edgeCells.Count)];
                    edgeCells.Remove(t);
                    Vector2Int outDir = Board.Directions.FirstOrDefault(d => d != South && !board.Connected(t.Key, t.Key + d));
                    if (outDir == Vector2Int.zero) continue;

                    Vector3 outVec = new Vector3(outDir.x, 0f, outDir.y);
                    Vector3 sideVec = new Vector3(-outVec.z, 0f, outVec.x);
                    Vector3 spot = board.Center(t) + outVec * 1.45f;
                    float yaw = Facing(-outVec) + rng.Next(-20, 21);

                    int style = q % 3;
                    if (style == 0)
                    {
                        // Depósito de pólvora e caixotes dos goblins.
                        Model("dungeon/crates_stacked", spot, goblinRoot, 1.15f, yaw, maxFootprint: 1.25f);
                        Model(rng.Next(2) == 0 ? "bits/Fuel_B_Barrels" : "bits/Fuel_C_Barrels",
                            spot + sideVec * 0.95f - outVec * 0.15f, goblinRoot, 0.95f, rng.Next(360), maxFootprint: 1.05f);
                        Model("bits/Iron_Bars_Stack_Medium", spot - sideVec * 0.85f, goblinRoot, 0.55f, yaw + 15f, maxFootprint: 0.9f);
                    }
                    else if (style == 1)
                    {
                        // Tenda improvisada + fogueira apagada + ossos.
                        Model("worlds/tent", spot + outVec * 0.15f, goblinRoot, 1.65f, yaw, maxFootprint: 1.85f);
                        Model("worlds/campfire", spot - outVec * 0.55f + sideVec * 0.75f, goblinRoot, 0.55f, rng.Next(360), maxFootprint: 0.85f);
                        Model(rng.Next(2) == 0 ? "bits/bone_A" : "bits/ribcage", spot - outVec * 0.45f - sideVec * 0.65f, goblinRoot, 0.4f, rng.Next(360), maxFootprint: 0.65f);
                    }
                    else
                    {
                        // Pilha de suprimentos roubados (sacos, barril grande, rochas e ossos).
                        Model("dungeon/barrel_large", spot, goblinRoot, 1.05f, rng.Next(360), maxFootprint: 1.05f);
                        Model("hex/sack", spot + sideVec * 0.75f, goblinRoot, 0.62f, rng.Next(360), maxFootprint: 0.75f);
                        Model("bits/Wood_Log_Stack", spot - sideVec * 0.85f, goblinRoot, 0.68f, yaw + 90f, maxFootprint: 1.15f);
                        Model("bits/bone_B", spot - outVec * 0.5f, goblinRoot, 0.35f, rng.Next(360), maxFootprint: 0.55f);
                    }
                    clusterBudget--;
                }
            }
        }

        // Partículas sutis da caverna: poeira mineral flutuante + brilhos azuis dos cristais.
        void BuildMineVfx()
        {
            var fx = new GameObject("VFXMinasGoblins").transform;
            fx.SetParent(world, false);

            for (int i = 0; i < book.areas.Length; i++)
            {
                Vector3 c = ZoneCenter(i);
                var dust = PocketFx.Make("PoeiraCaverna_" + i, fx, c + Vector3.up * 1.1f, true, PocketFx.Spark());
                var main = dust.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.68f, 0.34f, 0.55f), new Color(0.32f, 0.84f, 1.0f, 0.58f));
                main.maxParticles = 14;
                main.prewarm = true;
                var emission = dust.emission; emission.rateOverTime = 2.6f;
                var shape = dust.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(14f, 1.8f, 14f);
                var vel = dust.velocityOverLifetime; vel.enabled = true;
                vel.x = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
                vel.y = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
                var color = dust.colorOverLifetime; color.enabled = true; color.color = PocketFx.Fade(Color.white, 1f, 0.2f, 0.7f);
                dust.Play();
            }
        }
    }
}
