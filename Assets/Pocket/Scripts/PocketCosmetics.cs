using System;
using UnityEngine;

namespace PocketDungeon
{
    public enum OutfitSource { Drop, Store }
    public enum OutfitRarity { Rare, Epic, Legendary }

    [Serializable]
    public sealed class OutfitEntry
    {
        public string id, displayName, entitlementId;
        public OutfitRarity rarity;
        public OutfitSource source;
        [Min(0)] public int crystalPrice;
        public Color color = Color.white;
    }

    [CreateAssetMenu(menuName = "Pocket Dungeon/Catálogo de roupas")]
    public sealed class PocketCosmetics : ScriptableObject
    {
        public OutfitEntry[] outfits = Array.Empty<OutfitEntry>();
    }
}
