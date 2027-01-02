using System;
using System.IO;
using UnityEngine;

namespace PocketDungeon
{
    public enum PackageKind { Skin, Book, Bundle, HubTheme }
    [Serializable] public class PackageEntry { public string kind, assetId, address; }
    [CreateAssetMenu(menuName="Pocket Dungeon/Pacote de conteúdo")]
    public class PocketPackage : ScriptableObject
    {
        public string dlcId,storeProductId,displayName;
        [TextArea] public string shortDesc;
        public PackageKind type;
        public string minAppVersion="1.0.0",previewImageKey;
        public string[] requiredDlcIds;
        public PackageEntry[] entries;
    }

    [Serializable] public sealed class PocketManifest { public int schemaVersion; public PocketListing[] packages; }
    [Serializable] public sealed class PocketListing
    {
        public string dlcId,storeProductId,displayName,shortDesc,type,minAppVersion,previewImageKey;
        public string[] requiredDlcIds;
        public PackageEntry[] entries;
    }
    [Serializable] public sealed class PocketReceipt { public string dlcId,source,acquiredUtc; public bool owned,unlocked; }
    [Serializable] public sealed class PocketEntitlements { public int schemaVersion=1; public int purchasedCrystals; public PocketReceipt[] items=Array.Empty<PocketReceipt>(); }
    public interface IPocketStore
    {
        bool IsSimulation { get; }
        bool Owns(string id);
        bool Unlocked(string id);
        bool SimulatePurchase(string id,bool immediateUnlock);
    }
    public sealed class MockPocketStore : IPocketStore
    {
        internal static string OverrideFilePath;
        static string FilePath => !string.IsNullOrEmpty(OverrideFilePath) ? OverrideFilePath : Path.Combine(Application.persistentDataPath,"entitlements.json");
        readonly PocketEntitlements entitlements;
        public bool IsSimulation { get; }
        public int PurchasedCrystals => Mathf.Max(0, entitlements.purchasedCrystals);
        public bool CreditMockCrystals(int amount)
        {
            if (!IsSimulation || amount <= 0 || PurchasedCrystals > int.MaxValue - amount) return false;
            entitlements.purchasedCrystals = PurchasedCrystals + amount;
            SaveEntitlements();
            return true;
        }
        public MockPocketStore(bool simulation)
        {
            IsSimulation=simulation;
            try{entitlements=File.Exists(FilePath)?JsonUtility.FromJson<PocketEntitlements>(File.ReadAllText(FilePath))??new():new();}
            catch(Exception){entitlements=new();}
        }
        PocketReceipt Receipt(string id) => Array.Find(entitlements.items??Array.Empty<PocketReceipt>(),r=>r!=null&&r.dlcId==id);
        public bool Owns(string id) => Receipt(id)?.owned==true;
        public bool Unlocked(string id) => Owns(id)&&Receipt(id)?.unlocked==true;
        public void SetEntitlement(string id, bool owned, bool unlocked, string source = "qa_test")
        {
            if (!IsSimulation || string.IsNullOrWhiteSpace(id)) return;
            var list = new System.Collections.Generic.List<PocketReceipt>(entitlements.items ?? Array.Empty<PocketReceipt>());
            list.RemoveAll(x => x == null || x.dlcId == id);
            list.Add(new PocketReceipt { dlcId = id, owned = owned, unlocked = owned && unlocked, source = source, acquiredUtc = DateTime.UtcNow.ToString("O") });
            entitlements.items = list.ToArray();
            SaveEntitlements();
        }
        public bool SimulatePurchase(string id,bool immediateUnlock)
        {
            if(!IsSimulation||string.IsNullOrWhiteSpace(id))return false;
            if(Owns(id))return true;
            var list=new System.Collections.Generic.List<PocketReceipt>(entitlements.items??Array.Empty<PocketReceipt>());
            list.RemoveAll(x=>x==null||x.dlcId==id);
            list.Add(new PocketReceipt{dlcId=id,owned=true,unlocked=immediateUnlock,source="mock_store",acquiredUtc=DateTime.UtcNow.ToString("O")});
            entitlements.items=list.ToArray();
            SaveEntitlements();
            return true;
        }
        void SaveEntitlements()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            var pending=FilePath+".new";
            File.WriteAllText(pending,JsonUtility.ToJson(entitlements,true));
            if(File.Exists(FilePath))File.Replace(pending,FilePath,FilePath+".bak");
            else File.Move(pending,FilePath);
        }
    }
    public sealed partial class PocketGame
    {
        void DrawExtras()
        {
            ClearUI();
            Frost();
            var root=Stage("extras",out float w,out float h);
            BackButton(root,DrawHub);
            Label("EDIÇÕES ESPECIAIS",root,176,20,700,50,34,parchment,true);
            var manifest=Resources.Load<TextAsset>("Pocket/dlc_manifest");
            var packages=manifest?JsonUtility.FromJson<PocketManifest>(manifest.text).packages:Array.Empty<PocketListing>();
            var store=new MockPocketStore(Debug.isDebugBuild&&Array.Exists(Environment.GetCommandLineArgs(),x=>x=="--loja-mock"));
            var list=ScrollArea("extras",root,0,110,w,h-110,w,packages.Length*144);
            for(int i=0;i<packages.Length;i++)
            {
                var entry=packages[i];
                var body=CardBox(list,0,i*144,w-14,130).transform;
                Medal(body,18,21,88,golden,GiftIcon);
                Fit(Label(entry.displayName,body,124,22,w-430,40,26,parchment,true),16);
                Fit(Label(entry.shortDesc,body,124,64,w-430,44,20,SoftInk),14);
                string state=store.Unlocked(entry.dlcId)?"Liberado":store.Owns(entry.dlcId)?"Adquirido":store.IsSimulation?"Simular":"Em preparação";
                Secondary(state,body,w-280,21,246,Touch,()=>DrawPackage(entry,store),21);
            }
        }

        void DrawPackage(PocketListing entry,IPocketStore store)
        {
            ClearUI();var body=Panel(850,385);
            Label(entry.displayName,body,32,22,786,70,31,parchment,true);
            Label(entry.shortDesc,body,32,111,786,65,20,parchment);
            Label(store.IsSimulation?"Simulação local, sem cobrança.":"Pacote de demonstração, sem compra disponível.",
                body,32,196,786,46,20,golden);
            BackTo(DrawExtras);
            if(entry.type=="skin"&&store.Unlocked(entry.dlcId))
                UI(journal.skin==0?"Equipar capa":"Usar traje inicial",body,513,283,300,56,()=>{
                    journal.skin=journal.skin==0?1:0;journal.Write();DrawPackage(entry,store);
                });
            if(store.IsSimulation&&!store.Owns(entry.dlcId))
                UI("Confirmar simulação",body,513,283,300,56,()=>{store.SimulatePurchase(entry.dlcId,entry.type=="skin");DrawExtras();});
        }
    }
}
