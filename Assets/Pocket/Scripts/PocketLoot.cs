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
                SpawnLoot(LootKind.Crystals, point + Vector3.right * .42f, foe.boss ? 4 + difficulty : 1);
            if (foe.boss) RollOutfit(point + Vector3.left * .42f, .10f);
        }

        void DropChestLoot(Vector3 point, bool specialChest)
        {
            SpawnLoot(LootKind.Coins, point, specialChest ? 14 : 8);
            if (specialChest) SpawnLoot(LootKind.Crystals, point + Vector3.right * .42f, 2);
            RollOutfit(point + Vector3.left * .42f, specialChest ? .07f : .025f);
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
            pivot.position = point + Vector3.up * .56f;
            if (kind == LootKind.Coins)
            {
                var coin = Primitive(PrimitiveType.Cylinder, "Moeda", pivot.position,
                    new Vector3(.38f,.043f,.38f), Ink("FFCE58"), pivot);
                coin.transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            else if (kind == LootKind.Crystals)
            {
                var crystal = Model("worlds/crystal", pivot.position - Vector3.up * .22f, pivot, .57f, 0, maxFootprint: .55f);
                if (crystal)
                {
                    var glow = MaterialFor(Ink("73E8FF"));
                    glow.EnableKeyword("_EMISSION");
                    glow.SetColor("_EmissionColor", Ink("44AFFA") * 1.4f);
                    foreach (var renderer in crystal.GetComponentsInChildren<Renderer>())
                        renderer.sharedMaterial = glow;
                }
            }
            else
            {
                Model("hex/sack", pivot.position - Vector3.up * .20f, pivot, .42f, 0, maxFootprint: .48f);
                Box("Fita do embrulho", pivot.position, new Vector3(.48f,.09f,.16f), Ink("C474A7"), pivot);
            }
            loot.Add(new LootPickup { kind = kind, quantity = quantity, outfitId = outfitId, ground = point, visual = pivot });
        }

        void UpdateLoot(float dt)
        {
            bool collected = false;
            for (int i = loot.Count - 1; i >= 0; i--)
            {
                var pickup = loot[i];
                pickup.visual.Rotate(0, 105f * dt, 0, Space.World);
                pickup.visual.position = pickup.ground + Vector3.up * (.55f + Mathf.Sin(Time.time * 4f + i) * .11f);
                if (health <= 0 || won || Distance(hero.position, pickup.ground) > 1.32f ||
                    Mathf.Abs(hero.position.y - pickup.ground.y) > 1.1f) continue;
                switch (pickup.kind)
                {
                    case LootKind.Coins: journal.gold += pickup.quantity; break;
                    case LootKind.Crystals: journal.earnedCrystals += pickup.quantity; break;
                    case LootKind.Outfit:
                        if (!OwnsDrop(pickup.outfitId))
                        {
                            journal.ownedOutfits = (journal.ownedOutfits ?? Array.Empty<string>()).Append(pickup.outfitId).ToArray();
                            Say("Traje encontrado");
                        }
                        break;
                }
                Destroy(pickup.visual.gameObject);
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
            if (!captureMode || Journal.OverrideFilePath != null) journal.Write();
            return true;
        }

        Mesh outfitCapeMesh;

        void AttachOutfit(Transform wearer, OutfitEntry item)
        {
            if (item == null) return;
            if (!outfitCapeMesh)
            {
                outfitCapeMesh = new Mesh { name = "Corte do manto" };
                outfitCapeMesh.vertices = new[] {
                    new Vector3(-.22f, 1.22f, -.18f), new Vector3(.22f, 1.22f, -.18f),
                    new Vector3(-.29f, .91f, -.29f), new Vector3(.29f, .91f, -.29f),
                    new Vector3(-.34f, .45f, -.45f), new Vector3(.34f, .45f, -.45f)
                };
                outfitCapeMesh.triangles = new[] { 0,1,2, 1,3,2, 2,3,4, 3,5,4, 2,1,0, 2,3,1, 4,3,2, 4,5,3 };
                outfitCapeMesh.RecalculateNormals();
                outfitCapeMesh.normals = Enumerable.Repeat(Vector3.back, 6).ToArray();
            }
            var cloak = new GameObject("Traje " + item.id, typeof(MeshFilter), typeof(MeshRenderer));
            cloak.transform.SetParent(wearer, false);
            cloak.GetComponent<MeshFilter>().sharedMesh = outfitCapeMesh;
            cloak.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(item.color);
        }
    }
}
