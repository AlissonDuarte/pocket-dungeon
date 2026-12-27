using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PocketDungeon
{
    [Serializable] public class Journal
    {
        public int unlocked = 1, gold, ink, xp, level = 1, attributesFree = 3, talentsFree, purchased;
        public int[] best = new int[8], attributes = new int[5], nodes = new int[20], forge = new int[3];
        public int weapon, skill, special, synergy, skin;
        public int earnedCrystals;
        public string arm = "", shield = "", grimoire = "";
        public string[] armory = Array.Empty<string>();
        public string[] spellSlots = Array.Empty<string>();
        public string[] build = Array.Empty<string>();
        public int treeVersion;
        public string equippedOutfit;
        public string[] ownedOutfits = Array.Empty<string>();
        public string[] missionsDone = Array.Empty<string>(), unlockedCosmetics = Array.Empty<string>(), wornCosmetics = Array.Empty<string>();
        public int[] collection = new int[3], equippedBook = { -1, -1, -1 }, equippedTier = new int[3];
        public void AwardGear(int slot,int book,int tier)
        {
            collection[slot]|=1<<(book*3+tier);
            if(equippedBook[slot]<0){equippedBook[slot]=book;equippedTier[slot]=tier;}
        }
        public void CycleGear(int slot)
        {
            int current=equippedBook[slot]<0?-1:equippedBook[slot]*3+equippedTier[slot];
            for(int n=1;n<=24;n++)
            {
                int candidate=(current+n)%24;
                if((collection[slot]&(1<<candidate))==0)continue;
                equippedBook[slot]=candidate/3;equippedTier[slot]=candidate%3;Write();return;
            }
        }
        public int SetBook
        {
            get
            {
                for(int i=0;i<3;i++)for(int j=i+1;j<3;j++)
                    if(equippedBook[i]>=0&&equippedBook[i]==equippedBook[j])return equippedBook[i];
                return -1;
            }
        }
        internal static string OverrideFilePath;
        internal static Action<Journal> BeforeWrite;
        public string run; public bool saveRunOff;
        static string FilePath => !string.IsNullOrEmpty(OverrideFilePath) ? OverrideFilePath : Path.Combine(Application.persistentDataPath,"journal.json");
        public static Journal Read()
        {
            try
            {
                var read = File.Exists(FilePath) ? JsonUtility.FromJson<Journal>(File.ReadAllText(FilePath)) ?? new() : new();
                read.UpgradeTree();
                read.ApplyTestLevel();
                return read;
            }
            catch (Exception error) { Debug.LogWarning(error.Message); var fresh = new Journal(); fresh.UpgradeTree(); fresh.ApplyTestLevel(); return fresh; }
        }
        // TESTE: herói no nível máximo para provar todas as combinações. Voltar para false antes do lançamento.
        static readonly bool MaxLevelTest = true;
        public void ApplyTestLevel()
        {
            if (!MaxLevelTest || !string.IsNullOrEmpty(OverrideFilePath) || level >= PocketTree.MaxLevel) return;
            attributesFree += 2 * (PocketTree.MaxLevel - Mathf.Max(1, level));
            level = PocketTree.MaxLevel; xp = 0;
        }
        // Saves de sistemas antigos zeram a build; a nova começa vazia e os botões abrem com o nível.
        public void UpgradeTree()
        {
            if (treeVersion >= 3) return;
            if (treeVersion < 1)
            {
                if (nodes != null) nodes = new int[nodes.Length];
                talentsFree = weapon = skill = special = synergy = 0;
            }
            treeVersion = 3;
            build = Array.Empty<string>();
        }
        public void Write()
        {
            BeforeWrite?.Invoke(this);
            string path = FilePath, pending = path + ".new";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(pending,JsonUtility.ToJson(this,true));
            if (File.Exists(path)) File.Replace(pending,path,path+".bak");
            else File.Move(pending,path);
        }
        public void GainExperience(int amount)
        {
            xp += amount;
            while (level < PocketTree.MaxLevel && xp >= level * 90) { xp -= level * 90; level++; attributesFree += 2; }
        }
        public float MaxHealth => 100 + attributes[3]*14 + attributes[0]*2 + forge[1]*12+(equippedBook[1]>=0?8+equippedTier[1]*5:0);
        public float Damage => (12 + forge[0]*1.44f+(equippedBook[0]>=0?1.3f+equippedTier[0]*.45f:0)) * (1 + attributes[0]*.08f);
        public float Magic => 1 + attributes[4]*.09f;
        public float Move => Mathf.Clamp(5.2f*(1+attributes[2]*.035f),5.2f,7.2f);
        public float Rate => Mathf.Min(1.6f,1+attributes[2]*.05f);
        public float Armor => Mathf.Min(.55f,attributes[3]*.035f);
        public float Crit => Mathf.Min(.6f,.05f+attributes[1]*.035f+forge[2]*.04f+(equippedBook[2]>=0 ? .015f*(equippedTier[2]+1):0));
        public int School(int i) => nodes[i*4]+nodes[i*4+1]+nodes[i*4+2]+nodes[i*4+3]*2;
        public static readonly int[] Prices={15,20,25,35,45,60,75,95,115,140,170,205};
        public bool BuyNode(int school,int row)
        {
            int id=school*4+row, cost=row==3?2:1;
            if (talentsFree<cost || nodes[id]>=(row==0?2:1) || School(school)<(row==3?3:row==0?0:1)) return false;
            nodes[id]++; talentsFree-=cost; Write(); return true;
        }
        public bool Respec()
        {
            int spent=0;
            for(int i=0;i<5;i++) spent+=School(i);
            int cost=level<=5||spent<=4?0:50;
            if(gold<cost)return false;
            gold-=cost;
            for(int i=0;i<5;i++){attributesFree+=attributes[i];attributes[i]=0;}
            for(int i=0;i<purchased;i++)ink+=Prices[i];
            Array.Clear(nodes,0,nodes.Length);
            purchased=talentsFree=weapon=skill=special=synergy=0; spellSlots=Array.Empty<string>(); build=Array.Empty<string>(); Write(); return true;
        }
    }
}
