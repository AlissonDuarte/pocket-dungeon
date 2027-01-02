using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Regras da build: compra, melhoria e botões dos grimórios. As telas ficam em PocketGrimoireScreen e PocketAttributeScreen.
    public sealed partial class PocketGame
    {
        string treeSelected = "";
        int treeSchool = -1;

        PocketTree.State TreeState => PocketTree.Read(journal.build, EffAttrs(hub: true));

        void SaveBuild(IEnumerable<string> entries)
        {
            journal.build = entries.ToArray();
            if (SavingAllowed) journal.Write();
            SyncRunSpellSlots();
        }

        string[] BuildEntries => journal.build ?? Array.Empty<string>();

        bool OwnsBook(int node) => journal.books != null && journal.books.Contains(PocketTree.All[node].id);
        bool OwnsUpgrade(int node) => journal.books != null && journal.books.Contains(PocketTree.All[node].id + "+");
        int BookPrice(int node) => FreeArsenalTest ? 0 : PocketTree.All[node].price;
        int UpgradePrice(int node) => FreeArsenalTest ? 0 : PocketTree.All[node].UpgradePrice;

        bool Pay(int price, string entry)
        {
            if (journal.gold < price) return false;
            journal.gold -= price;
            journal.books = (journal.books ?? Array.Empty<string>()).Append(entry).ToArray();
            if (SavingAllowed) journal.Write();
            return true;
        }

        // Compra permanente; só quem atende o requisito leva.
        bool BuyBook(int node) => !OwnsBook(node) && PocketTree.All[node].Meets(EffAttrs(hub: true))
            && Pay(BookPrice(node), PocketTree.All[node].id);

        bool BuyUpgrade(int node) => OwnsBook(node) && !OwnsUpgrade(node) && Pay(UpgradePrice(node), PocketTree.All[node].id + "+");

        bool EquipPower(int node)
        {
            var state = TreeState;
            if (!OwnsBook(node) || state.Has(node) || state.Equipped >= PocketTree.MaxButtons
                || !PocketTree.All[node].Meets(EffAttrs(hub: true))) return false;
            SaveBuild(BuildEntries.Append(PocketTree.All[node].id));
            return true;
        }

        void RemovePower(int node)
        {
            string id = PocketTree.All[node].id;
            SaveBuild(BuildEntries.Where(e => e != id));
        }

        int PathOf(int node)
        {
            string prefix = PocketTree.All[node].id + ":";
            var entry = BuildEntries.LastOrDefault(e => e.StartsWith(prefix));
            return entry == null ? 0 : entry.EndsWith(":2") ? 2 : 1;
        }

        bool UpgradePower(int node, int path)
        {
            if (!OwnsUpgrade(node)) return false;
            string id = PocketTree.All[node].id;
            SaveBuild(BuildEntries.Where(e => !e.StartsWith(id + ":")).Append(id + ":" + path));
            return true;
        }

        int SelectedNode => treeSelected.StartsWith("t:") && int.TryParse(treeSelected.Substring(2), out int n)
            && n >= 0 && n < PocketTree.All.Length ? n : -1;
    }
}
