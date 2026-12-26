using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        Text lootStatus;
        Transform wardrobePreview;

        void DrawWardrobe() => DrawWardrobePage(0);

        void DrawWardrobePage(int page)
        {
            ClearUI();
            const int perPage = 4;
            var store = new MockPocketStore(false);
            var catalog = Outfits.Where(outfit => outfit != null && !string.IsNullOrWhiteSpace(outfit.id)).ToArray();
            int lastPage = Mathf.Max(0, (catalog.Length - 1) / perPage);
            page = Mathf.Clamp(page, 0, lastPage);
            var body = Panel(804, 590);
            Label("Guarda-roupa", body, 32, 22, 730, 56, 40, parchment, true);
            Label($"Cristais ganhos  {journal.earnedCrystals}     Comprados  {store.PurchasedCrystals}", body, 34, 86, 730, 32, 20, golden);
            for (int i = 0; i < perPage && page * perPage + i < catalog.Length; i++)
            {
                var item = catalog[page * perPage + i];
                float y = 136 + i * 88;
                bool available = CanWear(item, store);
                bool equipped = available && journal.equippedOutfit == item.id;
                var row = SlicedPanel(body, 32, y, 740, 76, plate).transform;
                Fill(row, 18, 16, 12, 44, item.color);
                Label(item.displayName, row, 45, 8, 430, 32, 22, parchment, true);
                string rarity = item.rarity == OutfitRarity.Legendary ? "Lendário" : item.rarity == OutfitRarity.Epic ? "Épico" : "Raro";
                string source = item.source == OutfitSource.Store ? $"Loja · {item.crystalPrice} cristais" : "Chefes e baús";
                Label($"{rarity}  ·  {source}", row, 45, 40, 440, 24, 17, golden);
                string action = equipped ? "Vestido" : available ? "Vestir" : item.source == OutfitSource.Store ? "Da loja" : "A encontrar";
                var button = UI(action, row, 506, 14, 210, 48, () => { EquipOutfit(item.id, store); DrawWardrobePage(page); }, size: 19);
                button.interactable = available && !equipped;
            }
            UI("Voltar", body, 32, 507, 137, 52, DrawHub, size: 18);
            UI("Traje inicial", body, 181, 507, 180, 52, () => { EquipOutfit(null, store); DrawWardrobePage(page); }, size: 18);
            if (page > 0) UI("Anterior", body, 474, 507, 137, 52, () => DrawWardrobePage(page - 1), size: 18);
            if (page < lastPage) UI("Próxima", body, 624, 507, 148, 52, () => DrawWardrobePage(page + 1), size: 18);
            const float depth = 4f;
            float viewHalfHeight = depth * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            var point = view.ViewportToWorldPoint(new Vector3(.5f,.38f,depth)) +
                view.transform.right * (viewHalfHeight * (16f / 9f) * .66f);
            wardrobePreview = new GameObject("Prévia do traje").transform;
            wardrobePreview.SetParent(world);
            wardrobePreview.position = point;
            Model("models/guardian", point, wardrobePreview, 1.75f, 180, maxFootprint: 1f);
            AttachOutfit(wardrobePreview, EquippedOutfit());
            wardrobePreview.RotateAround(point, Vector3.up, 55f);
            wardrobePreview.localScale = Vector3.one * .62f;
        }
    }
}
