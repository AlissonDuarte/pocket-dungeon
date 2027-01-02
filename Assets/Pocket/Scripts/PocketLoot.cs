using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        enum LootKind { Coins, Crystals, Outfit }
        sealed class LootPickup
        {
            public LootKind kind;
            public int quantity;
            public string outfitId;
            public Transform visual;
            public GameObject aura;
            public Vector3 ground;
        }

        readonly List<LootPickup> loot = new();
        PocketCosmetics cosmetics;
        OutfitEntry[] Outfits => (cosmetics ? cosmetics : (cosmetics = Resources.Load<PocketCosmetics>("Pocket/Cosmetics")))
            ?.outfits ?? Array.Empty<OutfitEntry>();

        void DropEnemyLoot(Opponent foe, Vector3 point)
        {
            SpawnLoot(LootKind.Coins, point, foe.boss ? 80 : Mathf.Max(1, foe.data.gold) * (difficulty + 1));
            if (foe.boss || foe.elite || foe.data.elite)
                SpawnLoot(LootKind.Crystals, point + Vector3.right * .98f, foe.boss ? 4 + difficulty : 1);
            if (foe.boss) RollOutfit(point + Vector3.left * .98f, .10f);
        }

        void DropChestLoot(Vector3 point, bool specialChest)
        {
            SpawnLoot(LootKind.Coins, point, specialChest ? 14 : 8);
            if (specialChest) SpawnLoot(LootKind.Crystals, point + Vector3.right * .98f, 2);
            RollOutfit(point + Vector3.left * .98f, specialChest ? .07f : .025f);
        }

        void RollOutfit(Vector3 point, float chance)
        {
            if (UnityEngine.Random.value >= chance) return;
            var eligible = Outfits.Where(item => item != null && item.source == OutfitSource.Drop &&
                !string.IsNullOrEmpty(item.id) && !OwnsDrop(item.id) && !loot.Any(p => p.outfitId == item.id)).ToArray();
            if (eligible.Length == 0) return;
            int Weight(OutfitEntry item) => item.rarity == OutfitRarity.Legendary ? 1 : item.rarity == OutfitRarity.Epic ? 3 : 6;
            int roll = UnityEngine.Random.Range(0, eligible.Sum(Weight));
            foreach (var outfit in eligible)
            {
                roll -= Weight(outfit);
                if (roll >= 0) continue;
                SpawnLoot(LootKind.Outfit, point, 1, outfit.id);
                break;
            }
        }

        void SpawnLoot(LootKind kind, Vector3 point, int quantity, string outfitId = null)
        {
            Vector2Int key = Board.Key(point);
            if (!board.Tiles.ContainsKey(key)) return;
            point.y = board.Height(point.x, point.z);
            var pivot = new GameObject(kind.ToString()).transform;
            pivot.SetParent(world, false);
            pivot.position = point + Vector3.up * .86f;
            Color color = kind switch
            {
                LootKind.Coins => Ink("FFC541"),
                LootKind.Crystals => Ink("4DDEFF"),
                _ => Outfits.FirstOrDefault(outfit => outfit?.id == outfitId)?.rarity switch
                {
                    OutfitRarity.Legendary => Ink("FFB752"),
                    OutfitRarity.Epic => Ink("D57DFF"),
                    _ => Ink("65C2FF")
                }
            };
            var luminous = LootGlow(color);
            var aura = PlaceDecal("decal_heroi_anel", point + Vector3.up * .032f, 1.38f, 0,
                new Color(color.r, color.g, color.b, .77f), pivot);
            if (aura) aura.transform.localPosition = Vector3.down * .79f;
            if (kind == LootKind.Coins)
            {
                var coin = Primitive(PrimitiveType.Cylinder, "Moeda", pivot.position,
                    new Vector3(.74f,.058f,.74f), color, pivot);
                coin.transform.localRotation = Quaternion.Euler(84, 0, 0);
                coin.GetComponent<Renderer>().sharedMaterial = luminous;
                var stamp = Primitive(PrimitiveType.Cube, "Marca da moeda", pivot.position + Vector3.back * .065f,
                    new Vector3(.30f, .30f, .035f), Ink("A46E22"), pivot);
                stamp.transform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            else if (kind == LootKind.Crystals)
            {
                var crystal = Model("worlds/crystal", pivot.position - Vector3.up * .45f, pivot, 1.0f, 0, maxFootprint: .86f);
                if (crystal)
                    foreach (var renderer in crystal.GetComponentsInChildren<Renderer>())
                        renderer.sharedMaterial = luminous;
            }
            else
            {
                Model("dungeon/chest", pivot.position - Vector3.up * .37f, pivot, .67f, 0, maxFootprint: .99f);
                foreach (float x in new[] { -.24f, .24f })
                    Box("Fita do embrulho", pivot.position + new Vector3(x, .25f, 0), new Vector3(.09f, .12f, .68f), color, pivot)
                        .GetComponent<Renderer>().sharedMaterial = luminous;
            }
            if (aura) aura.transform.SetParent(world, true);
            loot.Add(new LootPickup { kind = kind, quantity = quantity, outfitId = outfitId, ground = point, visual = pivot, aura = aura });
        }

        Material LootGlow(Color color)
        {
            string key = "loot_" + ColorUtility.ToHtmlStringRGB(color);
            if (materials.TryGetValue(key, out var material)) return material;
            material = new Material(MaterialFor(color));
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.25f);
            materials.Add(key, material);
            return material;
        }

        void UpdateLoot(float dt)
        {
            bool collected = false;
            for (int i = loot.Count - 1; i >= 0; i--)
            {
                var pickup = loot[i];
                pickup.visual.Rotate(0, 105f * dt, 0, Space.World);
                pickup.visual.position = pickup.ground + Vector3.up * (.86f + Mathf.Sin(Time.time * 3.7f + i) * .23f);
                if (health <= 0 || won || Distance(hero.position, pickup.ground) > 1.32f ||
                    Mathf.Abs(hero.position.y - pickup.ground.y) > 1.1f) continue;
                switch (pickup.kind)
                {
                    case LootKind.Coins: journal.gold += pickup.quantity; PopGain(pickup.quantity, 0); Sfx("ui_coin", .90f, .97f, 1.05f); break;
                    case LootKind.Crystals: journal.earnedCrystals += pickup.quantity; PopGain(0, pickup.quantity); Sfx("ui_coin", .95f, 1.05f, 1.12f); break;
                    case LootKind.Outfit:
                        if (!OwnsDrop(pickup.outfitId))
                        {
                            journal.ownedOutfits = (journal.ownedOutfits ?? Array.Empty<string>()).Append(pickup.outfitId).ToArray();
                            Say("Traje encontrado");
                        }
                        break;
                }
                Destroy(pickup.visual.gameObject);
                if (pickup.aura) Destroy(pickup.aura);
                loot.RemoveAt(i);
                collected = true;
            }
            if (collected && (!captureMode || Journal.OverrideFilePath != null)) journal.Write();
        }

        bool OwnsDrop(string id) => journal.ownedOutfits?.Contains(id) == true;
        bool CanWear(OutfitEntry item, MockPocketStore store) => item.source == OutfitSource.Drop
            ? OwnsDrop(item.id) : !string.IsNullOrEmpty(item.entitlementId) && store.Unlocked(item.entitlementId);
        OutfitEntry EquippedOutfit() => string.IsNullOrEmpty(journal.equippedOutfit) ? null :
            Outfits.FirstOrDefault(item => item != null && item.id == journal.equippedOutfit && CanWear(item, new MockPocketStore(false)));

        bool EquipOutfit(string id, MockPocketStore store)
        {
            if (!string.IsNullOrEmpty(id) && !Outfits.Any(item => item != null && item.id == id && CanWear(item, store))) return false;
            journal.equippedOutfit = id;
            journal.skin = 0;
            RefreshHubOutfit();
            if (!captureMode || Journal.OverrideFilePath != null) journal.Write();
            return true;
        }

        Mesh outfitCapeMesh, outfitTrimMesh;

        Transform AttachOutfit(Transform wearer, OutfitEntry item)
        {
            if (item == null) return null;
            if (!outfitCapeMesh) outfitCapeMesh = SewMantle(false);
            if (!outfitTrimMesh) outfitTrimMesh = SewMantle(true);
            var outfit = new GameObject("Traje " + item.id).transform;
            outfit.SetParent(wearer, false);
            var cloth = MaterialFor(Color.Lerp(item.color, Color.white, .17f));
            var trim = MaterialFor(Color.Lerp(item.color, Ink("FFD289"), .62f));
            AddFabric("Manto", outfitCapeMesh, cloth);
            AddFabric("Bainha", outfitTrimMesh, trim);
            var clasp = Primitive(PrimitiveType.Sphere, "Fecho", wearer.TransformPoint(new Vector3(.12f, 1.01f, .30f)),
                Vector3.one * .13f, Ink("EDC57D"), outfit);
            clasp.transform.localScale = new Vector3(.13f, .13f, .062f);
            return outfit;

            void AddFabric(string name, Mesh mesh, Material material)
            {
                var fabric = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                fabric.transform.SetParent(outfit, false);
                fabric.GetComponent<MeshFilter>().sharedMesh = mesh;
                fabric.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        static Mesh SewMantle(bool trim)
        {
            // Open at the chest, with fabric folded over both shoulders and a flared back hem.
            const int columns = 13;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float[] levels = trim ? new[] { .068f, 0f } : new[] { 1f, .70f, .36f, 0f };
            for (int row = 0; row < levels.Length; row++)
                for (int col = 0; col < columns; col++)
                {
                    float theta = Mathf.Lerp(-138f, 138f, (float)col / (columns - 1)) * Mathf.Deg2Rad;
                    float upper = levels[row];
                    float back = Mathf.Clamp01(Mathf.Cos(theta) * .5f + .5f);
                    float fold = Mathf.Cos(theta * 5f) * .028f * (1f - upper);
                    float y = Mathf.Lerp(Mathf.Lerp(.56f, .20f, back), 1.14f, upper);
                    float radius = Mathf.Lerp(.50f, .31f, upper) + fold + (trim ? .006f : 0f);
                    vertices.Add(new Vector3(Mathf.Sin(theta) * radius, y,
                        -Mathf.Cos(theta) * (radius * .88f + .055f)));
                    if (row == 0 || col == 0) continue;
                    int d = row * columns + col, c = d - 1, b = d - columns, a = b - 1;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            // Independent inner vertices keep the normals of the two cloth faces intact.
            int count = vertices.Count;
            vertices.AddRange(vertices.ToArray());
            int outer = triangles.Count;
            for (int i = 0; i < outer; i += 3)
                triangles.AddRange(new[] { triangles[i] + count, triangles[i + 2] + count, triangles[i + 1] + count });
            var mesh = new Mesh { name = trim ? "Bainha do manto" : "Manto costurado" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
