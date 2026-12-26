using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        Text lootStatus;
        Transform hubHero, hubOutfit;

        void RefreshHubOutfit()
        {
            if (mode != 0 || !hubHero) return;
            if (hubOutfit)
            {
                hubOutfit.gameObject.SetActive(false);
                Destroy(hubOutfit.gameObject);
            }
            hubOutfit = AttachOutfit(hubHero, EquippedOutfit());
        }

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
            UI("Enfeites", body, 326, 507, 137, 52, DrawMissionWardrobe, size: 18);
            UI("Traje inicial", body, 177, 507, 141, 52, () => { EquipOutfit(null, store); DrawWardrobePage(page); }, size: 18);
            if (page > 0) UI("Anterior", body, 474, 507, 137, 52, () => DrawWardrobePage(page - 1), size: 18);
            if (page < lastPage) UI("Próxima", body, 624, 507, 148, 52, () => DrawWardrobePage(page + 1), size: 18);
            hubHero.rotation = Quaternion.Euler(0, 22f, 0);
            RefreshHubOutfit();
        }
    }
}
